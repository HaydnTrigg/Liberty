
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.FLChatServer_cpp;

public partial class IServerImpl
{
    public virtual void SubmitChat(CHAT_ID from, uint size, byte[]? rdl, CHAT_ID to, int system)
    {
        if (to == CHATID_GROUP_CONTROL)
        {
            HandleGroupMessage(from, size, rdl);
            return;
        }

        string text = "";
        new BinaryRDLReader().extract_text_from_buffer(ref text, TEXT_LENGTH, rdl, size);
        if (text.StartsWith('/'))
        {
            ChatMessage message = new ChatMessage { from = from, to = to, rdl = rdl, size = size, changed = false };
            if (RunCommands(message, text.Substring(1)))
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

        uint client = from.id;
        PlayerData? player = null;
        RenderDisplayList list = new RenderDisplayList();
        if (ServerModule.Current.Players.is_valid(client))
        {
            player = ServerModule.Current.Players[client];
            list.nodes.Add(new RDLNodePtr(new StyleNode(STYLE_PLAYER_NAME)));
            list.nodes.Add(new RDLNodePtr(new TextNode(player.has_character() ? player.get_character_name()! : "<unnamed>", -1)));
        }
        else
        {
            list.nodes.Add(new RDLNodePtr(new StyleNode(STYLE_CONSOLE_NAME)));
            list.nodes.Add(new RDLNodePtr(new TextNode("CONSOLE", -1)));
        }
        list.nodes.Add(new RDLNodePtr(new TextNode(": ", -1)));

        byte[] chatBuffer = ServerModule.Current.chatBuffer;
        BinaryRDLWriter writer = new();
        uint total = 0;
        if (!writer.write_buffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
        {
            GameLog.Notice("Server/FLChatServer.cpp(663) : NOTICE:General:Failed to encode chat sender name.\n");
            return;
        }

        if (size > (uint)chatBuffer.Length - total)
        {
            TextRenderAttributes attributes = new TextRenderAttributes();
            attributes.flags = 0x11;
            attributes.color = 0x1D1DBF;
            list.nodes.Add(new RDLNodePtr(new TRANode(attributes, 0xFFFFFFFF, 0)));
            list.nodes.Add(new RDLNodePtr(new TextNode("<message too big>", -1)));
            if (!writer.write_buffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
            {
                GameLog.Notice("Server/FLChatServer.cpp(678) : NOTICE:General:Failed to encode \"too big chat\" error message.\n");
                return;
            }
        }
        else
        {
            new global::System.ReadOnlySpan<byte>(rdl, 0, (int)size).CopyTo(new global::System.Span<byte>(chatBuffer, (int)total, (int)size));
            total += size;
        }

        if (!to.channel)
        {
            ChatToPlayer(from, to, total);
        }
        else if (to == CHATID_UNIVERSE)
        {
            ChatToUniverse(player, to, total);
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
            GameLog.Notice("Server/FLChatServer.cpp(713) : NOTICE:General:Received message to unknown chat list. Ignoring.\n");
        }
    }
}

public static partial class Globals
{
    public static void SendGroupMessage(CHAT_ID to, GroupMessageType type, CHAT_ID who)
    {
        byte[] bytes = new GroupMessage { type = type, client = who.id }.ToBytes();
        ServerModule.Current.pChatClient.DispatchChat(to, CHATID_GROUP_CONTROL, (uint)bytes.Length, bytes);
    }

    public static void SendGroupMessageToAll(GroupMessageType type, CHAT_ID who)
    {
        for (PlayerData? player = ServerModule.Current.Players.traverse_active(null); player != null; player = ServerModule.Current.Players.traverse_active(player))
        {
            SendGroupMessage(player.get_client_id(), type, who);
        }
    }
}

internal static partial class FLChatServer_cpp
{
    internal const ushort STYLE_PLAYER_NAME = 0xD5EC;
    internal const ushort STYLE_CONSOLE_NAME = 0x6C0E;
    internal const ushort STYLE_ECHO = 0x3EA8;
    internal const ushort STYLE_SYSTEM = 0xD801;
    internal const ushort STYLE_LOCAL = 0x1D9D;
    internal const ushort STYLE_GROUP = 0xBA28;

    public partial class ChatMessage
    {
        public CHAT_ID from = new();
        public CHAT_ID to = new();
        public byte[]? rdl;
        public uint size;
        public bool changed;
    }

    internal const uint TEXT_LENGTH = 1024;

    internal static bool EncodeText(ushort style, string? message, ref uint size)
    {
        RenderDisplayList list = new RenderDisplayList();
        list.nodes.Add(new RDLNodePtr(new StyleNode(style)));
        list.nodes.Add(new RDLNodePtr(new TextNode(message!, -1)));
        byte[] commandBuffer = ServerModule.Current.commandBuffer;
        return new BinaryRDLWriter().write_buffer(list, commandBuffer, (uint)commandBuffer.Length, ref size);
    }

    internal static void Invite(uint client, uint target, string? name)
    {
        if (!ServerModule.Current.Players.is_valid(client) || !ServerModule.Current.Players.is_valid(target))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData other = ServerModule.Current.Players[target];
        if (!other.has_character() || (name != null && !global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, other.get_character_name())))
        {
            return;
        }

        CPlayerGroup? group = player.group;
        if (group == null)
        {
            group = new CPlayerGroup();
            group.AddMember(client);
        }

        if (player.client == other.client)
        {
            SendGroupMessage(client, GroupMessageType.INVITE_SELF, player.get_client_id());
        }
        else if (other.missionID != 0)
        {
            SendGroupMessage(player.get_client_id(), GroupMessageType.ON_MISSION, other.get_client_id());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GroupMessageType.INVITE_FULL, player.get_client_id());
        }
        else if (group.IsMember(other.client))
        {
            SendGroupMessage(client, GroupMessageType.INVITE_MEMBER, other.get_client_id());
        }
        else
        {
            group.AddInvite(other.client);
            SendGroupMessage(client, GroupMessageType.INVITE_SENT, other.get_client_id());
            SendGroupMessage(other.get_client_id(), GroupMessageType.INVITED, client);
        }
    }

    internal static void Join(uint client, uint target, string? name)
    {
        if (!ServerModule.Current.Players.is_valid(client) || !ServerModule.Current.Players.is_valid(target))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData other = ServerModule.Current.Players[target];
        if (!other.has_character() || (name != null && !global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, other.get_character_name())))
        {
            return;
        }

        CPlayerGroup? group = other.group;
        if (player.client == other.client)
        {
            SendGroupMessage(client, GroupMessageType.JOIN_SELF, player.get_client_id());
        }
        else if (group == null || !group.IsInvited(player.client))
        {
            SendGroupMessage(client, GroupMessageType.NOT_INVITED, player.get_client_id());
        }
        else if (group.IsMember(player.client))
        {
            SendGroupMessage(client, GroupMessageType.JOIN_MEMBER, other.get_client_id());
        }
        else if (player.missionID != 0)
        {
            SendGroupMessage(player.get_client_id(), GroupMessageType.ON_MISSION, player.get_client_id());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GroupMessageType.JOIN_FULL, other.get_client_id());
        }
        else
        {
            if (player.group != null)
            {
                player.group.DelMember(player.client);
            }
            SendGroupMessage(player.get_client_id(), GroupMessageType.JOINED, other.get_client_id());
            group.AddMember(player.client);
            group.DelInvite(player.client);
        }
    }

    internal static void Leave(uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.group != null)
        {
            player.group.DelMember(player.client);
        }
        else
        {
            SendGroupMessage(player.get_client_id(), GroupMessageType.NOT_IN_GROUP, player.get_client_id());
        }
    }

    internal static void HandleGroupMessage(CHAT_ID from, uint size, byte[]? data)
    {
        if (size != GroupMessage.SIZE)
        {
            return;
        }

        GroupMessage message = GroupMessage.FromBytes(data!);
        switch (message.type)
        {
            case GroupMessageType.INVITE:
                Invite(from.id, message.client, null);
                break;

            case GroupMessageType.LEAVE:
                Leave(from.id);
                break;

            case GroupMessageType.JOIN:
                Join(from.id, message.client, null);
                break;

            default:
                break;
        }
    }

    public delegate void CommandHandler(ChatMessage message, List<string> args);

    internal static uint FindCharacter(ChatMessage message, string name)
    {
        if (message.from.channel)
        {
            return 0;
        }

        for (PlayerData? player = ServerModule.Current.Players.traverse_active(null); player != null; player = ServerModule.Current.Players.traverse_active(player))
        {
            if (player.has_character() && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(name, player.get_character_name()))
            {
                return player.get_client_id();
            }
        }
        return 0;
    }

    internal static void InviteCommand(ChatMessage message, List<string> args)
    {
        if (args.Count >= 3)
        {
            uint target = FindCharacter(message, args[2]);
            if (target != 0)
            {
                Invite(message.from.id, target, args[2]);
            }
        }
    }

    internal static void JoinCommand(ChatMessage message, List<string> args)
    {
        if (args.Count >= 3)
        {
            uint target = FindCharacter(message, args[2]);
            if (target != 0)
            {
                Join(message.from.id, target, args[2]);
            }
        }
    }

    internal static void LeaveCommand(ChatMessage message, List<string> args)
    {
        if (!message.from.channel)
        {
            Leave(message.from.id);
        }
    }

    internal static void EchoCommand(ChatMessage message, List<string> args)
    {
        uint size = 0;
        if (!EncodeText(STYLE_ECHO, args.Count == 2 ? args[1] : "invalid argument count", ref size))
        {
            GameLog.Notice("Server/FLChatServer.cpp(341) : NOTICE:General:Failed to encode echo message.\n");
            return;
        }
        ServerModule.Current.pChatClient.DispatchChat(message.from, message.from, size, ServerModule.Current.commandBuffer);
    }

    internal static void SendToChannel(ChatMessage message, List<string> args, CHAT_ID channel, ushort style)
    {
        if (args.Count != 3)
        {
            return;
        }

        message.to = channel;
        uint size = 0;
        if (!EncodeText(style, args[2], ref size))
        {
            GameLog.Notice("Server/FLChatServer.cpp(360) : NOTICE:General:Failed to re-encode chat message.\n");
            return;
        }
        message.rdl = ServerModule.Current.commandBuffer;
        message.size = size;
        message.changed = true;
    }

    internal static void UniverseCommand(ChatMessage message, List<string> args)
    {
        SendToChannel(message, args, CHATID_UNIVERSE, CHAT_STYLE_UNIVERSE);
    }

    internal static void SystemCommand(ChatMessage message, List<string> args)
    {
        SendToChannel(message, args, CHATID_SYSTEM, STYLE_SYSTEM);
    }

    internal static void LocalCommand(ChatMessage message, List<string> args)
    {
        SendToChannel(message, args, CHATID_LOCAL, STYLE_LOCAL);
    }

    internal static void GroupCommand(ChatMessage message, List<string> args)
    {
        SendToChannel(message, args, CHATID_GROUP, STYLE_GROUP);
    }

    public const string CHAT_SPACE = "[\\s\\u180E-[\\u0085\\u00A0\\uFEFF]]+";
    public const string CHAT_REST = "([^\\n]*)";
    internal static readonly ImmutableArray<(global::System.Text.RegularExpressions.Regex pattern, CommandHandler handler)> COMMANDS =
    [
        (Command("^echo" + CHAT_SPACE + CHAT_REST), EchoCommand),
        (Command("^(invite|i)" + CHAT_SPACE + CHAT_REST), InviteCommand),
        (Command("^(join|j)" + CHAT_SPACE + CHAT_REST), JoinCommand),
        (Command("^(leave|lv)"), LeaveCommand),
        (Command("^(universe|u)" + CHAT_SPACE + CHAT_REST), UniverseCommand),
        (Command("^(system|s)" + CHAT_SPACE + CHAT_REST), SystemCommand),
        (Command("^(local|l)" + CHAT_SPACE + CHAT_REST), LocalCommand),
        (Command("^(group|g)" + CHAT_SPACE + CHAT_REST), GroupCommand),
    ];

    private static global::System.Text.RegularExpressions.Regex Command(string pattern) =>
        new(pattern, global::System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static bool RunCommands(ChatMessage message, string? line)
    {
        for (int index = COMMANDS.Length - 1; index >= 0; index--)
        {
            (global::System.Text.RegularExpressions.Regex pattern, CommandHandler handler) = COMMANDS[index];
            global::System.Text.RegularExpressions.Match match = pattern.Match(line!);
            if (match.Success)
            {
                List<string> args = new();
                for (int group = 0; group < match.Groups.Count; group++)
                {
                    args.Add(match.Groups[group].Value);
                }
                handler(message, args);
                return true;
            }
        }
        return false;
    }

    internal static void ChatToUniverse(PlayerData? player, CHAT_ID to, uint size)
    {
        if (player != null && (player.account == null || !player.account.admin))
        {
            GameLog.Notice("Server/FLChatServer.cpp(470) : NOTICE:General:Universe chat attempted from an account without the proper rights.\n");
            return;
        }

        for (PlayerData? other = ServerModule.Current.Players.traverse_active(null); other != null; other = ServerModule.Current.Players.traverse_active(other))
        {
            ServerModule.Current.pChatClient.DispatchChat(other.get_client_id(), to, size, ServerModule.Current.chatBuffer);
        }
    }

    internal static void ChatToSystem(PlayerData? player, int system, CHAT_ID to, uint size)
    {
        if (player == null && system == -1)
        {
            GameLog.Notice("Server/FLChatServer.cpp(492) : NOTICE:General:System chat attempted without a player or console system.\n");
            return;
        }

        for (PlayerData? other = ServerModule.Current.Players.traverse_active(null); other != null; other = ServerModule.Current.Players.traverse_active(other))
        {
            if ((player != null && other.system == player.system) || other.system == (uint)system)
            {
                ServerModule.Current.pChatClient.DispatchChat(other.get_client_id(), to, size, ServerModule.Current.chatBuffer);
            }
        }
    }

    internal static void ChatToLocal(PlayerData? player, uint client, CHAT_ID from, CHAT_ID to, uint size)
    {
        if (player == null)
        {
            GameLog.Notice("Server/FLChatServer.cpp(516) : NOTICE:General:Local chat attempted from console.\n");
            return;
        }

        if (ServerModule.Current.SysMap.TryGetValue(player.system, out StarSystem? system))
        {
            SortedSet<uint> players = new();
            system.get_known_players(client, players);
            foreach (uint known in players)
            {
                ServerModule.Current.pChatClient.DispatchChat(known, to, size, ServerModule.Current.chatBuffer);
            }
        }

        ServerModule.Current.pChatClient.DispatchChat(from, to, size, ServerModule.Current.chatBuffer);
    }

    internal static void ChatToGroup(PlayerData? player, uint size)
    {
        if (player != null && player.group != null)
        {
            player.group.DeliverChat(size, ServerModule.Current.chatBuffer);
        }
        else
        {
            GameLog.Notice("Server/FLChatServer.cpp(548) : NOTICE:General:Console group chat attempted. Feature is not implemented.\n");
        }
    }

    internal static void ChatToPlayer(CHAT_ID from, CHAT_ID to, uint size)
    {
        if (ServerModule.Current.Players.is_valid(to.id))
        {
            ServerModule.Current.pChatClient.DispatchChat(to, from, size, ServerModule.Current.chatBuffer);
        }
        ServerModule.Current.pChatClient.DispatchChat(from, to, size, ServerModule.Current.chatBuffer);
    }
}

public sealed partial class ServerModule
{
    internal readonly byte[] commandBuffer = new byte[1024];
    internal readonly byte[] chatBuffer = new byte[1024];
}
