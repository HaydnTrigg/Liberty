#include <stdarg.h>
#include <string.h>
#include <wchar.h>

#include <regex>
#include <set>
#include <string>
#include <utility>
#include <vector>

#include <Common/BinaryRDLReader.h>
#include <Common/BinaryRDLWriter.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TRANode.h>
#include <Common/TextNode.h>

#include "CAccount.h"
#include "ServerInternal.h"
#include "StarSystem.h"
#include "SysDB.h"

/*
 * FLChatServer.cpp
 *
 * The chat server (IServerImpl::SubmitChat). A chat message is rich text: a
 * display list in Common.dll's binary form (BinaryRDLWriter / Reader). A
 * message from a player or from the console goes through the slash commands
 * first (/echo, /invite, /join, /leave, and /universe, /system, /local,
 * /group, which send the rest of the line to that channel), gets the
 * sender's name in front and goes to the chat client of every receiver: a
 * player (private chat), or the players of a channel - CHATID_UNIVERSE
 * everybody (administrators only), _SYSTEM the sender's star system, _LOCAL
 * the players who see the sender's ship, _GROUP the sender's group. The
 * group control channel carries the invitations to a group and the server's
 * answers (BaseGroupMessage) both ways.
 *
 * The original matched the commands with GRETA regular expressions; here
 * they are std::wregex (see the command table).
 */

void (*g_pPrivateChatHook)(unsigned short* text, int client) = nullptr;
void (*g_pSystemChatHook)(unsigned short* text, int system) = nullptr;
void (*g_pUniverseChatHook)(unsigned short* text, int client) = nullptr;

namespace
{
	// The chat styles (text styles of the client) of what the server writes
	// (universe chat: CHAT_STYLE_UNIVERSE).
	const unsigned short STYLE_PLAYER_NAME = 0xD5EC;		// a player's name in front of a message
	const unsigned short STYLE_CONSOLE_NAME = 0x6C0E;		// the console's
	const unsigned short STYLE_ECHO = 0x3EA8;
	const unsigned short STYLE_SYSTEM = 0xD801;
	const unsigned short STYLE_LOCAL = 0x1D9D;
	const unsigned short STYLE_GROUP = 0xBA28;

	// The group control messages this file handles and sends. A client asks
	// to invite another, to leave its group, or to join another's; the
	// answers name the client concerned.
	constexpr BaseGroupMessage::Type GROUP_INVITE = static_cast<BaseGroupMessage::Type>(0);
	constexpr BaseGroupMessage::Type GROUP_LEAVE = static_cast<BaseGroupMessage::Type>(1);
	constexpr BaseGroupMessage::Type GROUP_JOIN = static_cast<BaseGroupMessage::Type>(2);
	constexpr BaseGroupMessage::Type GROUP_INVITE_SENT = static_cast<BaseGroupMessage::Type>(3);
	constexpr BaseGroupMessage::Type GROUP_INVITED = static_cast<BaseGroupMessage::Type>(4);
	constexpr BaseGroupMessage::Type GROUP_JOINED = static_cast<BaseGroupMessage::Type>(5);
	constexpr BaseGroupMessage::Type GROUP_INVITE_SELF = static_cast<BaseGroupMessage::Type>(9);
	constexpr BaseGroupMessage::Type GROUP_INVITE_FULL = static_cast<BaseGroupMessage::Type>(10);
	constexpr BaseGroupMessage::Type GROUP_INVITE_MEMBER = static_cast<BaseGroupMessage::Type>(11);
	constexpr BaseGroupMessage::Type GROUP_JOIN_SELF = static_cast<BaseGroupMessage::Type>(12);
	constexpr BaseGroupMessage::Type GROUP_NOT_INVITED = static_cast<BaseGroupMessage::Type>(13);
	constexpr BaseGroupMessage::Type GROUP_JOIN_MEMBER = static_cast<BaseGroupMessage::Type>(14);
	constexpr BaseGroupMessage::Type GROUP_ON_MISSION = static_cast<BaseGroupMessage::Type>(15);
	constexpr BaseGroupMessage::Type GROUP_JOIN_FULL = static_cast<BaseGroupMessage::Type>(16);
	constexpr BaseGroupMessage::Type GROUP_NOT_IN_GROUP = static_cast<BaseGroupMessage::Type>(18);

	// What the group control channel carries.
	struct GroupMessage
	{
		BaseGroupMessage::Type type;
		unsigned int client;
	};

	// A chat message on its way through SubmitChat; a command may answer it
	// itself or make a new message of it (changed).
	struct ChatMessage
	{
		CHAT_ID from;
		CHAT_ID to;
		const void* rdl;
		unsigned long size;
		bool changed;
	};

	// The messages the server writes go into one buffer (its texts and what
	// the commands make), the message SubmitChat passes on into another, as
	// it may contain the former.
	BinaryRDLWriter writer;
	BinaryRDLReader reader;
	char commandBuffer[1024];
	char chatBuffer[1024];

	// The text of the message SubmitChat handles (the commands read it, the
	// hooks get it); the reader cuts and terminates it.
	const unsigned int TEXT_LENGTH = 1024;
	wchar_t text[TEXT_LENGTH];

	unsigned short* HookText()
	{
		return reinterpret_cast<unsigned short*>(text);
	}

	// Writes a text in a chat style into the command buffer (false: it does
	// not fit).
	bool EncodeText(unsigned short style, const wchar_t* message, unsigned int& size)
	{
		RenderDisplayList list;
		list.nodes.push_back(StyleNode(style));
		list.nodes.push_back(TextNode(AsU16(message), -1));
		return writer.write_buffer(list, commandBuffer, sizeof(commandBuffer), size);
	}

	//-------------------------------------------------------------------------
	// Groups
	//-------------------------------------------------------------------------

	// The console (client 0) cannot use the group commands. (The shipped
	// server took it for a player, in the slot in front of the first one.)

	// A player invites another ('name': the character name typed, which the
	// other must still have).
	void Invite(unsigned int client, unsigned int target, const wchar_t* name)
	{
		if (!Players.is_valid(client) || !Players.is_valid(target))
		{
			return;
		}

		PlayerData& player = Players[client];
		PlayerData& other = Players[target];
		if (!other.has_character() || (name != nullptr && _wcsicmp(name, AsWide(other.get_character_name())) != 0))
		{
			return;
		}

		// As shipped, a player without a group gets one, also when the
		// invitation then fails.
		CPlayerGroup* group = player.group;
		if (group == nullptr)
		{
			group = new CPlayerGroup;
			group->AddMember(client);
		}

		if (player.client == other.client)
		{
			SendGroupMessage(client, GROUP_INVITE_SELF, player.get_client_id());
		}
		else if (other.missionID != 0)
		{
			SendGroupMessage(player.get_client_id(), GROUP_ON_MISSION, other.get_client_id());
		}
		else if (group->IsFull())
		{
			SendGroupMessage(client, GROUP_INVITE_FULL, player.get_client_id());
		}
		else if (group->IsMember(other.client))
		{
			SendGroupMessage(client, GROUP_INVITE_MEMBER, other.get_client_id());
		}
		else
		{
			group->AddInvite(other.client);
			SendGroupMessage(client, GROUP_INVITE_SENT, other.get_client_id());
			SendGroupMessage(other.get_client_id(), GROUP_INVITED, client);
		}
	}

	// A player joins the group of another that invited it.
	void Join(unsigned int client, unsigned int target, const wchar_t* name)
	{
		if (!Players.is_valid(client) || !Players.is_valid(target))
		{
			return;
		}

		PlayerData& player = Players[client];
		PlayerData& other = Players[target];
		if (!other.has_character() || (name != nullptr && _wcsicmp(name, AsWide(other.get_character_name())) != 0))
		{
			return;
		}

		CPlayerGroup* group = other.group;
		if (player.client == other.client)
		{
			SendGroupMessage(client, GROUP_JOIN_SELF, player.get_client_id());
		}
		else if (group == nullptr || !group->IsInvited(player.client))
		{
			SendGroupMessage(client, GROUP_NOT_INVITED, player.get_client_id());
		}
		else if (group->IsMember(player.client))
		{
			SendGroupMessage(client, GROUP_JOIN_MEMBER, other.get_client_id());
		}
		else if (player.missionID != 0)
		{
			SendGroupMessage(player.get_client_id(), GROUP_ON_MISSION, player.get_client_id());
		}
		else if (group->IsFull())
		{
			SendGroupMessage(client, GROUP_JOIN_FULL, other.get_client_id());
		}
		else
		{
			// As shipped, the group left behind stays, even when empty.
			if (player.group != nullptr)
			{
				player.group->DelMember(player.client);
			}
			SendGroupMessage(player.get_client_id(), GROUP_JOINED, other.get_client_id());
			group->AddMember(player.client);
			group->DelInvite(player.client);
		}
	}

	// A player leaves its group (as shipped, the group stays, even when
	// empty).
	void Leave(unsigned int client)
	{
		if (!Players.is_valid(client))
		{
			return;
		}

		PlayerData& player = Players[client];
		if (player.group != nullptr)
		{
			player.group->DelMember(player.client);
		}
		else
		{
			SendGroupMessage(player.get_client_id(), GROUP_NOT_IN_GROUP, player.get_client_id());
		}
	}

	// A group control message from a client.
	void HandleGroupMessage(CHAT_ID from, unsigned long size, const void* data)
	{
		if (size != sizeof(GroupMessage))
		{
			return;
		}

		const GroupMessage* message = static_cast<const GroupMessage*>(data);
		switch (message->type)
		{
		case GROUP_INVITE:
			Invite(from.id, message->client, nullptr);
			break;

		case GROUP_LEAVE:
			Leave(from.id);
			break;

		case GROUP_JOIN:
			Join(from.id, message->client, nullptr);
			break;

		default:
			break;
		}
	}

	//-------------------------------------------------------------------------
	// Slash commands
	//-------------------------------------------------------------------------

	// What a command gets: the message and the groups of its pattern (group
	// 0 is the whole match).
	typedef void (*CommandHandler)(ChatMessage& message, const std::vector<std::wstring>& args);

	// /invite and /join: the name of a character that is logged in. They are
	// players' commands.
	unsigned int FindCharacter(const ChatMessage& message, const std::wstring& name)
	{
		if (message.from.channel)
		{
			return 0;
		}

		// (The client that plays it: an account may play several characters.)
		for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
		{
			if (player->has_character() && _wcsicmp(name.c_str(), AsWide(player->get_character_name())) == 0)
			{
				return player->get_client_id();
			}
		}
		return 0;
	}

	void InviteCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		if (args.size() >= 3)
		{
			const unsigned int target = FindCharacter(message, args[2]);
			if (target != 0)
			{
				Invite(message.from.id, target, args[2].c_str());
			}
		}
	}

	void JoinCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		if (args.size() >= 3)
		{
			const unsigned int target = FindCharacter(message, args[2]);
			if (target != 0)
			{
				Join(message.from.id, target, args[2].c_str());
			}
		}
	}

	void LeaveCommand(ChatMessage& message, const std::vector<std::wstring>&)
	{
		if (!message.from.channel)
		{
			Leave(message.from.id);
		}
	}

	// /echo: the text back to the sender.
	void EchoCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		unsigned int size;
		if (!EncodeText(STYLE_ECHO, args.size() == 2 ? args[1].c_str() : L"invalid argument count", size))
		{
			GENERAL_NOTICE("Failed to encode echo message.\n");
			return;
		}
		pChatClient->DispatchChat(message.from, message.from, size, commandBuffer);
	}

	// The channel commands: the rest of the line becomes the message, in the
	// channel's style, to the channel.
	void SendToChannel(ChatMessage& message, const std::vector<std::wstring>& args, CHAT_ID channel, unsigned short style)
	{
		if (args.size() != 3)
		{
			return;
		}

		message.to = channel;
		unsigned int size;
		if (!EncodeText(style, args[2].c_str(), size))
		{
			GENERAL_NOTICE("Failed to re-encode chat message.\n");
			return;
		}
		message.rdl = commandBuffer;
		message.size = size;
		message.changed = true;
	}

	void UniverseCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		SendToChannel(message, args, CHATID_UNIVERSE, CHAT_STYLE_UNIVERSE);
	}

	void SystemCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		SendToChannel(message, args, CHATID_SYSTEM, STYLE_SYSTEM);
	}

	void LocalCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		SendToChannel(message, args, CHATID_LOCAL, STYLE_LOCAL);
	}

	void GroupCommand(ChatMessage& message, const std::vector<std::wstring>& args)
	{
		SendToChannel(message, args, CHATID_GROUP, STYLE_GROUP);
	}

	// The commands, matched against the text after the slash, newest last;
	// the newest that matches handles the text.
	//
	// The patterns are the original's - GRETA regular expressions in perl
	// syntax: case sensitive, searched, group 0 the whole match - written
	// for std::wregex (ECMAScript) with two changes, so that they accept and
	// split exactly what GRETA did:
	//   - GRETA's . is any character but a line feed; ECMAScript's also
	//     stops at U+000D, U+2028 and U+2029: [^\n];
	//   - GRETA's \s is the C locale's white space below U+0100 and what
	//     iswspace says above; std::wregex's \s also takes U+0085, U+00A0 and
	//     U+FEFF, which are taken out again.
	// Checked against the shipped Server.dll (its own command objects run on
	// the same lines): all eight patterns on 262437 chat lines - every UTF-16
	// unit as the separator, in the rest of the line, in front of a command
	// and between another character and a command, hand-written cases, and
	// lines up to the 1023 characters a message can have - give the same
	// matches and the same groups (65815 matches).
#define CHAT_SPACE L"[^\\S\\u0085\\u00A0\\uFEFF]+"
#define CHAT_REST L"([^\\n]*)"
	const std::pair<const wchar_t*, CommandHandler> COMMANDS[] =
	{
		{ L"^echo" CHAT_SPACE CHAT_REST, EchoCommand },
		{ L"^(invite|i)" CHAT_SPACE CHAT_REST, InviteCommand },
		{ L"^(join|j)" CHAT_SPACE CHAT_REST, JoinCommand },
		{ L"^(leave|lv)", LeaveCommand },
		{ L"^(universe|u)" CHAT_SPACE CHAT_REST, UniverseCommand },
		{ L"^(system|s)" CHAT_SPACE CHAT_REST, SystemCommand },
		{ L"^(local|l)" CHAT_SPACE CHAT_REST, LocalCommand },
		{ L"^(group|g)" CHAT_SPACE CHAT_REST, GroupCommand },
	};
#undef CHAT_SPACE
#undef CHAT_REST

	struct ChatCommand
	{
		std::wregex pattern;
		CommandHandler handler;
	};

	// Runs the newest command whose pattern matches the text (false: none
	// does).
	bool RunCommands(ChatMessage& message, const wchar_t* line)
	{
		static const std::vector<ChatCommand> commands = []
		{
			std::vector<ChatCommand> compiled;
			for (const auto& [pattern, handler] : COMMANDS)
			{
				compiled.push_back({ std::wregex(pattern), handler });
			}
			return compiled;
		}();

		for (auto it = commands.rbegin(); it != commands.rend(); ++it)
		{
			std::wcmatch match;
			if (std::regex_search(line, match, it->pattern))
			{
				std::vector<std::wstring> args;
				for (const std::wcsub_match& group : match)
				{
					args.push_back(group.str());
				}
				it->handler(message, args);
				return true;
			}
		}
		return false;
	}

	//-------------------------------------------------------------------------
	// The channels
	//-------------------------------------------------------------------------

	// Universe chat: every player. The console may; a player needs an
	// administrator's account. (A player without an account has no rights;
	// the shipped server read through the missing account.)
	void ChatToUniverse(const PlayerData* player, unsigned int client, CHAT_ID to, unsigned int size)
	{
		if (player != nullptr && (player->account == nullptr || !player->account->admin))
		{
			GENERAL_NOTICE("Universe chat attempted from an account without the proper rights.\n");
			return;
		}

		if (g_pUniverseChatHook != nullptr)
		{
			g_pUniverseChatHook(HookText(), static_cast<int>(client));
		}

		for (PlayerData* other = Players.traverse_active(nullptr); other != nullptr; other = Players.traverse_active(other))
		{
			pChatClient->DispatchChat(other->get_client_id(), to, size, chatBuffer);
		}
	}

	// System chat: the players in the sender's star system; from the console,
	// in the system it names. (As shipped, a player's message also goes to
	// the players in the system the console would name.)
	void ChatToSystem(const PlayerData* player, int system, CHAT_ID to, unsigned int size)
	{
		if (player == nullptr && system == -1)
		{
			GENERAL_NOTICE("System chat attempted without a player or console system.\n");
			return;
		}

		if (g_pSystemChatHook != nullptr)
		{
			g_pSystemChatHook(HookText(), player != nullptr ? static_cast<int>(player->system) : system);
		}

		for (PlayerData* other = Players.traverse_active(nullptr); other != nullptr; other = Players.traverse_active(other))
		{
			if ((player != nullptr && other->system == player->system) || other->system == static_cast<unsigned int>(system))
			{
				pChatClient->DispatchChat(other->get_client_id(), to, size, chatBuffer);
			}
		}
	}

	// Local chat: the players whose clients know the sender's ship, and the
	// sender. As shipped, the system hook sees it.
	void ChatToLocal(const PlayerData* player, unsigned int client, CHAT_ID from, CHAT_ID to, unsigned int size)
	{
		if (player == nullptr)
		{
			GENERAL_NOTICE("Local chat attempted from console.\n");
			return;
		}

		if (g_pSystemChatHook != nullptr)
		{
			g_pSystemChatHook(HookText(), static_cast<int>(player->system));
		}

		auto it = SysDB::SysMap.find(player->system);
		if (it != SysDB::SysMap.end())
		{
			std::set<unsigned int> players;
			it->second.get_known_players(client, players);
			for (unsigned int known : players)
			{
				pChatClient->DispatchChat(known, to, size, chatBuffer);
			}
		}

		pChatClient->DispatchChat(from, to, size, chatBuffer);
	}

	// Group chat: the sender's group.
	void ChatToGroup(const PlayerData* player, unsigned int size)
	{
		if (player != nullptr && player->group != nullptr)
		{
			player->group->DeliverChat(size, chatBuffer);
		}
		else
		{
			GENERAL_NOTICE("Console group chat attempted. Feature is not implemented.\n");
		}
	}

	// Private chat: the receiver, and the sender sees it too.
	void ChatToPlayer(unsigned int client, CHAT_ID from, CHAT_ID to, unsigned int size)
	{
		if (g_pPrivateChatHook != nullptr)
		{
			if (from == CHATID_CONSOLE)
			{
				g_pPrivateChatHook(HookText(), to.id);
			}
			else if (to == CHATID_CONSOLE)
			{
				g_pPrivateChatHook(HookText(), static_cast<int>(client));
			}
		}

		if (Players.is_valid(to.id))
		{
			pChatClient->DispatchChat(to, from, size, chatBuffer);
		}
		pChatClient->DispatchChat(from, to, size, chatBuffer);
	}
}

//-----------------------------------------------------------------------------
// What the rest of the server calls
//-----------------------------------------------------------------------------

void SendChatText(unsigned short style, CHAT_ID to, const unsigned short* format, ...)
{
	// (Cut at the buffer; the shipped server could overrun it.)
	wchar_t message[1024];
	va_list args;
	va_start(args, format);
	vswprintf(message, sizeof(message) / sizeof(message[0]), AsWide(format), args);
	va_end(args);

	unsigned int size;
	if (EncodeText(style, message, size))
	{
		pChatClient->DispatchChat(to, CHATID_CONSOLE, size, commandBuffer);
	}
}

void SendGroupMessage(CHAT_ID to, BaseGroupMessage::Type type, CHAT_ID who)
{
	const GroupMessage message = { type, who.id };
	pChatClient->DispatchChat(to, CHATID_GROUP_CONTROL, sizeof(message), &message);
}

void SendGroupMessageToAll(BaseGroupMessage::Type type, CHAT_ID who)
{
	for (PlayerData* player = Players.traverse_active(nullptr); player != nullptr; player = Players.traverse_active(player))
	{
		SendGroupMessage(player->get_client_id(), type, who);
	}
}

//-----------------------------------------------------------------------------
// IChatServer
//-----------------------------------------------------------------------------

void IServerImpl::SubmitChat(CHAT_ID from, unsigned long size, const void* rdl, CHAT_ID to, int system)
{
	if (to == CHATID_GROUP_CONTROL)
	{
		HandleGroupMessage(from, size, rdl);
		return;
	}

	// A slash command answers the message itself or makes a new one of it;
	// a line no command matches is sent as it is. (Common.dll's reader does
	// not report the length it extracted: the shipped server also tested the
	// length, which it never set.)
	unsigned int length = 0;
	reader.extract_text_from_buffer(HookText(), TEXT_LENGTH, length, static_cast<const char*>(rdl), size);
	if (text[0] == L'/')
	{
		ChatMessage message = { from, to, rdl, size, false };
		if (RunCommands(message, text + 1))
		{
			if (!message.changed)
			{
				return;
			}
			from = message.from;
			to = message.to;
			rdl = message.rdl;
			size = message.size;
		}
	}

	// The sender's name in front.
	const unsigned int client = from.id;
	PlayerData* player = nullptr;
	RenderDisplayList list;
	if (Players.is_valid(client))
	{
		player = &Players[client];
		list.nodes.push_back(StyleNode(STYLE_PLAYER_NAME));
		list.nodes.push_back(TextNode(player->has_character() ? player->get_character_name() : AsU16(L"<unnamed>"), -1));
	}
	else
	{
		list.nodes.push_back(StyleNode(STYLE_CONSOLE_NAME));
		list.nodes.push_back(TextNode(AsU16(L"CONSOLE"), -1));
	}
	list.nodes.push_back(TextNode(AsU16(L": "), -1));

	unsigned int total;
	if (!writer.write_buffer(list, chatBuffer, sizeof(chatBuffer), total))
	{
		GENERAL_NOTICE("Failed to encode chat sender name.\n");
		return;
	}

	// Then the message, or a note that it is too long. (The sizes are
	// compared without overflow; the shipped server added them.)
	if (size > sizeof(chatBuffer) - total)
	{
		TextRenderAttributes attributes;
		attributes.flags = 0x11;
		attributes.color = 0x1D1DBF;
		list.nodes.push_back(TRANode(attributes, 0xFFFFFFFF, 0));
		list.nodes.push_back(TextNode(AsU16(L"<message too big>"), -1));
		if (!writer.write_buffer(list, chatBuffer, sizeof(chatBuffer), total))
		{
			GENERAL_NOTICE("Failed to encode \"too big chat\" error message.\n");
			return;
		}
	}
	else
	{
		memcpy(chatBuffer + total, rdl, size);
		total += size;
	}

	// The hooks see the whole text.
	reader.extract_text_from_buffer(HookText(), TEXT_LENGTH, length, chatBuffer, total);

	if (!to.channel)
	{
		ChatToPlayer(client, from, to, total);
	}
	else if (to == CHATID_UNIVERSE)
	{
		ChatToUniverse(player, client, to, total);
	}
	else if (to == CHATID_SYSTEM)
	{
		ChatToSystem(player, system, to, total);
	}
	else if (to == CHATID_LOCAL)
	{
		ChatToLocal(player, client, from, to, total);
	}
	else if (to == CHATID_GROUP)
	{
		ChatToGroup(player, total);
	}
	else
	{
		GENERAL_NOTICE("Received message to unknown chat list. Ignoring.\n");
	}
}
