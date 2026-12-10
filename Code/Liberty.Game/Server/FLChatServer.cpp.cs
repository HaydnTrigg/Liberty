
namespace Liberty.Game.Server;
using static Liberty.Game.Server.FLChatServer_cpp;

public partial class IServerImpl
{
    public virtual void SubmitChat(CHAT_ID from, uint size, object? rdl, CHAT_ID to, int system)
    {
        if (to == CHATID_GROUP_CONTROL)
        {
            HandleGroupMessage(from, size, rdl);
            return;
        }

        byte[]? rdlBytes = (byte[]?)rdl;

        uint length = 0;
        string hookText = HookText()!;
        reader.extract_text_from_buffer(ref hookText, TEXT_LENGTH, ref length, rdlBytes, size);
        text = hookText;
        if (CRuntime.CharAt(text, 0) == '/')
        {
            ChatMessage message = new ChatMessage { from = from, to = to, rdl = rdlBytes, size = size, changed = false };
            if (RunCommands(message, text.Substring(1)))
            {
                if (!message.changed)
                {
                    return;
                }
                from = message.from;
                to = message.to;
                rdlBytes = message.rdl;
                size = message.size;
            }
        }

        uint client = from.id;
        PlayerData? player = null;
        RenderDisplayList list = new RenderDisplayList();
        if (Players.is_valid(client))
        {
            player = Players[client];
            list.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_PLAYER_NAME)));
            list.nodes.push_back(new RDLNodePtr(new TextNode(player.has_character() ? player.get_character_name()! : "<unnamed>", -1)));
        }
        else
        {
            list.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_CONSOLE_NAME)));
            list.nodes.push_back(new RDLNodePtr(new TextNode("CONSOLE", -1)));
        }
        list.nodes.push_back(new RDLNodePtr(new TextNode(": ", -1)));

        uint total = 0;
        if (!writer.write_buffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 663,
                "Failed to encode chat sender name.\n");
            return;
        }

        if (size > (uint)chatBuffer.Length - total)
        {
            TextRenderAttributes attributes = new TextRenderAttributes();
            attributes.flags = 0x11;
            attributes.color = 0x1D1DBF;
            list.nodes.push_back(new RDLNodePtr(new TRANode(attributes, 0xFFFFFFFF, 0)));
            list.nodes.push_back(new RDLNodePtr(new TextNode("<message too big>", -1)));
            if (!writer.write_buffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 678,
                    "Failed to encode \"too big chat\" error message.\n");
                return;
            }
        }
        else
        {
            new global::System.ReadOnlySpan<byte>(rdlBytes, 0, (int)size).CopyTo(new global::System.Span<byte>(chatBuffer, (int)total, (int)size));
            total += size;
        }

        hookText = HookText()!;
        reader.extract_text_from_buffer(ref hookText, TEXT_LENGTH, ref length, chatBuffer, total);
        text = hookText;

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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 713,
                "Received message to unknown chat list. Ignoring.\n");
        }
    }
}

public static partial class Globals
{
    public static void SendChatText(ushort style, CHAT_ID to, string? format, params object?[] args)
    {
        string message = Text.Fit(CFormat.Swprintf(format!, args), 1023);

        uint size = 0;
        if (EncodeText(style, message, ref size))
        {
            pChatClient.DispatchChat(to, CHATID_CONSOLE, size, commandBuffer);
        }
    }

    public static void SendGroupMessage(CHAT_ID to, BaseGroupMessage.Type type, CHAT_ID who)
    {
        GroupMessage message = new GroupMessage { type = type, client = who.id };
        byte[] bytes = new byte[global::System.Runtime.CompilerServices.Unsafe.SizeOf<GroupMessage>()];
        global::System.Runtime.InteropServices.MemoryMarshal.Write(bytes, in message);
        pChatClient.DispatchChat(to, CHATID_GROUP_CONTROL, (uint)bytes.Length, bytes);
    }

    public static void SendGroupMessageToAll(BaseGroupMessage.Type type, CHAT_ID who)
    {
        for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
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
    internal const BaseGroupMessage.Type GROUP_INVITE = (BaseGroupMessage.Type)0;
    internal const BaseGroupMessage.Type GROUP_LEAVE = (BaseGroupMessage.Type)1;
    internal const BaseGroupMessage.Type GROUP_JOIN = (BaseGroupMessage.Type)2;
    internal const BaseGroupMessage.Type GROUP_INVITE_SENT = (BaseGroupMessage.Type)3;
    internal const BaseGroupMessage.Type GROUP_INVITED = (BaseGroupMessage.Type)4;
    internal const BaseGroupMessage.Type GROUP_JOINED = (BaseGroupMessage.Type)5;
    internal const BaseGroupMessage.Type GROUP_INVITE_SELF = (BaseGroupMessage.Type)9;
    internal const BaseGroupMessage.Type GROUP_INVITE_FULL = (BaseGroupMessage.Type)10;
    internal const BaseGroupMessage.Type GROUP_INVITE_MEMBER = (BaseGroupMessage.Type)11;
    internal const BaseGroupMessage.Type GROUP_JOIN_SELF = (BaseGroupMessage.Type)12;
    internal const BaseGroupMessage.Type GROUP_NOT_INVITED = (BaseGroupMessage.Type)13;
    internal const BaseGroupMessage.Type GROUP_JOIN_MEMBER = (BaseGroupMessage.Type)14;
    internal const BaseGroupMessage.Type GROUP_ON_MISSION = (BaseGroupMessage.Type)15;
    internal const BaseGroupMessage.Type GROUP_JOIN_FULL = (BaseGroupMessage.Type)16;
    internal const BaseGroupMessage.Type GROUP_NOT_IN_GROUP = (BaseGroupMessage.Type)18;

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Explicit, Size = 8)]
    public partial struct GroupMessage
    {
        [global::System.Runtime.InteropServices.FieldOffset(0)] public BaseGroupMessage.Type type;
        [global::System.Runtime.InteropServices.FieldOffset(4)] public uint client;
    }

    public partial class ChatMessage
    {
        public CHAT_ID from = new();
        public CHAT_ID to = new();
        public byte[]? rdl;
        public uint size;
        public bool changed;
    }

    internal static BinaryRDLWriter writer = new();
    internal static BinaryRDLReader reader = new();
    internal static byte[] commandBuffer = new byte[1024];
    internal static byte[] chatBuffer = new byte[1024];
    internal const uint TEXT_LENGTH = 1024;
    internal static string text { get; set => field = Text.Fit(value, 1023); } = "";

    internal static string? HookText()
    {
        return text;
    }

    internal static bool EncodeText(ushort style, string? message, ref uint size)
    {
        RenderDisplayList list = new RenderDisplayList();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(style)));
        list.nodes.push_back(new RDLNodePtr(new TextNode(message!, -1)));
        return writer.write_buffer(list, commandBuffer, (uint)commandBuffer.Length, ref size);
    }

    internal static void Invite(uint client, uint target, string? name)
    {
        if (!Players.is_valid(client) || !Players.is_valid(target))
        {
            return;
        }

        PlayerData player = Players[client];
        PlayerData other = Players[target];
        if (!other.has_character() || (name != null && CRuntime.WcsICmp(name, other.get_character_name()) != 0))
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
            SendGroupMessage(client, GROUP_INVITE_SELF, player.get_client_id());
        }
        else if (other.missionID != 0)
        {
            SendGroupMessage(player.get_client_id(), GROUP_ON_MISSION, other.get_client_id());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GROUP_INVITE_FULL, player.get_client_id());
        }
        else if (group.IsMember(other.client))
        {
            SendGroupMessage(client, GROUP_INVITE_MEMBER, other.get_client_id());
        }
        else
        {
            group.AddInvite(other.client);
            SendGroupMessage(client, GROUP_INVITE_SENT, other.get_client_id());
            SendGroupMessage(other.get_client_id(), GROUP_INVITED, client);
        }
    }

    internal static void Join(uint client, uint target, string? name)
    {
        if (!Players.is_valid(client) || !Players.is_valid(target))
        {
            return;
        }

        PlayerData player = Players[client];
        PlayerData other = Players[target];
        if (!other.has_character() || (name != null && CRuntime.WcsICmp(name, other.get_character_name()) != 0))
        {
            return;
        }

        CPlayerGroup? group = other.group;
        if (player.client == other.client)
        {
            SendGroupMessage(client, GROUP_JOIN_SELF, player.get_client_id());
        }
        else if (group == null || !group.IsInvited(player.client))
        {
            SendGroupMessage(client, GROUP_NOT_INVITED, player.get_client_id());
        }
        else if (group.IsMember(player.client))
        {
            SendGroupMessage(client, GROUP_JOIN_MEMBER, other.get_client_id());
        }
        else if (player.missionID != 0)
        {
            SendGroupMessage(player.get_client_id(), GROUP_ON_MISSION, player.get_client_id());
        }
        else if (group.IsFull())
        {
            SendGroupMessage(client, GROUP_JOIN_FULL, other.get_client_id());
        }
        else
        {
            if (player.group != null)
            {
                player.group.DelMember(player.client);
            }
            SendGroupMessage(player.get_client_id(), GROUP_JOINED, other.get_client_id());
            group.AddMember(player.client);
            group.DelInvite(player.client);
        }
    }

    internal static void Leave(uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        PlayerData player = Players[client];
        if (player.group != null)
        {
            player.group.DelMember(player.client);
        }
        else
        {
            SendGroupMessage(player.get_client_id(), GROUP_NOT_IN_GROUP, player.get_client_id());
        }
    }

    internal static void HandleGroupMessage(CHAT_ID from, uint size, object? data)
    {
        if (size != (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<GroupMessage>())
        {
            return;
        }

        GroupMessage message = global::System.Runtime.InteropServices.MemoryMarshal.Read<GroupMessage>((byte[])data!);
        switch (message.type)
        {
            case GROUP_INVITE:
                Invite(from.id, message.client, null);
                break;

            case GROUP_LEAVE:
                Leave(from.id);
                break;

            case GROUP_JOIN:
                Join(from.id, message.client, null);
                break;

            default:
                break;
        }
    }

    public delegate void CommandHandler(ChatMessage message, StdVector<string> args);

    internal static uint FindCharacter(ChatMessage message, string name)
    {
        if (message.from.channel)
        {
            return 0;
        }

        for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
        {
            if (player.has_character() && CRuntime.WcsICmp(name, player.get_character_name()) == 0)
            {
                return player.get_client_id();
            }
        }
        return 0;
    }

    internal static void InviteCommand(ChatMessage message, StdVector<string> args)
    {
        if (args.size() >= 3)
        {
            uint target = FindCharacter(message, args[2]);
            if (target != 0)
            {
                Invite(message.from.id, target, args[2]);
            }
        }
    }

    internal static void JoinCommand(ChatMessage message, StdVector<string> args)
    {
        if (args.size() >= 3)
        {
            uint target = FindCharacter(message, args[2]);
            if (target != 0)
            {
                Join(message.from.id, target, args[2]);
            }
        }
    }

    internal static void LeaveCommand(ChatMessage message, StdVector<string> arg1)
    {
        if (!message.from.channel)
        {
            Leave(message.from.id);
        }
    }

    internal static void EchoCommand(ChatMessage message, StdVector<string> args)
    {
        uint size = 0;
        if (!EncodeText(STYLE_ECHO, args.size() == 2 ? args[1] : "invalid argument count", ref size))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 341,
                "Failed to encode echo message.\n");
            return;
        }
        pChatClient.DispatchChat(message.from, message.from, size, commandBuffer);
    }

    internal static void SendToChannel(ChatMessage message, StdVector<string> args, CHAT_ID channel, ushort style)
    {
        if (args.size() != 3)
        {
            return;
        }

        message.to = channel;
        uint size = 0;
        if (!EncodeText(style, args[2], ref size))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 360,
                "Failed to re-encode chat message.\n");
            return;
        }
        message.rdl = commandBuffer;
        message.size = size;
        message.changed = true;
    }

    internal static void UniverseCommand(ChatMessage message, StdVector<string> args)
    {
        SendToChannel(message, args, CHATID_UNIVERSE, CHAT_STYLE_UNIVERSE);
    }

    internal static void SystemCommand(ChatMessage message, StdVector<string> args)
    {
        SendToChannel(message, args, CHATID_SYSTEM, STYLE_SYSTEM);
    }

    internal static void LocalCommand(ChatMessage message, StdVector<string> args)
    {
        SendToChannel(message, args, CHATID_LOCAL, STYLE_LOCAL);
    }

    internal static void GroupCommand(ChatMessage message, StdVector<string> args)
    {
        SendToChannel(message, args, CHATID_GROUP, STYLE_GROUP);
    }

    public const string CHAT_SPACE = "[\\s\\u180E-[\\u0085\\u00A0\\uFEFF]]+";
    public const string CHAT_REST = "([^\\n]*)";
    internal static readonly StdPair<string?, CommandHandler?>[] COMMANDS =
    [
        new("^echo" + CHAT_SPACE + CHAT_REST, EchoCommand),
        new("^(invite|i)" + CHAT_SPACE + CHAT_REST, InviteCommand),
        new("^(join|j)" + CHAT_SPACE + CHAT_REST, JoinCommand),
        new("^(leave|lv)", LeaveCommand),
        new("^(universe|u)" + CHAT_SPACE + CHAT_REST, UniverseCommand),
        new("^(system|s)" + CHAT_SPACE + CHAT_REST, SystemCommand),
        new("^(local|l)" + CHAT_SPACE + CHAT_REST, LocalCommand),
        new("^(group|g)" + CHAT_SPACE + CHAT_REST, GroupCommand),
    ];

    public partial class ChatCommand
    {
        public global::System.Text.RegularExpressions.Regex? pattern;
        public CommandHandler? handler;
    }

    internal static StdVector<ChatCommand> RunCommands_commands;
    internal static bool RunCommands_commands_guard;

    internal static bool RunCommands(ChatMessage message, string? line)
    {
        if (!RunCommands_commands_guard)
        {
            StdVector<ChatCommand> compiled = new();
            foreach (StdPair<string?, CommandHandler?> entry in COMMANDS)
            {
                compiled.push_back(new ChatCommand
                {
                    pattern = new global::System.Text.RegularExpressions.Regex(entry.first!, global::System.Text.RegularExpressions.RegexOptions.CultureInvariant),
                    handler = entry.second,
                });
            }
            RunCommands_commands = compiled;
            RunCommands_commands_guard = true;
        }

        for (var it = RunCommands_commands.rbegin(); it != RunCommands_commands.rend(); ++it)
        {
            global::System.Text.RegularExpressions.Match match = it.Value.pattern!.Match(line!);
            if (match.Success)
            {
                StdVector<string> args = new();
                for (int group = 0; group < match.Groups.Count; group++)
                {
                    args.push_back(match.Groups[group].Value);
                }
                it.Value.handler!(message, args);
                return true;
            }
        }
        return false;
    }

    internal static void ChatToUniverse(PlayerData? player, uint client, CHAT_ID to, uint size)
    {
        if (player != null && (player.account == null || !player.account.admin))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 470,
                "Universe chat attempted from an account without the proper rights.\n");
            return;
        }

        if (g_pUniverseChatHook != null)
        {
            g_pUniverseChatHook(HookText(), (int)client);
        }

        for (PlayerData? other = Players.traverse_active(null); other != null; other = Players.traverse_active(other))
        {
            pChatClient.DispatchChat(other.get_client_id(), to, size, chatBuffer);
        }
    }

    internal static void ChatToSystem(PlayerData? player, int system, CHAT_ID to, uint size)
    {
        if (player == null && system == -1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 492,
                "System chat attempted without a player or console system.\n");
            return;
        }

        if (g_pSystemChatHook != null)
        {
            g_pSystemChatHook(HookText(), player != null ? (int)player.system : system);
        }

        for (PlayerData? other = Players.traverse_active(null); other != null; other = Players.traverse_active(other))
        {
            if ((player != null && other.system == player.system) || other.system == (uint)system)
            {
                pChatClient.DispatchChat(other.get_client_id(), to, size, chatBuffer);
            }
        }
    }

    internal static void ChatToLocal(PlayerData? player, uint client, CHAT_ID from, CHAT_ID to, uint size)
    {
        if (player == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 516,
                "Local chat attempted from console.\n");
            return;
        }

        if (g_pSystemChatHook != null)
        {
            g_pSystemChatHook(HookText(), (int)player.system);
        }

        var it = SysDB.SysMap.find(player.system);
        if (it != SysDB.SysMap.end())
        {
            StdSet<uint> players = new StdSet<uint>();
            it.Value.second.get_known_players(client, players);
            foreach (uint known in players)
            {
                pChatClient.DispatchChat(known, to, size, chatBuffer);
            }
        }

        pChatClient.DispatchChat(from, to, size, chatBuffer);
    }

    internal static void ChatToGroup(PlayerData? player, uint size)
    {
        if (player != null && player.group != null)
        {
            player.group.DeliverChat(size, chatBuffer);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Server/FLChatServer.cpp", 548,
                "Console group chat attempted. Feature is not implemented.\n");
        }
    }

    internal static void ChatToPlayer(uint client, CHAT_ID from, CHAT_ID to, uint size)
    {
        if (g_pPrivateChatHook != null)
        {
            if (from == CHATID_CONSOLE)
            {
                g_pPrivateChatHook(HookText(), to.id);
            }
            else if (to == CHATID_CONSOLE)
            {
                g_pPrivateChatHook(HookText(), (int)client);
            }
        }

        if (Players.is_valid(to.id))
        {
            pChatClient.DispatchChat(to, from, size, chatBuffer);
        }
        pChatClient.DispatchChat(from, to, size, chatBuffer);
    }
}
