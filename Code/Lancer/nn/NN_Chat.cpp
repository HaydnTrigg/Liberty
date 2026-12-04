#include <Core/Immortal.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <wchar.h>

#include <list>
#include <map>
#include <memory>
#include <set>
#include <vector>

#include <windows.h>

#include <Common/Archetype.h>
#include <Common/BehaviorTypes.h>
#include <Common/BinaryRDLReader.h>
#include <Common/BinaryRDLWriter.h>
#include <Common/CEqObj.h>
#include <Common/CShip.h>
#include <Common/Common.h>
#include <Common/IBehaviorManager.h>
#include <Common/ImageNode.h>
#include <Common/JustifyNode.h>
#include <Common/ParagraphNode.h>
#include <Common/RDLRefNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/StyleCollection.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>
#include <Common/TextPtrNode.h>
#include <Common/TextRenderAttributes.h>
#include <Common/TRANode.h>
#include <Common/Universe.h>
#include <Core/Utf16.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <Server/FLNetTypes.h>
#include <Server/IServer.h>
#include <Shading/ITextureLibrary.h>
#include <x86math/3dMath.h>

#include "cmn/MiscUtil.h"
#include "cmn/PrimitiveBuilder.h"
#include "cmn/RenderStates.h"
#include "cmn/ResourceString.h"
#include "cmn/RGBA.h"
#include "Interface/Colors.h"
#include "Interface/Event.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/UIFastTable.h"
#include "Interface/Win3D.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/NN_Buttons.h"
#include "nn/NN_Chat.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "space/ClientHandlers.h"
#include "space/GameObject.h"
#include "space/HUD_Maneuvers.h"
#include "space/ObjDB.h"
#include "space/Space.h"

/*
 * nn/NN_Chat.cpp
 *
 * The multiplayer chat of the neural net.
 *
 * Every chat message becomes a line of the chat log: a pool of 32 display
 * lists that are reused oldest first. The log is shown whole in the chat
 * window's history and, for the lines of the last ten seconds, in the
 * message window over the game (MsgWin). The text input ("CTID") opens with
 * the chat key; Up / Down choose whom it sends to - the system, the group,
 * or one of the players - and Enter sends the text to the chat server in
 * the binary rich text form.
 *
 * The group's members are the players the server announced (their names
 * and the private list's columns: a number, the rank, the system), with the
 * channels (system, group, console) among them. The group window
 * (NN_GroupControl) shows the trade requests and group invitations that wait
 * for an answer, one at a time, and turns the group channel's messages into
 * lines of the log. The chat window (ChatControl) lists the channels and the
 * players; picking a row chooses whom the input sends to.
 *
 * The caches of system, ship and base names (as display lists) are the
 * chat's as well; the intro's character list uses them.
 */

namespace
{
	// ---- Text styles ------------------------------------------------------

	// The styles of the chat (StyleNode ids). Chat_RegisterStyles registers
	// most of them; the column titles' and the window titles' come from the
	// fonts file.
	const unsigned short STYLE_NAME = 0xD5EC;				// a player's name in the group window's request
	const unsigned short STYLE_CONSOLE = 0x73F7;
	const unsigned short STYLE_UNIVERSE = 0xD681;
	const unsigned short STYLE_LOCAL = 0x1D9D;
	const unsigned short STYLE_PLAYER = 0x8283;
	const unsigned short STYLE_GROUP = 0xBA28;
	const unsigned short STYLE_LIST_VALUE = 0x5203;
	const unsigned short STYLE_SELECTED_VALUE = 0x3DBC;
	const unsigned short STYLE_COLUMN = 0x3DF7;
	const unsigned short STYLE_COLUMN_SORTED = 0xDA80;
	const unsigned short STYLE_WINDOW_TITLE = 0xFAA9;

	// The registered styles that are plain attributes: the font byte and the
	// colour (red in the low byte).
	struct ChatStyle
	{
		unsigned short id;
		unsigned char font;
		unsigned int color;
	};

	const ChatStyle CHAT_STYLES[] =
	{
		{ STYLE_NAME, 0x10, 0xFFFFFF },
		{ STYLE_CONSOLE, 0x16, 0x1DBF3B },
		{ STYLE_UNIVERSE, 0x00, 0xFFFFFF },
		{ RICHTEXT_SYSTEM_STYLE, 0x00, 0xE0C387 },
		{ STYLE_LOCAL, 0x00, 0x1DBF3B },
		{ STYLE_PLAYER, 0x02, 0x1DBF3B },
		{ 0xE784, 0x01, 0xFFFFFF },
		{ RICHTEXT_NOTICE_STYLE, 0x01, 0x1D1DBF },
		{ STYLE_GROUP, 0x00, 0xFD7EFF },
		{ 0x66B7, 0x01, 0x52EAF5 },
		{ 0x2B34, 0x06, 0x52EAF5 },
		{ 0x66AC, 0x00, 0xFFFFFF },
		{ RICHTEXT_BUTTON_STYLE, 0x08, 0xE0C387 },
		{ RICHTEXT_TITLE_STYLE, 0x18, 0xE0C387 },
		{ RICHTEXT_SUBTITLE_STYLE, 0x18, 0xE0C387 },
		{ RICHTEXT_COLUMN_STYLE, 0x08, 0xE0C387 },
		{ RICHTEXT_COLUMN_SORTED_STYLE, 0x08, 0x52EAF5 },
		{ RICHTEXT_ROW_STYLE, 0x00, 0xE0C387 },
		{ RICHTEXT_ROW_SELECTED_STYLE, 0x00, 0x52EAF5 },
		{ RICHTEXT_ROW_INACTIVE_STYLE, 0x00, 0xB6B6B6 },
		{ STYLE_LIST_VALUE, 0x08, 0xE0C387 },
		{ STYLE_SELECTED_VALUE, 0x08, 0x52EAF5 },
		{ 0x867F, 0x08, 0xB6B6B6 }
	};

	// The styles registered in an interface colour.
	const unsigned short STYLE_TEXT_LARGE = 0x686C;

	// ---- String resources -------------------------------------------------

	const unsigned int IDS_TIP_SYSTEM = 0x1B76;
	const unsigned int IDS_TIP_LOCAL = 0x1B77;
	const unsigned int IDS_TIP_GROUP = 0x1B78;
	const unsigned int IDS_TIP_CONSOLE = 0x1B8C;
	const unsigned int IDS_TIP_PRIVATE_LIST = 0x1B74;
	const unsigned int IDS_TIP_HISTORY = 0x1B7C;
	const unsigned int IDS_TIP_ACCEPT = 0x1B80;
	const unsigned int IDS_TIP_DECLINE = 0x1B81;
	const unsigned int IDS_TIP_LEAVE = 0x1B82;
	const unsigned int IDS_TIP_REQUEST = 0x1B83;

	// The private list's column titles (the player, the number, the rank, the
	// system) and where the columns start.
	const unsigned int COLUMN_TITLES[4] = { 0x6002E, 0x6002D, 0x6002F, 0x60030 };
	const float COLUMN_POSITIONS[4] = { 0.0f, 0.086143f, 0.163329f, 0.234f };
	const int COLUMN_COUNT = 4;

	// ---- Layout -----------------------------------------------------------

	// The message window's two layouts (Chat_SetMessageWindowLayout).
	const Vector MESSAGE_POSITION0(-0.51f, 0.25f, -1.0f);
	const float MESSAGE_WIDTH0 = 1.0f;
	const float MESSAGE_HEIGHT0 = 0.39f;
	const Vector MESSAGE_POSITION1(-0.275f, 0.045f, -1.0f);
	const float MESSAGE_WIDTH1 = 0.56f;
	const float MESSAGE_HEIGHT1 = 0.39f;

	// The text input: its size and where it opens.
	const float INPUT_WIDTH = 0.46f;
	const float INPUT_HEIGHT = 0.065f;
	const float INPUT_X = INPUT_WIDTH * -0.5f;
	const float INPUT_Y = -0.265f;

	// The chat window: the history, the two lists and their titles.
	const float HISTORY_X = -0.05f;
	const float HISTORY_Y = 0.215f;
	const float HISTORY_WIDTH = 0.46f;
	const float HISTORY_HEIGHT = 0.335f;
	const float TITLE_HEIGHT = 0.03f;
	const float LIST_X = -0.45f;
	const float LIST_WIDTH = 0.35f;
	const float BROADCAST_Y = 0.215f;
	const float BROADCAST_HEIGHT = 0.05f;
	const float PRIVATE_Y = static_cast<float>(BROADCAST_Y - 0.075 - TITLE_HEIGHT);
	const float PRIVATE_HEIGHT = 0.235f;
	const int BROADCAST_ROWS = 2;
	const int PRIVATE_ROWS = 11;

	// The group window: the request's text, its title and the buttons.
	const float REQUEST_X = -0.23f;
	const float REQUEST_Y = 0.2f;
	const float REQUEST_WIDTH = 0.46f;
	const float REQUEST_HEIGHT = 0.15f;
	const float ATTENTION_TITLE_HEIGHT = 0.035f;
	const Vector GROUP_BUTTON_SIZE(0.089f, 0.021f, 0.0f);
	const Vector ACCEPT_POSITION(-0.11f, -0.03f, 0.0f);
	const Vector DECLINE_POSITION(0.12f, -0.03f, 0.0f);
	const Vector LEAVE_POSITION(0.0f, -0.1f, 0.0f);

	// The text input's colour for each destination.
	constexpr RGBA COLOR_UNIVERSE(255, 255, 255, 255);
	constexpr RGBA COLOR_GROUP(255, 126, 253, 255);
	// The input's background: a translucent dark blue.
	constexpr RGBA COLOR_INPUT_BACKGROUND(0, 0, 128, 176);

	// The textures of the chat (chat.txm).
	const char* const CHAT_TEXTURE_DIRECTORY = "Interface\\NeuroNet\\Chat\\";

	// The trade requests and invitations wait this long (ms) while the group
	// window is closed.
	const unsigned int REQUEST_TIMEOUT = 20000;

	// The time in whole seconds, as milliseconds: the time of the log's
	// lines and the requests.
	unsigned int ChatTime()
	{
		return static_cast<unsigned int>(clock()) / 1000 * 1000;
	}

	// Copies of the nodes of a display list appended to another.
	void AppendNodes(RenderDisplayList& list, const RenderDisplayList& other)
	{
		for (const RDLNodePtr& node : other.nodes)
			list.nodes.push_back(node);
	}

	// The text of an infocard (its last paragraph taken off) appended to the
	// list, after a style node when there is a style; without the infocard a
	// centred text that says what is missing.
	void ReadText(RenderDisplayList& list, unsigned short style, unsigned int ids, const wchar_t* fallback)
	{
		if (style != 0)
			list.nodes.push_back(StyleNode(style));
		if (RichText_ReadInfocard(ids, list))
			RichText_RemoveLastParagraph(list);
		else
		{
			list.nodes.push_back(JustifyNode(JUSTIFY_CENTER));
			list.nodes.push_back(TextNode(AsU16(fallback), -1));
		}
	}

	// ---- The log ----------------------------------------------------------

	// A line of the log: its text and when it was shown.
	struct ChatLine
	{
		void reset()
		{
			text.nodes.clear();
			time = 0;
		}

		RenderDisplayList text;
		unsigned int time = 0;
	};

	// A display list and the count of its changes (what a MsgWin shows).
	struct ChatText
	{
		int changes = 0;
		RenderDisplayList list;
	};

	// The chat log: the lines shown (oldest first) and the free ones; the
	// whole log and the recent lines as display lists of references to the
	// lines' texts. A line keeps its place in memory while it moves between
	// the two lists (splice).
	class ChatLog
	{
	public:
		ChatLog(int count, int maxLines, unsigned int maxAge) : maxAge(maxAge), maxLines(maxLines)
		{
			spare.resize(count);
		}

		// A line for a new message - the oldest one dropped when none is free
		// -, emptied, stamped and put last.
		RenderDisplayList& new_line()
		{
			if (spare.empty())
				drop_oldest();
			ChatLine& line = spare.front();
			line.reset();
			line.time = ChatTime();
			lines.splice(lines.end(), spare, spare.begin());
			return line.text;
		}

		// The line whose text this is taken out again (freed).
		void remove(const RenderDisplayList* text)
		{
			for (auto it = lines.begin(); it != lines.end(); ++it)
			{
				if (&it->text == text)
				{
					it->reset();
					spare.splice(spare.end(), lines, it);
					break;
				}
			}
		}

		// The whole log, then the recent lines, rebuilt.
		void rebuild()
		{
			rebuild_log();
			rebuild_recent();
		}

		// Each line's text by reference, then a paragraph.
		void rebuild_log()
		{
			log.list.nodes.clear();
			for (ChatLine& line : lines)
			{
				log.list.nodes.push_back(RDLRefNode(line.text));
				log.list.nodes.push_back(ParagraphNode());
			}
			log.changes++;
		}

		// The lines of the last maxAge milliseconds (at most maxLines + 1 of
		// them: as shipped, the count is tested before the line is counted),
		// oldest first; time is the oldest one's (now when there is none).
		void rebuild_recent()
		{
			const unsigned int now = ChatTime();
			time = now;
			int count = 0;
			auto it = lines.rbegin();
			for (; it != lines.rend(); ++it)
			{
				if (now - it->time > maxAge || count > maxLines)
					break;
				time = it->time;
				count++;
			}

			if (count > 0 || !recent.list.nodes.empty())
			{
				recent.list.nodes.clear();
				recent.changes++;
			}

			for (auto line = it.base(); line != lines.end(); ++line)
			{
				recent.list.nodes.push_back(RDLRefNode(line->text));
				recent.list.nodes.push_back(ParagraphNode());
			}
		}

		// Every line freed, both lists rebuilt (empty).
		void clear()
		{
			for (ChatLine& line : lines)
				line.reset();
			spare.splice(spare.end(), lines);
			rebuild();
		}

		ChatText log;					// every line
		ChatText recent;				// the lines shown lately
		unsigned int time = 0;			// the oldest recent line's
		unsigned int maxAge;			// ms
		int maxLines;

	private:
		// The oldest line freed, both lists rebuilt.
		void drop_oldest()
		{
			if (!lines.empty())
			{
				lines.front().reset();
				spare.splice(spare.end(), lines, lines.begin());
				rebuild();
			}
		}

		std::list<ChatLine> lines;
		std::list<ChatLine> spare;
	};

	// ---- The group's members ----------------------------------------------

	// The chat ids ordered by their value, highest first (the channels, then
	// the players, then the console).
	struct ChatIdGreater
	{
		bool operator()(const CHAT_ID& a, const CHAT_ID& b) const
		{
			return a.value() > b.value();
		}
	};

	struct ChatIdLess
	{
		bool operator()(const CHAT_ID& a, const CHAT_ID& b) const
		{
			return a.value() < b.value();
		}
	};

	// A member (a player or a channel): the name and the private list's
	// columns.
	struct GroupMember
	{
		RenderDisplayList name;
		int value = 0;					// the first column (MISCOBJUPDATE_4; 0: blank)
		int rank = 0;
		unsigned int system = 0;
	};

	class GroupMembers
	{
	public:
		typedef std::map<CHAT_ID, GroupMember, ChatIdGreater> Map;

		// A member added with a copy of the name and empty columns; one that
		// is there already gets the name and empty columns too.
		void add(const CHAT_ID& id, const RenderDisplayList& name)
		{
			auto it = members.find(id);
			if (it == members.end())
			{
				GroupMember& member = members[id];
				member.name = name;
				changes++;
				GENERAL_NOTICE("Channel add successful.\n");
			}
			else
			{
				GENERAL_NOTICE("Channel add attempted on existing channel. Modifying instead.\n");
				GroupMember& member = it->second;
				member.name = name;
				member.value = 0;
				member.rank = 0;
				member.system = 0;
				changes++;
			}
		}

		// A channel named by its infocard (nothing without the infocard).
		void add_name(const CHAT_ID& id, unsigned int ids)
		{
			RenderDisplayList name;
			if (RichText_ReadInfocard(ids, name))
				add(id, name);
		}

		void remove(const CHAT_ID& id)
		{
			auto it = members.find(id);
			if (it != members.end())
			{
				members.erase(it);
				changes++;
			}
		}

		// Every player taken out (the channels and the console stay).
		void remove_players()
		{
			for (auto it = members.begin(); it != members.end(); )
			{
				if (!it->first.channel && it->first != CHATID_CONSOLE)
					it = members.erase(it);
				else
					++it;
			}
			changes++;
		}

		bool has(const CHAT_ID& id) const
		{
			return members.find(id) != members.end();
		}

		// The member's name (nullptr: no such member).
		RenderDisplayList* find_name(const CHAT_ID& id)
		{
			auto it = members.find(id);
			return it != members.end() ? &it->second.name : nullptr;
		}

		GroupMember* find(const CHAT_ID& id)
		{
			auto it = members.find(id);
			return it != members.end() ? &it->second : nullptr;
		}

		Map members;
		int changes = 0;				// counts every change
	};

	// A row of the chat window's lists: a member and its id.
	struct GroupRow
	{
		CHAT_ID id;
		const GroupMember* member = nullptr;
	};

	// ---- Name caches ------------------------------------------------------

	// Names as display lists, each read once: the string resource of the
	// object's name as rich text, "????" without one.
	class NameCache
	{
	public:
		// The name's string resource of an object (false: no such object).
		typedef bool (*Lookup)(unsigned int id, unsigned int& ids);

		explicit NameCache(Lookup lookup) : lookup(lookup)
		{
		}

		RenderDisplayList& get(unsigned int id)
		{
			std::unique_ptr<RenderDisplayList>& entry = names[id];
			if (!entry)
			{
				entry = std::make_unique<RenderDisplayList>();
				unsigned int ids;
				if (!lookup(id, ids) || !RichText_ReadInfocard(ids, *entry))
				{
					entry->nodes.clear();
					entry->nodes.push_back(TextPtrNode(AsU16(L"????"), -1));
				}
			}
			return *entry;
		}

	private:
		Lookup lookup;
		std::map<unsigned int, std::unique_ptr<RenderDisplayList>> names;
	};

	bool SystemName(unsigned int id, unsigned int& ids)
	{
		const Universe::ISystem* system = Universe::get_system(id);
		if (system == nullptr)
			return false;
		ids = system->get_name();
		return true;
	}

	bool ShipName(unsigned int id, unsigned int& ids)
	{
		const Archetype::Ship* ship = Archetype::GetShip(id);
		if (ship == nullptr)
			return false;
		ids = ship->idsName;
		return true;
	}

	bool BaseName(unsigned int id, unsigned int& ids)
	{
		const Universe::IBase* base = Universe::get_base(id);
		if (base == nullptr)
			return false;
		ids = base->get_name();
		return true;
	}

	// ---- The windows ------------------------------------------------------

	// A trade request (a ship's) or a group invitation (ship 0) the group
	// window lists.
	struct TradeRequest
	{
		unsigned int time = 0;			// ChatTime()
		CHAT_ID client;					// who asks (CHATID_CONSOLE: nobody)
		unsigned int ship = 0;

		bool from(unsigned int id) const
		{
			return ship != 0 && ship == id;
		}
	};

	// A message on the group window's channel.
	struct GroupMessagePacket
	{
		int type;						// GroupMessage
		unsigned int player;
	};

	class NN_GroupControl : public WinControl
	{
	public:
		NN_GroupControl();
		~NN_GroupControl() override;

		bool setup(Win3D* parent, MsgArg param) override;
		void update() override;
		void update_disabled() override;
		bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		void set_members(GroupMembers* value);
		void show_first_request();
		void add_trade_request(unsigned int ship);
		void receive(const void* rdl, unsigned long length);
		bool drop_invites();
		void drop_invite(unsigned int player);
		void reset();

		GroupMembers* members;
		int membersChanges;					// the members' change count shown
		CHAT_ID requestClient;				// the request shown (CHATID_CONSOLE: none)
		unsigned int requestShip;			// and its ship (0: an invitation)
		std::set<CHAT_ID, ChatIdLess> groupPlayers;		// the players in this client's group
		std::list<TradeRequest> requests;

		RenderDisplayList leaveText;
		RenderDisplayList invitedText;
		RenderDisplayList tradeRequestText;
		RenderDisplayList acceptText;
		RenderDisplayList declineText;
		RenderDisplayList acceptTradeText;
		RenderDisplayList declineTradeText;
		RenderDisplayList noRequestText;
		RenderDisplayList inviteSentText;
		RenderDisplayList joinedText;
		RenderDisplayList newMemberText;
		RenderDisplayList leftText;
		RenderDisplayList memberLeftText;
		RenderDisplayList ownMissionText;
		RenderDisplayList onMissionText;
		RenderDisplayList inviteSelfText;
		RenderDisplayList inviteFullText;
		RenderDisplayList inviteMemberText;
		RenderDisplayList joinSelfText;
		RenderDisplayList notInvitedText;
		RenderDisplayList joinMemberText;
		RenderDisplayList joinFullText;
		RenderDisplayList notInGroupText;
		RenderDisplayList memberDiedText;
		RenderDisplayList titleText;

		ButtonControl* closeButton;
		RichTextWireButtonControl* leaveButton;		// active while the group has players
		RichTextWireButtonControl* acceptButton;
		RichTextWireButtonControl* declineButton;
		RichTextWin* requestDisplay;
		RichTextWin* attentionTitle;
	};

	// The chat's message window: the text of a ChatText, kept current.
	class MsgWin : public RichTextWin
	{
	public:
		// Never under the mouse.
		bool hit_test(const Vector& mouse) override
		{
			return false;
		}

		void update() override;

		void set_text(ChatText* value)
		{
			changes = 0;
			text = value;
		}

		void show_text();

		ChatText* text = nullptr;
		int changes = 0;				// the text's change count when shown
	};

	class ChatControl : public WinControl
	{
	public:
		// The data of a list's row: whom the chat sends to when it is picked.
		class RowData : public UIFastTable::RefCounter
		{
		public:
			explicit RowData(const CHAT_ID& id) : id(id)
			{
			}

			static RowData* get(const UIFastTable::Row* row)
			{
				return static_cast<RowData*>(row->data.ptr);
			}

			CHAT_ID id;
		};

		ChatControl();
		~ChatControl() override;

		bool setup(Win3D* parent, MsgArg param) override;
		void on_close() override;
		void update() override;
		bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
		int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

		void fill_broadcast(int pos, int count);
		void fill_private(int pos, int count);
		void fill_player(unsigned int row, const GroupRow& player, bool other);
		void update_ranges();
		void refresh();
		void open();
		void select(UIScrollTable* table);

		int membersChanges;
		RenderDisplayList historyTitleText;
		RenderDisplayList broadcastTitleText;
		RenderDisplayList privateTitleText;
		RenderDisplayList noneText;					// the first column without a number
		RenderDisplayList columnTitles[COLUMN_COUNT];
		TextRenderContext::Image* groupIcon;
		TextRenderContext::Image* systemIcon;
		TextRenderContext::Image* inactiveIcon;		// a channel that cannot be sent to
		TextRenderContext::Image* upPip;
		TextRenderContext::Image* downPip;
		unsigned int sortColumn;					// the private list's
		bool ascending[COLUMN_COUNT];				// each column's order
		GroupMembers* members;
		MsgWin* history;
		RichTextWin* historyTitle;
		RichTextWin* broadcastTitle;
		RichTextWin* privateTitle;
		UIScrollTable* broadcastList;
		UIScrollTable* privateList;
		ButtonControl* closeButton;
	};

	// A texture drawn as a quad of the size asked for, repeated over it.
	struct ChatImage
	{
		~ChatImage()
		{
			if (loaded)
				DALib::TextureLib->release_texture_id(texture);
			if (library != -1)
				ReleaseTextureLibrary(library);
		}

		// The texture of the name from the chat's texture library (loaded
		// once).
		void load()
		{
			if (library == -1)
			{
				char path[MAX_PATH];
				strcpy(path, CHAT_TEXTURE_DIRECTORY);
				strcat(path, "chat.txm");
				library = LoadTextureLibrary(path);
			}
			CRCString crcname = { name, DACOM_CRC::GetCRC32(name) };
			if (DALib::TextureLib->get_texture_id2(&crcname, &texture) == GR_OK)
				loaded = true;
		}

		bool draw(const Transform& transform, float w, float h);

		const char* name = nullptr;
		bool loaded = false;
		int library = -1;
		ITL_TEXTURE_ID texture = 0;
		float width = 0.0f;				// one repeat
		float height = 0.0f;
	};

	class ChatTextInputDisplay : public RichTextEditWin
	{
	public:
		bool setup(Win3D* parent, MsgArg param) override;
		void update() override;
		void draw() override;
		bool handle_key(const KeyMapState* state) override;
		bool handle(int event) override;
		// The pause key is the input's while it has the keys.
		void on_focus() override
		{
			add(USER_PAUSE);
		}

		void on_unfocus() override
		{
			remove(USER_PAUSE);
		}

		void next_target();
		void previous_target();
		void set_target(const CHAT_ID& id);

		GroupMembers* members = nullptr;
		int changes = 0;				// the members' change count seen
		bool showBackground = false;
		bool closeAfterSend = false;	// opened by Chat_OpenInput: closed after Enter
		ChatImage background;
		CHAT_ID to;						// whom the input sends to
		RenderDisplayList systemName;
		RenderDisplayList localName;
		RenderDisplayList groupName;
		RenderDisplayList consoleName;
		RenderDisplayList universeName;
	};

	// ---- The chat's state -------------------------------------------------

	ChatLog* chatLog = nullptr;
	NameCache* systemNames = nullptr;
	NameCache* shipNames = nullptr;
	NameCache* baseNames = nullptr;
	GroupMembers* groupMembers = nullptr;
	MsgWin* msgWindow = nullptr;
	NN_GroupControl* groupControl = nullptr;
	bool msgWindowShown = false;
	int motdVersion = 0;

	// Whom the chat sends to.
	CHAT_ID& ChatTarget()
	{
		static CHAT_ID target;
		return target;
	}

	// The message of the day.
	RenderDisplayList& Motd()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<RenderDisplayList> motdStorage;
		static RenderDisplayList& motd = motdStorage;
		return motd;
	}

	// What the log's lines start with: a player came, a player went, the
	// player's new and lost affiliation.
	struct ChatPrefixes
	{
		RenderDisplayList newPlayer;
		RenderDisplayList departingPlayer;
		RenderDisplayList newAffiliation;
		RenderDisplayList lostAffiliation;
	};

	ChatPrefixes& Prefixes()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<ChatPrefixes> prefixesStorage;
		static ChatPrefixes& prefixes = prefixesStorage;
		return prefixes;
	}

	// The group window lists players.
	bool GroupListed()
	{
		return groupControl != nullptr && !groupControl->groupPlayers.empty();
	}

	// A new line of the log taken out again.
	void DropLogLine(const RenderDisplayList* line)
	{
		if (chatLog != nullptr)
			chatLog->remove(line);
	}

	// The chat's text input ("CTID") opened - made and placed the first time
	// -, showing whom the chat sends to, focused; or closed (emptied,
	// unfocused, hidden).
	void Chat_OpenInput(bool open)
	{
		ChatTextInputDisplay* input = static_cast<ChatTextInputDisplay*>(Win3D_Find("CTID"));
		if (open)
		{
			if (input == nullptr)
			{
				input = static_cast<ChatTextInputDisplay*>(Win3D_CreateWindow("CTID", "ChatTextInputDisplay", nullptr, 0));
				if (input == nullptr)
					return;
				input->move_to(Vector(INPUT_X, INPUT_Y, -1.0f));
			}
			input->closeAfterSend = true;
			input->set_target(ChatTarget());
			input->focus();
			input->set_max_length(80);
			input->set_wrap(true);
			input->set_follow_end(true);
		}
		else if (input != nullptr)
		{
			input->clear_text();
			input->unfocus(true);
		}
	}

	// Whom the chat sends to set and shown by the text input, if it is open.
	void SetChatTarget(const CHAT_ID& id)
	{
		ChatTarget() = id;
		ChatTextInputDisplay* input = static_cast<ChatTextInputDisplay*>(Win3D_Find("CTID"));
		if (input != nullptr)
		{
			input->set_target(id);
			input->rebuild();
		}
	}

	// A new line of the log: the prefix and the text (the player's
	// affiliation changes).
	void AddLogLine(RenderDisplayList& prefix, const wchar_t* text)
	{
		RenderDisplayList* line = Chat_NewLogLine();
		line->nodes.push_back(RDLRefNode(prefix));
		line->nodes.push_back(TextNode(AsU16(text), -1));
		if (chatLog != nullptr)
			chatLog->rebuild();
	}

	// The chat key (multiplayer, with the message window shown) opens the
	// text input.
	struct ChatHandler : public Event::Handler
	{
		ChatHandler()
		{
			add(USER_CHAT);
		}

		bool handle(int event) override
		{
			if (event == USER_CHAT && !SinglePlayer() && msgWindowShown)
			{
				Chat_OpenInput(true);
				return true;
			}
			return false;
		}
	};

	ChatHandler chatHandler;

	WINFACTORY<ChatTextInputDisplay> textInputFactory("ChatTextInputDisplay");
	WINFACTORY<NN_GroupControl> groupControlFactory("NN_GroupControl");
	WINFACTORY<MsgWin> msgWinFactory("MsgWin");
	WINFACTORY<ChatControl> chatControlFactory("ChatControl");
}

// ---- ChatImage --------------------------------------------------------------

// Drawn in the transform's frame w wide and h down from its origin: no depth
// test, both sides, unlit, alpha blended; the texture repeated (one repeat
// per width / height) and tinted. False (nothing drawn) without the texture.
bool ChatImage::draw(const Transform& transform, float w, float h)
{
	if (width == 0.0f || height == 0.0f || !loaded)
		return false;

	set_render_states(DALib::Pipeline, flat_blend_states);
	set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
	set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSU, D3DTADDRESS_WRAP);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_ADDRESSV, D3DTADDRESS_WRAP);
	ITL_TEXTUREFRAME_IRP frame;
	if (DALib::TextureLib->get_texture_frame(texture, 0, &frame) == GR_OK)
	{
		DALib::Pipeline->set_texture_stage_texture(0,
			reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(frame.rp_texture_id)));
	}
	DALib::Pipeline->set_modelview(transform);

	PrimitiveBuilder builder(DALib::Pipeline);
	builder.Color4ub(COLOR_INPUT_BACKGROUND.r, COLOR_INPUT_BACKGROUND.g, COLOR_INPUT_BACKGROUND.b,
		COLOR_INPUT_BACKGROUND.a);
	builder.Begin(PB_QUADS);
	builder.TexCoord2f(0.0f, h / height);
	builder.Vertex2f(0.0f, 0.0f);
	builder.TexCoord2f(w / width, h / height);
	builder.Vertex2f(w, 0.0f);
	builder.TexCoord2f(w / width, 0.0f);
	builder.Vertex2f(w, -h);
	builder.TexCoord2f(0.0f, 0.0f);
	builder.Vertex2f(0.0f, -h);
	builder.End();
	return true;
}

// ---- ChatTextInputDisplay -----------------------------------------------------

// Outlined, with its background (ChatBackground); the destinations' names
// from their infocards; the group's members; styled; sending to the system.
bool ChatTextInputDisplay::setup(Win3D* parent, MsgArg param)
{
	bool result = RichTextWin::setup(parent, 0);
	outline = true;
	showBackground = true;
	closeAfterSend = false;
	background.width = 0.08f;
	background.height = 0.05333333f;
	background.name = "ChatBackground";
	width = INPUT_WIDTH;
	height = INPUT_HEIGHT;
	ReadText(systemName, 0, 0x6003B, L"DEBUG - system");
	ReadText(localName, 0, 0x6003A, L"DEBUG - local");
	ReadText(groupName, 0, 0x60039, L"DEBUG - group");
	ReadText(consoleName, 0, 0x60038, L"DEBUG - console");
	ReadText(universeName, 0, 0x6003C, L"DEBUG - universe");
	if (groupMembers != nullptr)
		members = groupMembers;
	set_use_style(true);
	set_target(CHATID_SYSTEM);
	rebuild();
	size = WinSize(width * 0.5f, height * 0.5f, 0.0f);
	mouseAreaOffset = Vector(width * 0.5f, height * 0.5f, 0.0f);
	zOrder = 7;
	layer = 7;
	return result;
}

// Whom the input sends to, the next one: from the system the group's first
// player (as shipped, the console when there is none), from a player the
// next one (after the last: the group), from the group the system again;
// the group only while the group window lists players. This client is
// skipped. A player the group no longer has: the console.
void ChatTextInputDisplay::next_target()
{
	CHAT_ID next;
	const CHAT_ID self(clientID);
	if (to == CHATID_SYSTEM)
	{
		next = CHATID_SYSTEM;
		for (const auto& entry : members->members)
		{
			if (!entry.first.channel && entry.first != self)
			{
				next = entry.first;
				break;
			}
		}
	}
	else if (to == CHATID_GROUP)
		next = CHATID_SYSTEM;
	else
	{
		auto it = members->members.find(to);
		if (it != members->members.end())
		{
			for (;;)
			{
				++it;
				if (it == members->members.end())
				{
					next = CHATID_GROUP;
					break;
				}
				if (it->first != self)
				{
					next = it->first;
					break;
				}
			}
		}
	}
	if (next == CHATID_GROUP && !GroupListed())
		next = CHATID_SYSTEM;
	set_target(next);
}

// The previous one: from the system the group (while the group window lists
// players), from the group or the system the last player (as shipped, the
// console, which sorts last), from a player the one before; a channel ends
// the search (the system then). This client is skipped.
void ChatTextInputDisplay::previous_target()
{
	CHAT_ID previous;
	const CHAT_ID self(clientID);
	if (to == CHATID_SYSTEM && GroupListed())
		previous = CHATID_GROUP;
	else if (to == CHATID_GROUP || to == CHATID_SYSTEM)
	{
		previous = CHATID_SYSTEM;
		for (auto it = members->members.rbegin(); it != members->members.rend(); ++it)
		{
			if (it->first.channel)
				break;
			if (it->first != self)
			{
				previous = it->first;
				break;
			}
		}
	}
	else
	{
		previous = CHATID_SYSTEM;
		auto it = members->members.find(to);
		// (Shipped, the step back from the first entry reached the map's
		// head, which ended the loop; here the first entry ends it.)
		if (it != members->members.end())
		{
			while (it != members->members.begin())
			{
				--it;
				if (it->first.channel)
					break;
				if (it->first != self)
				{
					previous = it->first;
					break;
				}
			}
		}
	}
	if (previous == CHATID_GROUP && !GroupListed())
		previous = CHATID_SYSTEM;
	set_target(previous);
}

// Whom the input sends to: the edit control's colour and the prefix - the
// destination's style, its name (a player's from the group's members) and
// "->" -, the text's style.
void ChatTextInputDisplay::set_target(const CHAT_ID& id)
{
	const wchar_t* text = L" ";
	const RenderDisplayList* name = nullptr;
	unsigned short style;
	if (id == CHATID_SYSTEM)
	{
		style = RICHTEXT_SYSTEM_STYLE;
		name = &systemName;
		set_outline_color(colorLightBlue);
	}
	else if (id == CHATID_LOCAL)
	{
		style = STYLE_LOCAL;
		name = &localName;
		set_outline_color(colorGreen);
	}
	else if (id == CHATID_GROUP)
	{
		style = STYLE_GROUP;
		name = &groupName;
		set_outline_color(COLOR_GROUP);
	}
	else if (id == CHATID_UNIVERSE)
	{
		style = STYLE_UNIVERSE;
		name = &universeName;
		set_outline_color(COLOR_UNIVERSE);
	}
	else if (id == CHATID_CONSOLE)
	{
		style = STYLE_CONSOLE;
		name = &consoleName;
		set_outline_color(colorGreen);
	}
	else
	{
		style = STYLE_PLAYER;
		if (members != nullptr)
			name = members->find_name(id);
		else
			text = L" ????";
		set_outline_color(colorGreen);
	}
	to = id;
	prefix.nodes.clear();
	prefix.nodes.push_back(StyleNode(style));
	prefix.nodes.push_back(TextNode(AsU16(text), -1));
	if (name != nullptr)
		AppendNodes(prefix, *name);
	prefix.nodes.push_back(TextNode(AsU16(L"->"), -1));
	get_style().nodes.clear();
	get_style().nodes.push_back(StyleNode(style));
}

// Every frame: when the group's members changed and the player the input
// sends to is gone, back to the system.
void ChatTextInputDisplay::update()
{
	if (members != nullptr && changes != members->changes)
	{
		if (!members->has(to))
		{
			SetChatTarget(CHATID_SYSTEM);
			rebuild();
		}
		changes = members->changes;
	}
	RichTextEditWin::update();
}

// The neural net's controls first; the background image over the window
// (loaded the first time).
void ChatTextInputDisplay::draw()
{
	NeuroNet_FlushControls();
	if (showBackground)
	{
		if (!background.loaded)
			background.load();
		background.draw(transform, width, height);
	}
	RichTextEditWin::draw();
}

// The pause key while the input has the keys: the input closed (as Escape)
// and the pause sent on.
bool ChatTextInputDisplay::handle(int event)
{
	if (event != USER_PAUSE)
		return RichTextEditWin::handle(event);
	clear_text();
	Chat_OpenInput(false);
	KeyMap_SendEvent(USER_PAUSE, false);
	return true;
}

// Enter: the text, if any, sent; the input closed. Escape: closed. Up /
// Down: the previous / next destination.
bool ChatTextInputDisplay::handle_key(const KeyMapState* state)
{
	if (state->down && active)
	{
		switch (state->key)
		{
		case VK_RETURN:
			if (get_text(nullptr, 0) > 0)
			{
				char buffer[1024];
				unsigned int written;
				BinaryRDLWriter writer;
				if (writer.write_buffer(text, buffer, sizeof(buffer), written) && g_pChatServer != nullptr)
					g_pChatServer->SubmitChat(CHAT_ID(clientID), written, buffer, to, -1);
			}
			clear_text();
			if (closeAfterSend)
			{
				Chat_OpenInput(false);
				closeAfterSend = false;
			}
			return true;

		case VK_ESCAPE:
			clear_text();
			Chat_OpenInput(false);
			return true;

		case VK_UP:
			previous_target();
			rebuild();
			return true;

		case VK_DOWN:
			next_target();
			rebuild();
			return true;
		}
	}
	return RichTextEditWin::handle_key(state);
}

// ---- NN_GroupControl --------------------------------------------------------

NN_GroupControl::NN_GroupControl() : members(nullptr), membersChanges(0), requestClient(CHATID_CONSOLE),
	requestShip(0), closeButton(nullptr), leaveButton(nullptr), acceptButton(nullptr), declineButton(nullptr),
	requestDisplay(nullptr), attentionTitle(nullptr)
{
}

NN_GroupControl::~NN_GroupControl()
{
	if (groupControl == this)
		groupControl = nullptr;
}

void NN_GroupControl::set_members(GroupMembers* value)
{
	members = value;
	show_first_request();
}

// The model, the texts (from their infocards), the request's text and title,
// the accept / decline / leave buttons and the close button; the group's
// members; the first request shown.
bool NN_GroupControl::setup(Win3D* parent, MsgArg param)
{
	if (!WinControl::setup(parent, 0))
		return false;
	offset = Vector(0.0f, 0.052f, 0.0f);
	set_model("Interface\\intro\\objects\\MULTI_attentionreq'd.cmp", nullptr);
	unknown2D2 = true;

	ReadText(invitedText, 0, 0x60064, L"DEBUG - You have received a group invitation from:");
	ReadText(tradeRequestText, 0, 0x6006F, L"DEBUG - You have received a trade request from:");
	ReadText(leaveText, RICHTEXT_BUTTON_STYLE, 0x60020, L"DEBUG - Leave Group");
	ReadText(acceptText, RICHTEXT_BUTTON_STYLE, 0x60013, L"DEBUG - Accept");
	ReadText(declineText, RICHTEXT_BUTTON_STYLE, 0x6001A, L"DEBUG - Decline");
	ReadText(acceptTradeText, RICHTEXT_BUTTON_STYLE, 0x60014, L"DEBUG - Accept Trade");
	ReadText(declineTradeText, RICHTEXT_BUTTON_STYLE, 0x6001B, L"DEBUG - Decline Trade");
	ReadText(noRequestText, RICHTEXT_TEXT_STYLE, 0x6006D, L"DEBUG - There are no outstanding group invitations.");
	ReadText(inviteSentText, RICHTEXT_NOTICE_STYLE, 0x60065, L"DEBUG - Group invitation sent to:");
	ReadText(joinedText, RICHTEXT_NOTICE_STYLE, 0x60067, L"DEBUG - You have joined into a group with:");
	ReadText(newMemberText, RICHTEXT_NOTICE_STYLE, 0x60066, L"DEBUG - New group member:");
	ReadText(leftText, RICHTEXT_NOTICE_STYLE, 0x60069, L"DEBUG - You have left your group.");
	ReadText(memberLeftText, RICHTEXT_NOTICE_STYLE, 0x60068, L"DEBUG - A group member has left:");
	ReadText(ownMissionText, RICHTEXT_NOTICE_STYLE, 0x60060, L"DEBUG - You must abort or complete your mission.");
	ReadText(onMissionText, RICHTEXT_NOTICE_STYLE, 0x60061,
		L"DEBUG - A player failed to join your group due to already being involved in a mission: ");
	ReadText(inviteSelfText, RICHTEXT_NOTICE_STYLE, 0x6005B, L"DEBUG - You cannot invite yourself to join a group.");
	ReadText(inviteFullText, RICHTEXT_NOTICE_STYLE, 0x60059, L"DEBUG - Your group is full.");
	ReadText(inviteMemberText, RICHTEXT_NOTICE_STYLE, 0x6005A,
		L"DEBUG - You cannot invite a player already in your group.");
	ReadText(joinSelfText, RICHTEXT_NOTICE_STYLE, 0x6005E, L"DEBUG - You cannot join your own group.");
	ReadText(notInvitedText, RICHTEXT_NOTICE_STYLE, 0x60062,
		L"DEBUG - You have not received an invitation to this group:");
	ReadText(joinMemberText, RICHTEXT_NOTICE_STYLE, 0x6005D, L"DEBUG - You are already a member of this group:");
	ReadText(joinFullText, RICHTEXT_NOTICE_STYLE, 0x6005C, L"DEBUG - Sorry, but this group is now full:");
	ReadText(notInGroupText, RICHTEXT_NOTICE_STYLE, 0x6005F,
		L"DEBUG - You cannot leave your group because you are not in a group.");
	ReadText(memberDiedText, RICHTEXT_NOTICE_STYLE, 0x60051, L"DEBUG - A player has died:");
	ReadText(titleText, 0, 0x60012, L"DEBUG - ATTENTION REQUIRED");

	requestDisplay = static_cast<RichTextWin*>(Win3D_CreateWindow("RequestDisplay", "RichTextWin", this, 0));
	if (requestDisplay != nullptr)
	{
		requestDisplay->set_position(Vector(REQUEST_X, REQUEST_Y, 0.0f));
		requestDisplay->set_size(REQUEST_WIDTH, REQUEST_HEIGHT);
		requestDisplay->set_auto_scroll_bar(true);
		requestDisplay->set_outline_color(colorLightBlueAlpha);
		requestDisplay->set_vertical_align(RICHTEXT_ALIGN_CENTER);
		requestDisplay->get_tool_tip()->ids = IDS_TIP_REQUEST;
		requestDisplay->set_has_tip(true);
	}
	acceptButton = create_rich_text_button("BtnAccept", "ui_select_item", ACCEPT_POSITION, GROUP_BUTTON_SIZE, false,
		false, IDS_TIP_ACCEPT, 0, 0, 0);
	(*acceptButton->richTextRef)->append(RDLRefNode(acceptText));
	declineButton = create_rich_text_button("BtnDecline", "ui_select_item", DECLINE_POSITION, GROUP_BUTTON_SIZE, false,
		false, IDS_TIP_DECLINE, 0, 0, 0);
	(*declineButton->richTextRef)->append(RDLRefNode(declineText));
	leaveButton = create_rich_text_button("BtnLeave", "ui_select_item", LEAVE_POSITION, GROUP_BUTTON_SIZE, false,
		false, IDS_TIP_LEAVE, 0, 0, 0);
	(*leaveButton->richTextRef)->append(RDLRefNode(leaveText));
	closeButton = create_button_control("BtnClose", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.23f, 0.23f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);
	attentionTitle = create_rich_text("AttentionTitle", REQUEST_WIDTH, ATTENTION_TITLE_HEIGHT,
		Vector(REQUEST_X, ATTENTION_TITLE_HEIGHT + REQUEST_Y, 0.0f), false);
	attentionTitle->append(StyleNode(RICHTEXT_TEXT_STYLE));
	attentionTitle->append(StyleNode(RICHTEXT_TITLE_STYLE));
	attentionTitle->append(RDLRefNode(titleText));
	leaveButton->show();
	acceptButton->show();
	declineButton->show();
	if (groupMembers != nullptr)
		set_members(groupMembers);
	show_first_request();
	requestClient = CHATID_CONSOLE;
	requestShip = 0;
	size.set(&object);
	return true;
}

// Shown: placed at the parent's position (as shipped, not made visible
// here); hidden: unlinked from the parent. The request shown again after
// either.
bool NN_GroupControl::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	switch (command)
	{
	case WIN_COMMAND_SHOW:
		if (parent != nullptr)
			move_to(parent->transform.translation);
		show_first_request();
		return true;

	case WIN_COMMAND_HIDE:
		if (parent != nullptr)
			Win3D_SetParent(this, nullptr);
		hide();
		show_first_request();
		return true;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

// While the window is not shown, the requests older than 20 seconds are
// dropped from the front (the server told of a ship's).
void NN_GroupControl::update_disabled()
{
	if (members != nullptr && !visible)
	{
		bool dropped = false;
		const unsigned int now = ChatTime();
		auto it = requests.begin();
		while (it != requests.end() && now - it->time > REQUEST_TIMEOUT)
		{
			if (it->client != CHATID_CONSOLE && it->ship != 0)
				g_pServer->StopTradeRequest(it->client.id);
			it = requests.erase(it);
			dropped = true;
		}
		if (dropped)
			show_first_request();
	}
	Win3D::update_disabled();
}

// Every frame: the request again when the group's members changed.
void NN_GroupControl::update()
{
	if (members != nullptr && membersChanges != members->changes)
	{
		membersChanges = members->changes;
		show_first_request();
	}
	Win3D::update();
}

// Accept: a ship's trade request taken (the player's ship targets the ship,
// the server asked), an invitation answered; decline: the server told for a
// ship's. Either drops the request; the neural net's window closes when none
// is left. Leave: the group left. Close: the neural net's window closed.
int NN_GroupControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED)
	{
		if (arg1 == reinterpret_cast<MsgArg>(acceptButton))
		{
			if (requestClient != CHATID_CONSOLE)
			{
				if (requestShip == 0)
					Chat_SendGroupMessage(GROUP_JOIN, requestClient);
				else
				{
					GameObject* own = ObjDB_FindByID(playerShip, OBJDB_SHIP);
					GameObject* other = ObjDB_FindByID(requestShip, OBJDB_SHIP);
					if (own != nullptr && other != nullptr)
					{
						Ship::cast(own)->get_cship()->set_target(other);
						g_pServer->RequestTrade(clientID, requestClient.id);
					}
				}
				requests.pop_front();
				show_first_request();
				if (requests.empty())
					NeuroNet_CloseWindow();
			}
			return 0;
		}
		if (arg1 == reinterpret_cast<MsgArg>(declineButton))
		{
			if (requestClient != CHATID_CONSOLE)
			{
				if (requestShip != 0)
					g_pServer->StopTradeRequest(requestClient.id);
				requests.pop_front();
				show_first_request();
				if (requests.empty())
					NeuroNet_CloseWindow();
			}
		}
		else if (arg1 == reinterpret_cast<MsgArg>(leaveButton))
		{
			Chat_SendGroupMessage(GROUP_LEAVE, CHAT_ID(clientID));
			return 0;
		}
		else if (arg1 == reinterpret_cast<MsgArg>(closeButton))
			NeuroNet_CloseWindow();
	}
	return WinControl::handle_message(message, arg1, arg2);
}

// The first request kept and shown: an invitation or a ship's trade request
// with the asking player's name, the accept / decline buttons active with
// their texts; none: the buttons inactive. While the window is hidden the
// main button shows it (red; its icon by the request). The leave button is
// active while the group has players.
void NN_GroupControl::show_first_request()
{
	requestClient = CHATID_CONSOLE;
	requestShip = 0;
	if (!requests.empty())
	{
		requestClient = requests.front().client;
		requestShip = requests.front().ship;
	}
	if (requestClient == CHATID_CONSOLE)
	{
		acceptButton->active = false;
		declineButton->active = false;
		requestDisplay->clear();
		requestDisplay->append(JustifyNode(JUSTIFY_CENTER));
		requestDisplay->append(StyleNode(RICHTEXT_TEXT_STYLE));
		requestDisplay->append(RDLRefNode(noRequestText));
		if (openMainButton != nullptr && !visible)
		{
			openMainButton->set_group_red(false);
			openMainButton->set_group_request(0);
		}
	}
	else
	{
		acceptButton->active = true;
		declineButton->active = true;
		requestDisplay->clear();
		requestDisplay->append(JustifyNode(JUSTIFY_CENTER));
		requestDisplay->append(StyleNode(RICHTEXT_TEXT_STYLE));
		RichTextWin* acceptLabel = *acceptButton->richTextRef;
		RichTextWin* declineLabel = *declineButton->richTextRef;
		acceptLabel->clear();
		declineLabel->clear();
		if (requestShip == 0)
		{
			requestDisplay->append(RDLRefNode(invitedText));
			acceptLabel->append(RDLRefNode(acceptText));
			declineLabel->append(RDLRefNode(declineText));
		}
		else
		{
			requestDisplay->append(RDLRefNode(tradeRequestText));
			acceptLabel->append(RDLRefNode(acceptTradeText));
			declineLabel->append(RDLRefNode(declineTradeText));
		}
		requestDisplay->append(ParagraphNode());
		requestDisplay->append(JustifyNode(JUSTIFY_CENTER));
		requestDisplay->append(StyleNode(STYLE_NAME));
		if (members != nullptr)
		{
			RenderDisplayList* name = members->find_name(requestClient);
			if (name != nullptr)
				requestDisplay->append(*name);
		}
		if (openMainButton != nullptr && !visible)
		{
			openMainButton->set_group_red(true);
			openMainButton->set_group_request(requestShip == 0 ? 2 : 1);
		}
	}
	leaveButton->active = !groupPlayers.empty();
}

// A trade request from the ship, unless one is listed: the ship's owner
// asks; a new line of the log with the player's name (taken out again when
// the group has no name for the player).
void NN_GroupControl::add_trade_request(unsigned int ship)
{
	for (const TradeRequest& request : requests)
	{
		if (request.from(ship))
			return;
	}

	TradeRequest request;
	request.ship = ship;
	GameObject* object = ObjDB_FindByID(ship, OBJDB_SHIP);
	if (object != nullptr)
		request.client = CHAT_ID(object->owner_player());
	request.time = ChatTime();
	requests.push_back(request);
	show_first_request();

	RenderDisplayList* line = Chat_NewLogLine();
	RenderDisplayList* name = groupMembers->find_name(request.client);
	if (name != nullptr)
	{
		line->nodes.push_back(StyleNode(RICHTEXT_NOTICE_STYLE));
		line->nodes.push_back(RDLRefNode(tradeRequestText));
		AppendNodes(*line, *name);
		if (chatLog != nullptr)
			chatLog->rebuild();
	}
	else
		DropLogLine(line);
}

// The invitations (the requests without a ship) dropped; whether there were
// any.
bool NN_GroupControl::drop_invites()
{
	bool dropped = false;
	auto it = requests.begin();
	while (it != requests.end())
	{
		if (it->ship == 0 && it->client != CHATID_CONSOLE)
		{
			it = requests.erase(it);
			dropped = true;
		}
		else
			++it;
	}
	return dropped;
}

// The player's invitation dropped, the request shown again.
void NN_GroupControl::drop_invite(unsigned int player)
{
	const CHAT_ID id(player);
	if (id == CHATID_CONSOLE)
		return;
	for (auto it = requests.begin(); it != requests.end(); ++it)
	{
		if (it->ship == 0 && it->client == id)
		{
			requests.erase(it);
			show_first_request();
			break;
		}
	}
}

// The group's players and the requests dropped.
void NN_GroupControl::reset()
{
	groupPlayers.clear();
	requests.clear();
	show_first_request();
}

// A message on the group's channel: by its type a new line of the log
// (mostly with the player's name), the group's players and the requests
// updated on the way. A player the group has no name for, an invitation that
// is listed already or a type the client does not take drops the line.
void NN_GroupControl::receive(const void* rdl, unsigned long length)
{
	if (length != sizeof(GroupMessagePacket))
	{
		GENERAL_NOTICE("Received mis-sized invite message.\n");
		return;
	}

	RenderDisplayList* line = Chat_NewLogLine();
	const GroupMessagePacket* message = static_cast<const GroupMessagePacket*>(rdl);
	const CHAT_ID player(message->player);

	// The text with the player's name (false: the group has no name for
	// the player).
	auto with_name = [&](RenderDisplayList& text) -> bool
	{
		RenderDisplayList* name = groupMembers->find_name(player);
		if (name == nullptr)
			return false;
		line->nodes.push_back(RDLRefNode(text));
		AppendNodes(*line, *name);
		return true;
	};

	bool shown = true;
	switch (message->type)
	{
	case GROUP_INVITE:
	case GROUP_LEAVE:
	case GROUP_JOIN:
		GENERAL_NOTICE("Received a group command on a client. This is illegal.\n");
		shown = false;
		break;

	case GROUP_INVITE_SENT:
		shown = with_name(inviteSentText);
		break;

	case GROUP_INVITED:
	{
		bool listed = false;
		for (const TradeRequest& request : requests)
		{
			if (request.client == player && request.ship == 0)
			{
				listed = true;
				break;
			}
		}
		if (listed)
		{
			shown = false;
			break;
		}
		TradeRequest request;
		request.client = player;
		request.time = ChatTime();
		requests.push_back(request);
		show_first_request();
		RenderDisplayList* name = groupMembers->find_name(player);
		if (name == nullptr)
		{
			shown = false;
			break;
		}
		line->nodes.push_back(StyleNode(RICHTEXT_NOTICE_STYLE));
		line->nodes.push_back(RDLRefNode(invitedText));
		AppendNodes(*line, *name);
		break;
	}

	case GROUP_JOINED:
		if (drop_invites())
			show_first_request();
		groupPlayers.insert(player);
		show_first_request();
		shown = with_name(joinedText);
		break;

	case GROUP_NEW_MEMBER:
		drop_invite(message->player);
		groupPlayers.insert(player);
		show_first_request();
		shown = with_name(newMemberText);
		break;

	case GROUP_LEFT:
		groupPlayers.clear();
		show_first_request();
		// A ship flying in formation flies freely again.
		if (hudManeuvers != nullptr)
		{
			CShip* ship = CShip::cast(Space_GetPlayer());
			if (ship != nullptr)
			{
				IBehaviorManager* behavior = ship->get_behavior_interface();
				if (behavior != nullptr && behavior->behaviorID == BEHAVIOR_FORMATION)
					hudManeuvers->start_maneuver(BEHAVIOR_FREE_FLIGHT, false);
			}
		}
		line->nodes.push_back(RDLRefNode(leftText));
		break;

	case GROUP_MEMBER_LEFT:
		groupPlayers.erase(player);
		show_first_request();
		shown = with_name(memberLeftText);
		break;

	case GROUP_ON_MISSION:
		if (message->player == clientID)
			line->nodes.push_back(RDLRefNode(ownMissionText));
		else
			shown = with_name(onMissionText);
		break;

	case GROUP_INVITE_SELF:
		line->nodes.push_back(RDLRefNode(inviteSelfText));
		break;

	case GROUP_INVITE_FULL:
		line->nodes.push_back(RDLRefNode(inviteFullText));
		break;

	case GROUP_INVITE_MEMBER:
		shown = with_name(inviteMemberText);
		break;

	case GROUP_JOIN_SELF:
		line->nodes.push_back(RDLRefNode(joinSelfText));
		break;

	case GROUP_NOT_INVITED:
		shown = with_name(notInvitedText);
		break;

	case GROUP_JOIN_MEMBER:
		shown = with_name(joinMemberText);
		break;

	case GROUP_JOIN_FULL:
		shown = with_name(joinFullText);
		break;

	case GROUP_NOT_IN_GROUP:
		line->nodes.push_back(RDLRefNode(notInGroupText));
		break;

	case GROUP_MEMBER_DIED:
		shown = with_name(memberDiedText);
		break;

	default:
		shown = false;
		break;
	}

	if (!shown)
		DropLogLine(line);
	else if (chatLog != nullptr)
		chatLog->rebuild();
}

// ---- ChatControl ------------------------------------------------------------

namespace
{
	// The private list's comparers by column - the name, the number, the rank,
	// the system's name - ascending and descending (qsort).
	int CompareName(const void* a, const void* b)
	{
		return lex_compare(static_cast<const GroupRow*>(a)->member->name,
			static_cast<const GroupRow*>(b)->member->name, false);
	}

	int CompareValue(const void* a, const void* b)
	{
		return static_cast<const GroupRow*>(a)->member->value - static_cast<const GroupRow*>(b)->member->value;
	}

	int CompareRank(const void* a, const void* b)
	{
		return static_cast<const GroupRow*>(a)->member->rank - static_cast<const GroupRow*>(b)->member->rank;
	}

	int CompareSystem(const void* a, const void* b)
	{
		return lex_compare(systemNames->get(static_cast<const GroupRow*>(a)->member->system),
			systemNames->get(static_cast<const GroupRow*>(b)->member->system), false);
	}

	int CompareNameDescending(const void* a, const void* b)
	{
		return -CompareName(a, b);
	}

	int CompareValueDescending(const void* a, const void* b)
	{
		return CompareValue(b, a);
	}

	int CompareRankDescending(const void* a, const void* b)
	{
		return CompareRank(b, a);
	}

	int CompareSystemDescending(const void* a, const void* b)
	{
		return -CompareSystem(a, b);
	}

	typedef int (*Comparer)(const void*, const void*);
	const Comparer ASCENDING_COMPARERS[COLUMN_COUNT] = { CompareName, CompareValue, CompareRank, CompareSystem };
	const Comparer DESCENDING_COMPARERS[COLUMN_COUNT] = { CompareNameDescending, CompareValueDescending,
		CompareRankDescending, CompareSystemDescending };

	// The lists' scroll bars moved: the list filled from the new position.
	void BroadcastScrolled(void* data, int pos, int count)
	{
		if (data != nullptr)
			static_cast<ChatControl*>(data)->fill_broadcast(pos, count);
	}

	void PrivateScrolled(void* data, int pos, int count)
	{
		if (data != nullptr)
			static_cast<ChatControl*>(data)->fill_private(pos, count);
	}
}

ChatControl::ChatControl() : membersChanges(0), groupIcon(nullptr), systemIcon(nullptr), inactiveIcon(nullptr),
	upPip(nullptr), downPip(nullptr), sortColumn(1), ascending{}, members(nullptr), history(nullptr),
	historyTitle(nullptr), broadcastTitle(nullptr), privateTitle(nullptr), broadcastList(nullptr),
	privateList(nullptr), closeButton(nullptr)
{
}

ChatControl::~ChatControl()
{
}

// The lists' ranges, then both lists filled again from their scroll
// positions.
void ChatControl::refresh()
{
	update_ranges();
	fill_private(privateList->get_pos(), privateList->get_row_count());
	fill_broadcast(broadcastList->get_pos(), broadcastList->get_row_count());
}

// Opened at the parent's place: the lists filled again, the history at its
// end, the message window hidden.
void ChatControl::open()
{
	if (parent != nullptr)
		move_to(parent->transform.translation);
	refresh();
	show();
	history->update();
	history->layout();
	history->scroll_to_end();
	if (msgWindow != nullptr)
		msgWindow->hide();
}

// A row picked in a list: whom it sends to (the system without one); a new
// one is the chat's target and the lists are filled again.
void ChatControl::select(UIScrollTable* table)
{
	CHAT_ID id = CHATID_SYSTEM;
	unsigned int row;
	if (table->get_selection(row))
	{
		RowData* data = RowData::get(table->get_row(row));
		if (data != nullptr)
			id = data->id;
	}
	if (id != ChatTarget())
	{
		SetChatTarget(id);
		refresh();
	}
}

// The broadcast list from a row on: the channels - the one the chat sends to
// selected, the others in their kind's style; the group only while the group
// window has players (else dimmed, its icon the inactive one) -, their tool
// tips and icons, each row's id; the rows past them emptied.
void ChatControl::fill_broadcast(int pos, int count)
{
	if (members == nullptr)
		return;
	const CHAT_ID current = ChatTarget();
	std::vector<GroupRow> rows;
	for (const auto& entry : members->members)
	{
		if (entry.first.channel)
			rows.push_back({ entry.first, &entry.second });
	}
	const int n = static_cast<int>(rows.size());

	broadcastList->clear_selection();
	int i = 0;
	for (; pos + i < n && i < count; i++)
	{
		const GroupRow& entry = rows[pos + i];
		RenderDisplayList* cell;
		if (!broadcastList->get_cell(i, 0, cell))
			continue;
		bool enabled = true;
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_LEFT));
		if (entry.id == current)
			cell->nodes.push_back(StyleNode(RICHTEXT_ROW_SELECTED_STYLE));
		else
		{
			cell->nodes.push_back(StyleNode(STYLE_PLAYER));
			if (entry.id == CHATID_SYSTEM)
				cell->nodes.push_back(StyleNode(RICHTEXT_SYSTEM_STYLE));
			else if (entry.id == CHATID_LOCAL)
				cell->nodes.push_back(StyleNode(STYLE_LOCAL));
			else if (entry.id == CHATID_GROUP)
			{
				cell->nodes.push_back(StyleNode(RICHTEXT_SYSTEM_STYLE));
				if (groupControl != nullptr)
					enabled = !groupControl->groupPlayers.empty();
			}
			else if (entry.id == CHATID_CONSOLE)
				cell->nodes.push_back(StyleNode(STYLE_CONSOLE));
			else if (entry.id == CHATID_UNIVERSE)
				cell->nodes.push_back(StyleNode(STYLE_UNIVERSE));
			else
				cell->nodes.push_back(StyleNode(STYLE_PLAYER));
		}

		unsigned int tip = 0;
		if (entry.id == CHATID_SYSTEM)
			tip = IDS_TIP_SYSTEM;
		else if (entry.id == CHATID_LOCAL)
			tip = IDS_TIP_LOCAL;
		else if (entry.id == CHATID_GROUP)
			tip = IDS_TIP_GROUP;
		else if (entry.id == CHATID_CONSOLE)
			tip = IDS_TIP_CONSOLE;
		ToolTipInfo* info = broadcastList->get_row_tip(i);
		if (info != nullptr)
			info->ids = tip;

		if (!enabled)
			cell->nodes.push_back(StyleNode(RICHTEXT_ROW_INACTIVE_STYLE));
		cell->nodes.push_back(TextNode(AsU16(L"  "), -1));
		if (enabled)
		{
			if (entry.id == CHATID_SYSTEM)
				cell->nodes.push_back(ImageNode(systemIcon));
			else if (entry.id == CHATID_GROUP)
				cell->nodes.push_back(ImageNode(groupIcon));
		}
		else
			cell->nodes.push_back(ImageNode(inactiveIcon));
		cell->nodes.push_back(TextNode(AsU16(L"  "), -1));
		AppendNodes(*cell, entry.member->name);

		UIFastTable::Row* row = broadcastList->get_row(i);
		row->highlight = enabled;
		row->selectable = enabled;
		row->line = true;
		RowData::get(row)->id = entry.id;
		if (entry.id == current)
			broadcastList->select(i);
		broadcastList->update_cell(i, 0);
	}
	for (; i < count; i++)
	{
		broadcastList->clear_cell(i, 0);
		UIFastTable::Row* row = broadcastList->get_row(i);
		row->highlight = false;
		row->selectable = false;
		row->line = false;
	}
}

// A player's two rows of the private list: the first his name over the four
// columns (this client dimmed), the second the number (else "none"), the
// rank and the system's name; both one group, picked and marked only for the
// other players; the player the chat sends to selected.
void ChatControl::fill_player(unsigned int row, const GroupRow& player, bool other)
{
	const bool current = player.id == ChatTarget();
	RenderDisplayList* cell;
	if (privateList->get_cell(row, 0, cell))
	{
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_LEFT));
		cell->nodes.push_back(StyleNode(current ? RICHTEXT_ROW_SELECTED_STYLE : RICHTEXT_ROW_STYLE));
		if (!other)
			cell->nodes.push_back(StyleNode(RICHTEXT_ROW_INACTIVE_STYLE));
		AppendNodes(*cell, player.member->name);
		privateList->set_cell_span(row, 0, true);
		privateList->update_cell(row, 0);
	}
	for (int column = 1; column < COLUMN_COUNT; column++)
	{
		if (privateList->get_cell(row, column, cell))
			cell->nodes.clear();
	}
	UIFastTable::Row* first = privateList->get_row(row);
	first->highlight = other;
	first->selectable = other;
	first->line = true;
	first->group = row;
	RowData::get(first)->id = player.id;
	if (current)
		privateList->select(row);

	row++;
	UIFastTable::Row* second = privateList->get_row(row);
	if (second == nullptr)
		return;
	const unsigned short valueStyle = current ? STYLE_SELECTED_VALUE : STYLE_LIST_VALUE;
	wchar_t text[16];
	if (privateList->get_cell(row, 1, cell))
	{
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		cell->nodes.push_back(StyleNode(valueStyle));
		if (player.member->value != 0)
		{
			swprintf(text, 16, L"%u", player.member->value);
			cell->nodes.push_back(TextNode(AsU16(text), -1));
		}
		else
			cell->nodes.push_back(RDLRefNode(noneText));
		privateList->set_cell_span(row, 1, false);
		privateList->update_cell(row, 1);
	}
	if (privateList->get_cell(row, 2, cell))
	{
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		cell->nodes.push_back(StyleNode(valueStyle));
		swprintf(text, 16, L"%u", player.member->rank);
		cell->nodes.push_back(TextNode(AsU16(text), -1));
		privateList->set_cell_span(row, 2, false);
		privateList->update_cell(row, 2);
	}
	if (privateList->get_cell(row, 3, cell))
	{
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		cell->nodes.push_back(StyleNode(valueStyle));
		if (systemNames != nullptr)
			cell->nodes.push_back(RDLRefNode(systemNames->get(player.member->system)));
		privateList->set_cell_span(row, 3, false);
		privateList->update_cell(row, 3);
	}
	second->highlight = other;
	second->selectable = other;
	second->line = false;
	second->group = row - 1;
	RowData::get(second)->id = player.id;
}

// The private list from a row on: the players - this client first, then
// the players in the group, then the others, each part sorted by the column -
// two rows each (fill_player), the column titles (the sorted one marked
// with its arrow), the rows past them emptied; the title with the players'
// count.
void ChatControl::fill_private(int pos, int count)
{
	if (members == nullptr)
		return;
	const CHAT_ID self(clientID);
	auto listed = [&](const CHAT_ID& id) { return !id.channel && id != CHATID_CONSOLE; };
	auto grouped = [&](const CHAT_ID& id)
	{
		return id != self && groupControl != nullptr && groupControl->groupPlayers.count(id) != 0;
	};

	// The other players start after the group's players among the members.
	std::vector<GroupRow> rows(members->members.size());
	int inGroup = 0;
	for (const auto& entry : members->members)
	{
		if (listed(entry.first) && grouped(entry.first))
			inGroup++;
	}
	int total = 0;
	int groupCount = 0;
	int otherCount = 0;
	for (const auto& entry : members->members)
	{
		const CHAT_ID& id = entry.first;
		if (!listed(id))
			continue;
		GroupRow* row;
		if (id == self)
		{
			row = &rows[0];
			total++;
		}
		else if (grouped(id))
			row = &rows[1 + groupCount++];
		else
			row = &rows[inGroup + 1 + otherCount++];
		row->id = id;
		row->member = &entry.second;
	}
	total += otherCount + groupCount;

	const Comparer comparer = ascending[sortColumn] ? ASCENDING_COMPARERS[sortColumn]
		: DESCENDING_COMPARERS[sortColumn];
	if (groupCount != 0)
		qsort(&rows[1], groupCount, sizeof(GroupRow), comparer);
	if (otherCount != 0)
		qsort(&rows[groupCount + 1], otherCount, sizeof(GroupRow), comparer);

	for (int column = 0; column < COLUMN_COUNT; column++)
	{
		RenderDisplayList* cell;
		if (!privateList->get_cell(0, column, cell))
			continue;
		cell->nodes.clear();
		cell->nodes.push_back(JustifyNode(JUSTIFY_CENTER));
		const bool sorted = column == static_cast<int>(sortColumn);
		cell->nodes.push_back(StyleNode(sorted ? STYLE_COLUMN_SORTED : STYLE_COLUMN));
		cell->nodes.push_back(RDLRefNode(columnTitles[column]));
		if (sorted)
			cell->nodes.push_back(ImageNode(ascending[column] ? downPip : upPip));
	}
	UIFastTable::Row* header = privateList->get_row(0);
	header->highlight = false;
	header->selectable = false;
	privateList->clear_selection();

	unsigned int row = 1;
	for (int i = static_cast<unsigned int>(pos) >> 1; i < total; i++, row += 2)
	{
		if (row >= privateList->get_row_count())
			break;
		fill_player(row, rows[i], rows[i].id != self);
	}
	bool first = true;
	for (; row < static_cast<unsigned int>(count); row++)
	{
		for (int column = 0; column < COLUMN_COUNT; column++)
			privateList->clear_cell(row, column);
		UIFastTable::Row* tableRow = privateList->get_row(row);
		tableRow->highlight = false;
		tableRow->selectable = false;
		tableRow->line = first;
		first = false;
	}

	privateTitle->clear();
	privateTitle->append(RDLRefNode(privateTitleText));
	wchar_t text[64];
	swprintf(text, 64, L" (%d)", total);
	privateTitle->append(TextNode(AsU16(text), -1));
}

// The private list's images let go, then WinControl's.
void ChatControl::on_close()
{
	DeviceTRC& context = privateList->get_context();
	context.destroy_image(upPip);
	context.destroy_image(downPip);
	context.destroy_image(groupIcon);
	context.destroy_image(systemIcon);
	context.destroy_image(inactiveIcon);
	WinControl::on_close();
}

// The model, the titles, the history (the log), the close button, the
// broadcast list (2 rows) and the private list (11 rows of 4 columns), the
// icons, the titles' windows; the group's members; the lists filled.
bool ChatControl::setup(Win3D* parent, MsgArg param)
{
	if (!WinControl::setup(parent, 0))
		return false;
	offset = Vector(0.0f, 0.056f, 0.0f);
	set_model("Interface\\NeuroNet\\Chat\\CHAT_background.cmp", nullptr);
	unknown2D2 = true;
	ReadText(broadcastTitleText, STYLE_WINDOW_TITLE, 0x6002C, L"DEBUG - Broadcast Channels");
	ReadText(historyTitleText, STYLE_WINDOW_TITLE, 0x60032, L"DEBUG - Chat History");
	ReadText(privateTitleText, STYLE_WINDOW_TITLE, 0x60033, L"DEBUG - Private Channels");
	ReadText(noneText, 0, 0x60054, L"DEBUG - None");
	for (int i = 0; i < COLUMN_COUNT; i++)
	{
		if (RichText_ReadInfocard(COLUMN_TITLES[i], columnTitles[i]))
			RichText_RemoveLastParagraph(columnTitles[i]);
	}

	history = static_cast<MsgWin*>(Win3D_CreateWindow("HistoryDisplay", "MsgWin", this, 0));
	if (history != nullptr)
	{
		history->set_position(Vector(HISTORY_X, HISTORY_Y, 0.0f));
		history->set_size(HISTORY_WIDTH, HISTORY_HEIGHT);
		history->set_auto_scroll_bar(true);
		history->set_text(chatLog != nullptr ? &chatLog->log : nullptr);
		history->set_outline_color(colorLightBlueAlpha);
		history->set_outline(false);
		history->set_follow_end(true);
		history->get_tool_tip()->ids = IDS_TIP_HISTORY;
		history->set_has_tip(true);
	}
	closeButton = create_button_control("BtnCCClose", "Interface\\NeuroNet\\Inventory\\X.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.44f, 0.23f, 0.0f), nullptr, Vector(0.02f, 0.02f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);

	UIFastTable::Create create;
	create.width = LIST_WIDTH;
	create.height = BROADCAST_HEIGHT;
	create.rows = BROADCAST_ROWS;
	create.columns = 1;
	broadcastList = static_cast<UIScrollTable*>(Win3D_CreateWindow("BroadcastList", "UIScrollTable", this,
		reinterpret_cast<MsgArg>(&create)));
	if (broadcastList != nullptr)
	{
		broadcastList->set_position(Vector(LIST_X, BROADCAST_Y, 0.0f));
		broadcastList->set_line_color(colorLightBlueAlpha);
		broadcastList->set_resizable(false, false);
		broadcastList->set_single_line(true);
		broadcastList->set_border(false, false, false, true);
		broadcastList->set_selection_bar(false);
		broadcastList->set_tip_mode(UIFastTable::TIP_ROW);
		broadcastList->set_has_tip(true);
		broadcastList->set_scroll_distance(broadcastList->get_margin() * 4.0f);
		broadcastList->set_callback(BroadcastScrolled, this);
		for (int i = 0; i < BROADCAST_ROWS; i++)
		{
			UIFastTable::Row* row = broadcastList->get_row(i);
			if (row != nullptr)
			{
				RowData* data = new RowData(CHATID_SYSTEM);
				row->data = data;
				data->release();
			}
		}
	}
	create.width = LIST_WIDTH;
	create.height = PRIVATE_HEIGHT;
	create.rows = PRIVATE_ROWS;
	create.columns = COLUMN_COUNT;
	privateList = static_cast<UIScrollTable*>(Win3D_CreateWindow("PrivateList", "UIScrollTable", this,
		reinterpret_cast<MsgArg>(&create)));
	if (privateList != nullptr)
	{
		privateList->set_position(Vector(LIST_X, PRIVATE_Y, 0.0f));
		privateList->set_line_color(colorLightBlueAlpha);
		privateList->set_resizable(false, false);
		privateList->set_single_line(true);
		privateList->set_column_lines(false);
		privateList->set_border(false, false, false, true);
		privateList->set_selection_bar(false);
		privateList->set_margins(2, 0);
		privateList->set_tip_mode(UIFastTable::TIP_TABLE);
		privateList->get_tool_tip()->ids = IDS_TIP_PRIVATE_LIST;
		privateList->set_has_tip(true);
		privateList->set_scroll_distance(privateList->get_margin() * 4.0f);
		privateList->set_callback(PrivateScrolled, this);
		for (int i = 0; i < PRIVATE_ROWS; i++)
		{
			UIFastTable::Row* row = privateList->get_row(i);
			if (row != nullptr)
			{
				RowData* data = new RowData(CHATID_SYSTEM);
				row->data = data;
				data->release();
			}
		}
		UITableState state;
		privateList->get_state(state);
		for (int column = 0; column < COLUMN_COUNT; column++)
			state.columns[column] = COLUMN_POSITIONS[column];
		privateList->set_state(state);
	}

	DeviceTRC& context = privateList->get_context();
	upPip = context.create_image("interface\\intro\\images\\uppip.bmp");
	downPip = context.create_image("interface\\intro\\images\\DownPip.bmp");
	groupIcon = context.create_image("interface\\intro\\images\\GroupColor.bmp");
	systemIcon = context.create_image("interface\\intro\\images\\SystemColor.bmp");
	inactiveIcon = context.create_image("interface\\intro\\images\\InactiveColor.bmp");
	broadcastTitle = create_rich_text("BroadcastTitle", LIST_WIDTH, TITLE_HEIGHT,
		Vector(LIST_X, TITLE_HEIGHT + BROADCAST_Y, 0.0f), false);
	broadcastTitle->append(RDLRefNode(broadcastTitleText));
	historyTitle = create_rich_text("HistoryTitle", LIST_WIDTH, TITLE_HEIGHT,
		Vector(HISTORY_X, TITLE_HEIGHT + HISTORY_Y, 0.0f), false);
	historyTitle->append(RDLRefNode(historyTitleText));
	privateTitle = create_rich_text("PrivateTitle", LIST_WIDTH, TITLE_HEIGHT,
		Vector(LIST_X, TITLE_HEIGHT + PRIVATE_Y, 0.0f), false);
	privateTitle->append(RDLRefNode(privateTitleText));
	if (groupMembers != nullptr)
		members = groupMembers;
	refresh();
	size.set(&object);
	return true;
}

// Opened at the parent's place; closed: unlinked, hidden, the message
// window shown again if it was. A row picked in a list: the chat's target.
// A column of the private list clicked: the sorted column's order turned,
// else that column sorted by.
bool ChatControl::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	const bool fromList = arg1 == reinterpret_cast<MsgArg>(broadcastList) ||
		arg1 == reinterpret_cast<MsgArg>(privateList);
	switch (command)
	{
	case WIN_COMMAND_SHOW:
		open();
		return true;

	case WIN_COMMAND_HIDE:
		if (parent != nullptr)
			Win3D_SetParent(this, nullptr);
		hide();
		if (msgWindow != nullptr)
		{
			if (msgWindowShown)
				msgWindow->show();
			else
				msgWindow->hide();
		}
		return true;

	case TABLE_SELECTED:
		if (fromList)
		{
			select(reinterpret_cast<UIScrollTable*>(arg1));
			return true;
		}
		break;

	case TABLE_CLICKED:
		if (fromList)
		{
			if (arg1 == reinterpret_cast<MsgArg>(privateList))
			{
				const unsigned int column = arg2 & 0xFFFF;
				if ((arg2 & 0xFFFF0000) == 0 && column < COLUMN_COUNT)
				{
					if (column == sortColumn)
						ascending[sortColumn] = !ascending[sortColumn];
					else
						sortColumn = column;
					refresh();
				}
			}
			return true;
		}
		break;

	case TABLE_DOUBLECLICKED:
		if (fromList)
			return true;
		break;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

// The close button closes the neural net's window.
int ChatControl::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	if (message == WIN_CLICKED && arg1 == reinterpret_cast<MsgArg>(closeButton))
	{
		NeuroNet_CloseWindow();
		return 1;
	}
	return WinControl::handle_message(message, arg1, arg2);
}

// Every frame: the lists again when the group's members changed.
void ChatControl::update()
{
	if (members != nullptr && membersChanges != members->changes)
	{
		refresh();
		membersChanges = members->changes;
	}
	Win3D::update();
}

// The ranges: the private list two rows for each player and one fixed row
// (the column titles), the broadcast list a row for each channel.
void ChatControl::update_ranges()
{
	int players = 0;
	int channels = 0;
	if (members != nullptr)
	{
		for (const auto& entry : members->members)
		{
			if (entry.first == CHATID_CONSOLE)
				continue;
			if (entry.first.channel)
				channels++;
			else
				players++;
		}
	}
	privateList->set_range(players * 2, 1);
	broadcastList->set_range(channels, 0);
}

// ---- MsgWin -----------------------------------------------------------------

// Every frame: the player's affiliation changes become lines of the log (the
// new group's name and the one left) and are forgotten; the recent lines
// rebuilt once the oldest is too old, the text shown again when it changed.
void MsgWin::update()
{
	std::map<unsigned int, unsigned int>* changed = Reputation::GetChangedAffiliationClientMap();
	if (changed != nullptr)
	{
		for (auto it = changed->begin(); it != changed->end(); ++it)
		{
			const unsigned int faction = it->second;
			if (it->first != clientID)
				continue;
			unsigned int old = static_cast<unsigned int>(-1);
			Reputation::Vibe::GetAffiliation(Player_GetReputation(), old, false);
			wchar_t name[128];
			if (faction != static_cast<unsigned int>(-1))
			{
				if (!LoadResourceString(resourceModule, Reputation::get_name(faction), name, 128))
					name[0] = 0;
				AddLogLine(Prefixes().newAffiliation, name);
			}
			if (old != static_cast<unsigned int>(-1))
			{
				if (!LoadResourceString(resourceModule, Reputation::get_name(old), name, 128))
					name[0] = 0;
				AddLogLine(Prefixes().lostAffiliation, name);
			}
		}
		changed->clear();
	}
	if (text != nullptr)
	{
		if (chatLog != nullptr && ChatTime() - chatLog->time > chatLog->maxAge)
			chatLog->rebuild_recent();
		if (changes != text->changes)
			show_text();
	}
	RichTextWin::update();
}

// The window's text again: the chat text's list by reference.
void MsgWin::show_text()
{
	if (text != nullptr)
	{
		clear();
		append(RDLRefNode(text->list));
		changes = text->changes;
	}
}

// ---- The chat's functions ---------------------------------------------------

void Chat_SendGroupMessage(int type, CHAT_ID player)
{
	if (g_pChatServer != nullptr)
	{
		GroupMessagePacket message;
		message.type = type;
		message.player = player.id;
		g_pChatServer->SubmitChat(CHAT_ID(clientID), sizeof(message), &message, CHATID_GROUP_CONTROL, -1);
	}
}

RenderDisplayList* Chat_NewLogLine()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<RenderDisplayList> unusedStorage;
	static RenderDisplayList& unused = unusedStorage;
	if (chatLog != nullptr)
		return &chatLog->new_line();
	return &unused;
}

void Chat_RebuildLog()
{
	if (chatLog != nullptr)
		chatLog->rebuild();
}

void Chat_RegisterStyles()
{
	for (const ChatStyle& style : CHAT_STYLES)
		StyleCollection::set_style(style.id, TextRenderAttributes(style.font, style.color));

	// The interface's light blue (and once in yellow).
	TextRenderAttributes attributes(0x00, 0);
	attributes.r = colorLightBlueAlpha.r;
	attributes.g = colorLightBlueAlpha.g;
	attributes.b = colorLightBlueAlpha.b;
	StyleCollection::set_style(RICHTEXT_TEXT_STYLE, attributes);
	StyleCollection::set_style(RICHTEXT_BODY_STYLE, attributes);
	attributes.flags = 0x28;
	StyleCollection::set_style(STYLE_TEXT_LARGE, attributes);
	attributes.flags = 0x01;
	StyleCollection::set_style(RICHTEXT_HEADING_STYLE, attributes);
	attributes.flags = 0x00;
	attributes.r = colorYellow.r;
	attributes.g = colorYellow.g;
	attributes.b = colorYellow.b;
	StyleCollection::set_style(RICHTEXT_HIGHLIGHT_STYLE, attributes);

	RenderDisplayList list;
	list.nodes.push_back(TRANode(TextRenderAttributes(0x08, 0xE0C387), 0xFFFFFFFF, 0));
	list.nodes.push_back(JustifyNode(JUSTIFY_CENTER));
	StyleCollection::set_style(RICHTEXT_CENTERED_HEADING_STYLE, list);
}

void Chat_Startup()
{
	systemNames = new NameCache(SystemName);
	shipNames = new NameCache(ShipName);
	baseNames = new NameCache(BaseName);
	chatLog = new ChatLog(32, 32, 10000);
	ChatTarget() = CHATID_SYSTEM;

	ChatPrefixes& prefixes = Prefixes();
	ReadText(prefixes.newPlayer, RICHTEXT_NOTICE_STYLE, 0x60052, L"DEBUG - New player:");
	ReadText(prefixes.departingPlayer, RICHTEXT_NOTICE_STYLE, 0x60053, L"DEBUG - Departing player:");
	ReadText(prefixes.newAffiliation, RICHTEXT_NOTICE_STYLE, 0x6004F, L"DEBUG - New affiliation:");
	ReadText(prefixes.lostAffiliation, RICHTEXT_NOTICE_STYLE, 0x60050, L"DEBUG - Lost affiliation:");

	groupMembers = new GroupMembers;
	groupMembers->add_name(CHATID_SYSTEM, 0x6003D);
	groupMembers->add_name(CHATID_GROUP, 0x60036);
	groupMembers->add_name(CHATID_CONSOLE, 0x60035);
	groupControl = static_cast<NN_GroupControl*>(Win3D_CreateWindow("NN_GroupControl", "NN_GroupControl", nullptr, 0));
	if (groupControl != nullptr)
	{
		groupControl->move_to(Vector(0.0f, 0.0f, -1.0f));
		groupControl->hide();
	}
}

void Chat_Shutdown()
{
	if (groupControl != nullptr)
	{
		Win3D_Destroy(groupControl);
		groupControl = nullptr;
	}
	if (msgWindow != nullptr)
	{
		Win3D_Destroy(msgWindow);
		msgWindow = nullptr;
	}
	delete groupMembers;
	groupMembers = nullptr;
	delete chatLog;
	chatLog = nullptr;
	delete systemNames;
	systemNames = nullptr;
	delete shipNames;
	shipNames = nullptr;
	delete baseNames;
	baseNames = nullptr;
}

void Chat_Receive(CHAT_ID from, const void* rdl, unsigned long size)
{
	if (from == CHATID_GROUP_CONTROL)
	{
		if (groupControl != nullptr)
			groupControl->receive(rdl, size);
		return;
	}

	RenderDisplayList* line = Chat_NewLogLine();
	BinaryRDLReader reader;
	if (!reader.read_buffer(*line, static_cast<const char*>(rdl), size))
	{
		DropLogLine(line);
		GENERAL_NOTICE("Failed to decode a chat message!\n");
		return;
	}
	if (chatLog != nullptr)
		chatLog->rebuild();
}

bool Chat_IsInputOpen()
{
	return Win3D_Find("CTID") != nullptr;
}

void Chat_ShowMessageWindow(bool show)
{
	msgWindowShown = show;
	if (msgWindow != nullptr)
	{
		if (show)
			msgWindow->show();
		else
			msgWindow->hide();
	}
}

void Chat_AddMember(const unsigned short* name, unsigned int player, bool announce)
{
	if (groupMembers != nullptr)
	{
		RenderDisplayList list;
		list.nodes.push_back(TextNode(name, -1));
		groupMembers->add(CHAT_ID(player), list);
	}
	if (announce)
	{
		RenderDisplayList* line = Chat_NewLogLine();
		line->nodes.push_back(RDLRefNode(Prefixes().newPlayer));
		line->nodes.push_back(TextNode(name, -1));
		if (chatLog != nullptr)
			chatLog->rebuild();
	}
}

void Chat_SetMemberValue(unsigned int client, unsigned int value)
{
	if (groupMembers != nullptr)
	{
		GroupMember* member = groupMembers->find(CHAT_ID(client));
		if (member != nullptr)
		{
			member->value = value;
			groupMembers->changes++;
		}
	}
}

void Chat_SetMemberRank(unsigned int client, unsigned int rank)
{
	if (groupMembers != nullptr)
	{
		GroupMember* member = groupMembers->find(CHAT_ID(client));
		if (member != nullptr)
		{
			member->rank = rank;
			groupMembers->changes++;
		}
	}
}

void Chat_SetMemberSystem(unsigned int client, unsigned int system)
{
	if (groupMembers != nullptr)
	{
		GroupMember* member = groupMembers->find(CHAT_ID(client));
		if (member != nullptr)
		{
			member->system = system;
			groupMembers->changes++;
		}
	}
}

void Chat_RemoveMember(unsigned int player, bool announce)
{
	const CHAT_ID id(player);
	if (groupMembers == nullptr)
		return;
	RenderDisplayList* name = groupMembers->find_name(id);
	if (name == nullptr)
		return;

	if (announce)
	{
		RenderDisplayList* line = Chat_NewLogLine();
		line->nodes.push_back(RDLRefNode(Prefixes().departingPlayer));
		AppendNodes(*line, *name);
		if (chatLog != nullptr)
			chatLog->rebuild();
	}

	groupMembers->remove(id);
}

RenderDisplayList* Chat_GetMotd()
{
	return &Motd();
}

int Chat_GetMotdVersion()
{
	return motdVersion;
}

void Chat_SetMotd(const unsigned short* text)
{
	RenderDisplayList& motd = Motd();
	motd.nodes.clear();
	RichText_ReadText(AsWide(text), wcslen(AsWide(text)), motd, false);
	motdVersion++;
}

void Chat_Reset()
{
	if (SinglePlayer())
		return;
	if (groupControl != nullptr)
		groupControl->reset();
	if (groupMembers != nullptr)
		groupMembers->remove_players();
	msgWindowShown = false;
	if (msgWindow != nullptr)
		msgWindow->hide();
	Chat_OpenInput(false);
	if (chatLog != nullptr)
		chatLog->clear();
	SetChatTarget(CHATID_SYSTEM);
}

RenderDisplayList* Chat_GetMemberName(CHAT_ID client)
{
	return groupMembers != nullptr ? groupMembers->find_name(client) : nullptr;
}

void Chat_SetMessageWindowLayout(int layout)
{
	if (msgWindow == nullptr)
		return;
	switch (layout)
	{
	case 0:
		msgWindow->move_to(MESSAGE_POSITION0);
		msgWindow->set_size(MESSAGE_WIDTH0, MESSAGE_HEIGHT0);
		break;

	case 1:
		msgWindow->move_to(MESSAGE_POSITION1);
		msgWindow->set_size(MESSAGE_WIDTH1, MESSAGE_HEIGHT1);
		break;
	}
}

void Chat_AddTradeRequest(unsigned int ship)
{
	if (groupControl != nullptr)
		groupControl->add_trade_request(ship);
}

void Chat_RemoveTradeRequest(unsigned int ship)
{
	NN_GroupControl* control = groupControl;
	if (control == nullptr)
		return;
	for (auto it = control->requests.begin(); it != control->requests.end(); ++it)
	{
		if (it->from(ship))
		{
			control->requests.erase(it);
			control->show_first_request();
			return;
		}
	}
}

// The message window shows the log's recent lines: shown, without an
// outline, its text at the bottom.
void Chat_CreateMessageWindow()
{
	if (msgWindow != nullptr || chatLog == nullptr)
		return;
	msgWindow = static_cast<MsgWin*>(Win3D_CreateWindow("MsgWin", "MsgWin", nullptr, 0));
	if (msgWindow == nullptr)
		return;
	msgWindow->move_to(MESSAGE_POSITION0);
	msgWindow->set_size(MESSAGE_WIDTH0, MESSAGE_HEIGHT0);
	msgWindow->set_text(&chatLog->recent);
	msgWindow->show();
	msgWindow->set_outline(false);
	msgWindow->set_vertical_align(RICHTEXT_ALIGN_BOTTOM);
	msgWindow->set_auto_scroll_bar(false);
}

void Chat_DestroyMessageWindow()
{
	if (msgWindow != nullptr)
	{
		Win3D_Destroy(msgWindow);
		msgWindow = nullptr;
	}
}

RenderDisplayList& Chat_GetSystemName(unsigned int system)
{
	return systemNames->get(system);
}

RenderDisplayList& Chat_GetShipName(unsigned int ship)
{
	return shipNames->get(ship);
}

RenderDisplayList& Chat_GetBaseName(unsigned int base)
{
	return baseNames->get(base);
}
