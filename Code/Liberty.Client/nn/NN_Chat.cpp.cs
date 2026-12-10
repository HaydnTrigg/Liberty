
namespace Liberty.Client;
using static Liberty.Client.NN_Chat_cpp;

public static partial class Globals
{

    public static void Chat_SendGroupMessage(int type, CHAT_ID player)
    {
        if (g_pChatServer != null)
        {
            GroupMessagePacket message = new();
            message.type = type;
            message.player = player.id;
            byte[] bytes = new byte[8];
            global::System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(new global::System.Span<byte>(bytes, 0, 4), message.type);
            global::System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(new global::System.Span<byte>(bytes, 4, 4), message.player);
            g_pChatServer.SubmitChat(new CHAT_ID(clientID), (uint)bytes.Length, bytes, CHATID_GROUP_CONTROL, -1);
        }
    }

    internal static RenderDisplayList? Chat_NewLogLine_unused;

    public static RenderDisplayList? Chat_NewLogLine()
    {
        Chat_NewLogLine_unused ??= new RenderDisplayList();
        if (chatLog != null)
        {
            return chatLog.new_line();
        }
        return Chat_NewLogLine_unused;
    }

    public static void Chat_RebuildLog()
    {
        if (chatLog != null)
        {
            chatLog.rebuild();
        }
    }

    public static void Chat_RegisterStyles()
    {
        foreach (ChatStyle style in CHAT_STYLES)
        {
            StyleCollection.set_style(style.id, new TextRenderAttributes(style.font, style.color));
        }

        TextRenderAttributes attributes = new(0x00, 0);
        attributes.r = colorLightBlueAlpha.r;
        attributes.g = colorLightBlueAlpha.g;
        attributes.b = colorLightBlueAlpha.b;
        StyleCollection.set_style(RICHTEXT_TEXT_STYLE, attributes);
        StyleCollection.set_style(RICHTEXT_BODY_STYLE, attributes);
        attributes.flags = 0x28;
        StyleCollection.set_style(STYLE_TEXT_LARGE, attributes);
        attributes.flags = 0x01;
        StyleCollection.set_style(RICHTEXT_HEADING_STYLE, attributes);
        attributes.flags = 0x00;
        attributes.r = colorYellow.r;
        attributes.g = colorYellow.g;
        attributes.b = colorYellow.b;
        StyleCollection.set_style(RICHTEXT_HIGHLIGHT_STYLE, attributes);

        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new TRANode(new TextRenderAttributes(0x08, 0xE0C387), 0xFFFFFFFF, 0)));
        list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
        StyleCollection.set_style(RICHTEXT_CENTERED_HEADING_STYLE, list);
    }

    public static void Chat_Startup()
    {
        systemNames = new NameCache(SystemName);
        shipNames = new NameCache(ShipName);
        baseNames = new NameCache(BaseName);
        chatLog = new ChatLog(32, 32, 10000);
        ChatTarget() = CHATID_SYSTEM;

        ChatPrefixes prefixes = Prefixes();
        ReadText(prefixes.newPlayer, RICHTEXT_NOTICE_STYLE, 0x60052, "DEBUG - New player:");
        ReadText(prefixes.departingPlayer, RICHTEXT_NOTICE_STYLE, 0x60053, "DEBUG - Departing player:");
        ReadText(prefixes.newAffiliation, RICHTEXT_NOTICE_STYLE, 0x6004F, "DEBUG - New affiliation:");
        ReadText(prefixes.lostAffiliation, RICHTEXT_NOTICE_STYLE, 0x60050, "DEBUG - Lost affiliation:");

        groupMembers = new GroupMembers();
        groupMembers.add_name(CHATID_SYSTEM, 0x6003D);
        groupMembers.add_name(CHATID_GROUP, 0x60036);
        groupMembers.add_name(CHATID_CONSOLE, 0x60035);
        groupControl = (NN_GroupControl?)Win3D_CreateWindow("NN_GroupControl", "NN_GroupControl", null, 0);
        if (groupControl != null)
        {
            groupControl.move_to(new Vector(0.0f, 0.0f, -1.0f));
            groupControl.hide();
        }
    }

    public static void Chat_Shutdown()
    {
        if (groupControl != null)
        {
            Win3D_Destroy(groupControl);
            groupControl = null;
        }
        if (msgWindow != null)
        {
            Win3D_Destroy(msgWindow);
            msgWindow = null;
        }
        groupMembers = null;
        chatLog?.Delete();
        chatLog = null;
        systemNames = null;
        shipNames = null;
        baseNames = null;
    }

    public static void Chat_Send(RenderDisplayList line, CHAT_ID to)
    {
        byte[] buffer = new byte[1024];
        uint written = 0;
        BinaryRDLWriter writer = new();
        if (writer.write_buffer(line, buffer, (uint)buffer.Length, ref written) && g_pChatServer != null)
        {
            g_pChatServer.SubmitChat(new CHAT_ID(clientID), written, buffer, to, -1);
        }
    }

    public static void Chat_SendText(string? text, CHAT_ID to)
    {
        RenderDisplayList line = new();
        line.nodes.push_back(new RDLNodePtr(new TextNode(text!, -1)));
        Chat_Send(line, to);
    }

    public static void Chat_Receive(CHAT_ID from, global::System.ReadOnlySpan<byte> rdl, uint size)
    {
        if (from == CHATID_GROUP_CONTROL)
        {
            if (groupControl != null)
            {
                groupControl.receive(rdl, size);
            }
            return;
        }

        RenderDisplayList? line = Chat_NewLogLine();
        BinaryRDLReader reader = new();
        if (!reader.read_buffer(line!, rdl, size))
        {
            DropLogLine(line);
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/nn/NN_Chat.cpp", 2630,
                "Failed to decode a chat message!\n");
            return;
        }
        if (chatLog != null)
        {
            chatLog.rebuild();
        }
    }

    public static bool Chat_IsInputOpen()
    {
        return Win3D_Find("CTID") != null;
    }

    public static void Chat_ShowMessageWindow(bool show)
    {
        msgWindowShown = show;
        if (msgWindow != null)
        {
            if (show)
            {
                msgWindow.show();
            }
            else
            {
                msgWindow.hide();
            }
        }
    }

    public static void Chat_AddMember(string? name, uint player, bool announce)
    {
        if (groupMembers != null)
        {
            RenderDisplayList list = new();
            list.nodes.push_back(new RDLNodePtr(new TextNode(name!, -1)));
            groupMembers.add(new CHAT_ID(player), list);
        }
        if (announce)
        {
            RenderDisplayList? line = Chat_NewLogLine();
            line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(Prefixes().newPlayer)));
            line.nodes.push_back(new RDLNodePtr(new TextNode(name!, -1)));
            if (chatLog != null)
            {
                chatLog.rebuild();
            }
        }
    }

    public static void Chat_SetMemberValue(uint client, uint value)
    {
        if (groupMembers != null)
        {
            GroupMember? member = groupMembers.find(new CHAT_ID(client));
            if (member != null)
            {
                member.value = (int)value;
                groupMembers.changes++;
            }
        }
    }

    public static void Chat_SetMemberRank(uint client, uint rank)
    {
        if (groupMembers != null)
        {
            GroupMember? member = groupMembers.find(new CHAT_ID(client));
            if (member != null)
            {
                member.rank = (int)rank;
                groupMembers.changes++;
            }
        }
    }

    public static void Chat_SetMemberSystem(uint client, uint system)
    {
        if (groupMembers != null)
        {
            GroupMember? member = groupMembers.find(new CHAT_ID(client));
            if (member != null)
            {
                member.system = system;
                groupMembers.changes++;
            }
        }
    }

    public static void Chat_RemoveMember(uint player, bool announce)
    {
        CHAT_ID id = new(player);
        if (groupMembers == null)
        {
            return;
        }
        RenderDisplayList? name = groupMembers.find_name(id);
        if (name == null)
        {
            return;
        }

        if (announce)
        {
            RenderDisplayList? line = Chat_NewLogLine();
            line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(Prefixes().departingPlayer)));
            AppendNodes(line, name);
            if (chatLog != null)
            {
                chatLog.rebuild();
            }
        }

        groupMembers.remove(id);
    }

    public static RenderDisplayList? Chat_GetMotd()
    {
        return Motd();
    }

    public static int Chat_GetMotdVersion()
    {
        return motdVersion;
    }

    public static void Chat_SetMotd(string? text)
    {
        RenderDisplayList motd = Motd();
        motd.nodes.clear();
        RichText_ReadText(text, (uint)text!.Length, motd, false);
        motdVersion++;
    }

    public static void Chat_Reset()
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            return;
        }
        if (groupControl != null)
        {
            groupControl.reset();
        }
        if (groupMembers != null)
        {
            groupMembers.remove_players();
        }
        msgWindowShown = false;
        if (msgWindow != null)
        {
            msgWindow.hide();
        }
        Chat_OpenInput(false);
        if (chatLog != null)
        {
            chatLog.clear();
        }
        SetChatTarget(CHATID_SYSTEM);
    }

    public static RenderDisplayList? Chat_GetMemberName(CHAT_ID client)
    {
        return groupMembers != null ? groupMembers.find_name(client) : null;
    }

    public static void Chat_SetMessageWindowLayout(int layout)
    {
        if (msgWindow == null)
        {
            return;
        }
        switch (layout)
        {
            case 0:
                msgWindow.move_to(MESSAGE_POSITION0);
                msgWindow.set_size(MESSAGE_WIDTH0, MESSAGE_HEIGHT0);
                break;

            case 1:
                msgWindow.move_to(MESSAGE_POSITION1);
                msgWindow.set_size(MESSAGE_WIDTH1, MESSAGE_HEIGHT1);
                break;
        }
    }

    public static void Chat_AddTradeRequest(uint ship)
    {
        if (groupControl != null)
        {
            groupControl.add_trade_request(ship);
        }
    }

    public static void Chat_RemoveTradeRequest(uint ship)
    {
        NN_GroupControl? control = groupControl;
        if (control == null)
        {
            return;
        }
        for (var it = control.requests.begin(); it != control.requests.end(); ++it)
        {
            if (it.Value.from(ship))
            {
                control.requests.erase(it);
                control.show_first_request();
                return;
            }
        }
    }

    public static void Chat_CreateMessageWindow()
    {
        if (msgWindow != null || chatLog == null)
        {
            return;
        }
        msgWindow = (MsgWin?)Win3D_CreateWindow("MsgWin", "MsgWin", null, 0);
        if (msgWindow == null)
        {
            return;
        }
        msgWindow.move_to(MESSAGE_POSITION0);
        msgWindow.set_size(MESSAGE_WIDTH0, MESSAGE_HEIGHT0);
        msgWindow.set_text(chatLog.recent);
        msgWindow.show();
        msgWindow.set_outline(false);
        msgWindow.set_vertical_align(RICHTEXT_ALIGN_BOTTOM);
        msgWindow.set_auto_scroll_bar(false);
    }

    public static void Chat_DestroyMessageWindow()
    {
        if (msgWindow != null)
        {
            Win3D_Destroy(msgWindow);
            msgWindow = null;
        }
    }

    public static RenderDisplayList Chat_GetSystemName(uint system)
    {
        return systemNames!.get(system);
    }

    public static RenderDisplayList Chat_GetShipName(uint ship)
    {
        return shipNames!.get(ship);
    }

    public static RenderDisplayList Chat_GetBaseName(uint @base)
    {
        return baseNames!.get(@base);
    }
}

internal static partial class NN_Chat_cpp
{

    internal const ushort STYLE_NAME = 0xD5EC;
    internal const ushort STYLE_CONSOLE = 0x73F7;
    internal const ushort STYLE_UNIVERSE = 0xD681;
    internal const ushort STYLE_LOCAL = 0x1D9D;
    internal const ushort STYLE_PLAYER = 0x8283;
    internal const ushort STYLE_GROUP = 0xBA28;
    internal const ushort STYLE_LIST_VALUE = 0x5203;
    internal const ushort STYLE_SELECTED_VALUE = 0x3DBC;
    internal const ushort STYLE_COLUMN = 0x3DF7;
    internal const ushort STYLE_COLUMN_SORTED = 0xDA80;
    internal const ushort STYLE_WINDOW_TITLE = 0xFAA9;

    public partial class ChatStyle
    {
        public ushort id;
        public byte font;
        public uint color;
    }

    internal static ChatStyle[] CHAT_STYLES = new ChatStyle[]
    {
        new() { id = STYLE_NAME, font = 0x10, color = 0xFFFFFF },
        new() { id = STYLE_CONSOLE, font = 0x16, color = 0x1DBF3B },
        new() { id = STYLE_UNIVERSE, font = 0x00, color = 0xFFFFFF },
        new() { id = RICHTEXT_SYSTEM_STYLE, font = 0x00, color = 0xE0C387 },
        new() { id = STYLE_LOCAL, font = 0x00, color = 0x1DBF3B },
        new() { id = STYLE_PLAYER, font = 0x02, color = 0x1DBF3B },
        new() { id = 0xE784, font = 0x01, color = 0xFFFFFF },
        new() { id = RICHTEXT_NOTICE_STYLE, font = 0x01, color = 0x1D1DBF },
        new() { id = STYLE_GROUP, font = 0x00, color = 0xFD7EFF },
        new() { id = 0x66B7, font = 0x01, color = 0x52EAF5 },
        new() { id = 0x2B34, font = 0x06, color = 0x52EAF5 },
        new() { id = 0x66AC, font = 0x00, color = 0xFFFFFF },
        new() { id = RICHTEXT_BUTTON_STYLE, font = 0x08, color = 0xE0C387 },
        new() { id = RICHTEXT_TITLE_STYLE, font = 0x18, color = 0xE0C387 },
        new() { id = RICHTEXT_SUBTITLE_STYLE, font = 0x18, color = 0xE0C387 },
        new() { id = RICHTEXT_COLUMN_STYLE, font = 0x08, color = 0xE0C387 },
        new() { id = RICHTEXT_COLUMN_SORTED_STYLE, font = 0x08, color = 0x52EAF5 },
        new() { id = RICHTEXT_ROW_STYLE, font = 0x00, color = 0xE0C387 },
        new() { id = RICHTEXT_ROW_SELECTED_STYLE, font = 0x00, color = 0x52EAF5 },
        new() { id = RICHTEXT_ROW_INACTIVE_STYLE, font = 0x00, color = 0xB6B6B6 },
        new() { id = STYLE_LIST_VALUE, font = 0x08, color = 0xE0C387 },
        new() { id = STYLE_SELECTED_VALUE, font = 0x08, color = 0x52EAF5 },
        new() { id = 0x867F, font = 0x08, color = 0xB6B6B6 }
    };

    internal const ushort STYLE_TEXT_LARGE = 0x686C;
    internal const uint IDS_TIP_SYSTEM = 0x1B76;
    internal const uint IDS_TIP_LOCAL = 0x1B77;
    internal const uint IDS_TIP_GROUP = 0x1B78;
    internal const uint IDS_TIP_CONSOLE = 0x1B8C;
    internal const uint IDS_TIP_PRIVATE_LIST = 0x1B74;
    internal const uint IDS_TIP_HISTORY = 0x1B7C;
    internal const uint IDS_TIP_ACCEPT = 0x1B80;
    internal const uint IDS_TIP_DECLINE = 0x1B81;
    internal const uint IDS_TIP_LEAVE = 0x1B82;
    internal const uint IDS_TIP_REQUEST = 0x1B83;
    internal static readonly uint[] COLUMN_TITLES = new uint[] { 0x6002E, 0x6002D, 0x6002F, 0x60030 };
    internal static readonly float[] COLUMN_POSITIONS = new float[] { 0.0f, 0.086143f, 0.163329f, 0.234f };
    internal const int COLUMN_COUNT = 4;

    internal static readonly Vector MESSAGE_POSITION0 = new(-0.51f, 0.25f, -1.0f);
    internal const float MESSAGE_WIDTH0 = 1.0f;
    internal const float MESSAGE_HEIGHT0 = 0.39f;
    internal static readonly Vector MESSAGE_POSITION1 = new(-0.275f, 0.045f, -1.0f);
    internal const float MESSAGE_WIDTH1 = 0.56f;
    internal const float MESSAGE_HEIGHT1 = 0.39f;
    internal const float INPUT_WIDTH = 0.46f;
    internal const float INPUT_HEIGHT = 0.065f;
    internal const float INPUT_X = -0.23000000417232513f;
    internal const float INPUT_Y = -0.265f;
    internal const float HISTORY_X = -0.05f;
    internal const float HISTORY_Y = 0.215f;
    internal const float HISTORY_WIDTH = 0.46f;
    internal const float HISTORY_HEIGHT = 0.335f;
    internal const float TITLE_HEIGHT = 0.03f;
    internal const float LIST_X = -0.45f;
    internal const float LIST_WIDTH = 0.35f;
    internal const float BROADCAST_Y = 0.215f;
    internal const float BROADCAST_HEIGHT = 0.05f;
    internal const float PRIVATE_Y = 0.11000000685453415f;
    internal const float PRIVATE_HEIGHT = 0.235f;
    internal const int BROADCAST_ROWS = 2;
    internal const int PRIVATE_ROWS = 11;
    internal const float REQUEST_X = -0.23f;
    internal const float REQUEST_Y = 0.2f;
    internal const float REQUEST_WIDTH = 0.46f;
    internal const float REQUEST_HEIGHT = 0.15f;
    internal const float ATTENTION_TITLE_HEIGHT = 0.035f;
    internal static readonly Vector GROUP_BUTTON_SIZE = new(0.089f, 0.021f, 0.0f);
    internal static readonly Vector ACCEPT_POSITION = new(-0.11f, -0.03f, 0.0f);
    internal static readonly Vector DECLINE_POSITION = new(0.12f, -0.03f, 0.0f);
    internal static readonly Vector LEAVE_POSITION = new(0.0f, -0.1f, 0.0f);
    internal static readonly RGBA COLOR_UNIVERSE = new(255, 255, 255, 255);
    internal static readonly RGBA COLOR_GROUP = new(255, 126, 253, 255);
    internal static readonly RGBA COLOR_INPUT_BACKGROUND = new(0, 0, 128, 176);
    internal static readonly string? CHAT_TEXTURE_DIRECTORY = "Interface\\NeuroNet\\Chat\\";
    internal const uint REQUEST_TIMEOUT = 20000;

    internal static uint ChatTime()
    {
        return (uint)CRuntime.clock() / 1000 * 1000;
    }

    internal static void AppendNodes(RenderDisplayList list, RenderDisplayList other)
    {
        foreach (RDLNodePtr node in other.nodes)
        {
            list.nodes.push_back(node.Clone());
        }
    }

    internal static void ReadText(RenderDisplayList list, ushort style, uint ids, string? fallback)
    {
        if (style != 0)
        {
            list.nodes.push_back(new RDLNodePtr(new StyleNode(style)));
        }
        if (RichText_ReadInfocard(ids, list))
        {
            RichText_RemoveLastParagraph(list);
        }
        else
        {
            list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
            list.nodes.push_back(new RDLNodePtr(new TextNode(fallback!, -1)));
        }
    }

    public partial class ChatLine : IClone<ChatLine>
    {
        public void reset()
        {
            text.nodes.clear();
            time = 0;
        }

        public RenderDisplayList text = new();
        public uint time = 0;

        protected virtual void Destruct()
        {
            text.Delete();
        }

        public void Delete() => Destruct();

        public ChatLine Clone()
        {
            ChatLine copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(ChatLine other)
        {
            text.CopyFrom(other.text);
            time = other.time;
        }
    }

    public partial class ChatText
    {
        public int changes = 0;
        public RenderDisplayList list = new();

        protected virtual void Destruct()
        {
            list.Delete();
        }

        public void Delete() => Destruct();
    }

    public partial class ChatLog
    {
        public ChatLog(int count, int maxLines, uint maxAge)
        {
            this.maxAge = maxAge;
            this.maxLines = maxLines;
            spare.resize(count);
        }

        public RenderDisplayList new_line()
        {
            if (spare.empty())
            {
                drop_oldest();
            }
            ChatLine line = spare.front();
            line.reset();
            line.time = ChatTime();
            lines.splice(lines.end(), spare, spare.begin());
            return line.text;
        }

        public void remove(RenderDisplayList? text)
        {
            for (var it = lines.begin(); it != lines.end(); ++it)
            {
                if (it.Value.text == text)
                {
                    it.Value.reset();
                    spare.splice(spare.end(), lines, it);
                    break;
                }
            }
        }

        public void rebuild()
        {
            rebuild_log();
            rebuild_recent();
        }

        public void rebuild_log()
        {
            log.list.nodes.clear();
            foreach (ChatLine line in lines)
            {
                log.list.nodes.push_back(new RDLNodePtr(new RDLRefNode(line.text)));
                log.list.nodes.push_back(new RDLNodePtr(new ParagraphNode()));
            }
            log.changes++;
        }

        public void rebuild_recent()
        {
            uint now = ChatTime();
            time = now;
            int count = 0;
            var it = lines.rbegin();
            for (; it != lines.rend(); ++it)
            {
                if (now - it.Value.time > maxAge || count > maxLines)
                {
                    break;
                }
                time = it.Value.time;
                count++;
            }

            if (count > 0 || !recent.list.nodes.empty())
            {
                recent.list.nodes.clear();
                recent.changes++;
            }

            for (var line = it.@base(); line != lines.end(); ++line)
            {
                recent.list.nodes.push_back(new RDLNodePtr(new RDLRefNode(line.Value.text)));
                recent.list.nodes.push_back(new RDLNodePtr(new ParagraphNode()));
            }
        }

        public void clear()
        {
            foreach (ChatLine line in lines)
            {
                line.reset();
            }
            spare.splice(spare.end(), lines);
            rebuild();
        }

        internal ChatText log = new();
        internal ChatText recent = new();
        public uint time = 0;
        public uint maxAge;
        public int maxLines;

        private void drop_oldest()
        {
            if (!lines.empty())
            {
                lines.front().reset();
                spare.splice(spare.end(), lines, lines.begin());
                rebuild();
            }
        }

        private StdList<ChatLine> lines = new(() => new ChatLine());
        private StdList<ChatLine> spare = new(() => new ChatLine());

        protected virtual void Destruct()
        {
            foreach (ChatLine line in spare)
            {
                line.Delete();
            }
            foreach (ChatLine line in lines)
            {
                line.Delete();
            }
            recent.Delete();
            log.Delete();
        }

        public void Delete() => Destruct();
    }

    public partial class ChatIdGreater
    {
        public bool Invoke(in CHAT_ID a, in CHAT_ID b)
        {
            return a.value() > b.value();
        }

        private static readonly ChatIdGreater instance = new();
        internal static readonly global::System.Collections.Generic.IComparer<CHAT_ID> Order =
            global::System.Collections.Generic.Comparer<CHAT_ID>.Create((a, b) => instance.Invoke(a, b) ? -1 : instance.Invoke(b, a) ? 1 : 0);
    }

    public partial class ChatIdLess
    {
        public bool Invoke(in CHAT_ID a, in CHAT_ID b)
        {
            return a.value() < b.value();
        }

        private static readonly ChatIdLess instance = new();
        internal static readonly global::System.Collections.Generic.IComparer<CHAT_ID> Order =
            global::System.Collections.Generic.Comparer<CHAT_ID>.Create((a, b) => instance.Invoke(a, b) ? -1 : instance.Invoke(b, a) ? 1 : 0);
    }

    public partial class GroupMember : IClone<GroupMember>
    {
        public RenderDisplayList name = new();
        public int value = 0;
        public int rank = 0;
        public uint system = 0;

        protected virtual void Destruct()
        {
            name.Delete();
        }

        public void Delete() => Destruct();

        public GroupMember Clone()
        {
            GroupMember copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(GroupMember other)
        {
            name.CopyFrom(other.name);
            value = other.value;
            rank = other.rank;
            system = other.system;
        }
    }

    public partial class GroupMembers
    {
        public void add(in CHAT_ID id, RenderDisplayList name)
        {
            var it = members.find(id);
            if (it == members.end())
            {
                GroupMember member = members[id];
                member.name.CopyFrom(name);
                changes++;
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/nn/NN_Chat.cpp", 445,
                    "Channel add successful.\n");
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/nn/NN_Chat.cpp", 449,
                    "Channel add attempted on existing channel. Modifying instead.\n");
                GroupMember member = it.Value.second;
                member.name.CopyFrom(name);
                member.value = 0;
                member.rank = 0;
                member.system = 0;
                changes++;
            }
        }

        public void add_name(in CHAT_ID id, uint ids)
        {
            RenderDisplayList name = new();
            if (RichText_ReadInfocard(ids, name))
            {
                add(id, name);
            }
        }

        public void remove(in CHAT_ID id)
        {
            var it = members.find(id);
            if (it != members.end())
            {
                members.erase(it);
                changes++;
            }
        }

        public void remove_players()
        {
            for (var it = members.begin(); it != members.end();)
            {
                if (!it.Value.first.channel && it.Value.first != CHATID_CONSOLE)
                {
                    it = members.erase(it);
                }
                else
                {
                    ++it;
                }
            }
            changes++;
        }

        public bool has(in CHAT_ID id)
        {
            return members.find(id) != members.end();
        }

        public RenderDisplayList? find_name(in CHAT_ID id)
        {
            var it = members.find(id);
            return it != members.end() ? it.Value.second.name : null;
        }

        internal GroupMember? find(in CHAT_ID id)
        {
            var it = members.find(id);
            return it != members.end() ? it.Value.second : null;
        }

        internal StdMap<CHAT_ID, GroupMember> members = new(ChatIdGreater.Order, () => new GroupMember());
        public int changes = 0;
    }

    public partial class GroupRow
    {
        public CHAT_ID id = new();
        internal GroupMember? member;
    }

    public partial class NameCache
    {
        public delegate bool Lookup(uint id, ref uint ids);

        internal NameCache(NameCache.Lookup? lookup)
        {
            this.lookup = lookup;
        }

        public RenderDisplayList get(uint id)
        {
            ref RenderDisplayList entry = ref names[id];
            if (entry == null)
            {
                entry = new RenderDisplayList();
                uint ids = 0;
                if (!lookup!(id, ref ids) || !RichText_ReadInfocard(ids, entry))
                {
                    entry.nodes.clear();
                    entry.nodes.push_back(new RDLNodePtr(new TextPtrNode("????", -1)));
                }
            }
            return entry;
        }

        private NameCache.Lookup? lookup;
        private StdMap<uint, RenderDisplayList> names = new();
    }

    internal static bool SystemName(uint id, ref uint ids)
    {
        Universe.ISystem? system = Universe.get_system(id);
        if (system == null)
        {
            return false;
        }
        ids = system.get_name();
        return true;
    }

    internal static bool ShipName(uint id, ref uint ids)
    {
        Archetype.Ship? ship = Archetype.GetShip(id);
        if (ship == null)
        {
            return false;
        }
        ids = ship.idsName;
        return true;
    }

    internal static bool BaseName(uint id, ref uint ids)
    {
        Universe.IBase? @base = Universe.get_base(id);
        if (@base == null)
        {
            return false;
        }
        ids = @base.get_name();
        return true;
    }

    public partial class TradeRequest : IClone<TradeRequest>
    {
        public uint time = 0;
        public CHAT_ID client = new();
        public uint ship = 0;

        public bool from(uint id)
        {
            return ship != 0 && ship == id;
        }

        public TradeRequest Clone()
        {
            TradeRequest copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(TradeRequest other)
        {
            time = other.time;
            client = other.client;
            ship = other.ship;
        }
    }

    public partial class GroupMessagePacket
    {
        public int type;
        public uint player;
    }

    public partial class NN_GroupControl : WinControl
    {
        internal GroupMembers? members;
        public int membersChanges;
        public CHAT_ID requestClient = new();
        public uint requestShip;
        public StdSet<CHAT_ID> groupPlayers = new(ChatIdLess.Order);
        internal StdList<TradeRequest> requests = new(() => new TradeRequest());
        public RenderDisplayList leaveText = new();
        public RenderDisplayList invitedText = new();
        public RenderDisplayList tradeRequestText = new();
        public RenderDisplayList acceptText = new();
        public RenderDisplayList declineText = new();
        public RenderDisplayList acceptTradeText = new();
        public RenderDisplayList declineTradeText = new();
        public RenderDisplayList noRequestText = new();
        public RenderDisplayList inviteSentText = new();
        public RenderDisplayList joinedText = new();
        public RenderDisplayList newMemberText = new();
        public RenderDisplayList leftText = new();
        public RenderDisplayList memberLeftText = new();
        public RenderDisplayList ownMissionText = new();
        public RenderDisplayList onMissionText = new();
        public RenderDisplayList inviteSelfText = new();
        public RenderDisplayList inviteFullText = new();
        public RenderDisplayList inviteMemberText = new();
        public RenderDisplayList joinSelfText = new();
        public RenderDisplayList notInvitedText = new();
        public RenderDisplayList joinMemberText = new();
        public RenderDisplayList joinFullText = new();
        public RenderDisplayList notInGroupText = new();
        public RenderDisplayList memberDiedText = new();
        public RenderDisplayList titleText = new();
        public ButtonControl? closeButton;
        public RichTextWireButtonControl? leaveButton;
        public RichTextWireButtonControl? acceptButton;
        public RichTextWireButtonControl? declineButton;
        public RichTextWin? requestDisplay;
        public RichTextWin? attentionTitle;
    }

    public partial class MsgWin : RichTextWin
    {
        public override bool hit_test(in Vector mouse)
        {
            return false;
        }

        internal void set_text(ChatText? value)
        {
            changes = 0;
            text = value;
        }

        internal ChatText? text;
        public int changes = 0;
    }

    public partial class ChatControl : WinControl
    {
        public partial class RowData : UIFastTable.RefCounter
        {
            public RowData(in CHAT_ID id)
            {
                this.id = id;
            }

            internal static ChatControl.RowData? get(UIFastTable.Row? row)
            {
                return (ChatControl.RowData?)row!.data.ptr;
            }

            public CHAT_ID id = new();
        }

        public int membersChanges;
        public RenderDisplayList historyTitleText = new();
        public RenderDisplayList broadcastTitleText = new();
        public RenderDisplayList privateTitleText = new();
        public RenderDisplayList noneText = new();
        public RenderDisplayList[] columnTitles = Arrays.New<RenderDisplayList>(4);
        public TextRenderContext.Image? groupIcon;
        public TextRenderContext.Image? systemIcon;
        public TextRenderContext.Image? inactiveIcon;
        public TextRenderContext.Image? upPip;
        public TextRenderContext.Image? downPip;
        public uint sortColumn;
        public bool[] ascending = new bool[4];
        internal GroupMembers? members;
        internal MsgWin? history;
        public RichTextWin? historyTitle;
        public RichTextWin? broadcastTitle;
        public RichTextWin? privateTitle;
        public UIScrollTable? broadcastList;
        public UIScrollTable? privateList;
        public ButtonControl? closeButton;
    }

    public partial class ChatImage
    {
        protected virtual void Destruct()
        {
            if (loaded)
            {
                ClientDALib.TextureLib!.ReleaseTexture(texture);
            }
            if (library != -1)
            {
                ReleaseTextureLibrary(library);
            }
        }

        public void Delete() => Destruct();

        public void load()
        {
            if (library == -1)
            {
                string path = CHAT_TEXTURE_DIRECTORY + "chat.txm";
                library = LoadTextureLibrary(path);
            }
            uint crcname = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(name));
            if (ClientDALib.TextureLib!.GetTextureIdByCrc(crcname, true, out uint found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                texture = found;
                loaded = true;
            }
        }

        public string? name;
        public bool loaded = false;
        public int library = -1;
        public uint texture = 0;
        public float width = 0.0f;
        public float height = 0.0f;
    }

    public partial class ChatTextInputDisplay : RichTextEditWin
    {
        public override void on_focus()
        {
            ((Event.Handler)this).add(USER_PAUSE);
        }

        public override void on_unfocus()
        {
            ((Event.Handler)this).remove(USER_PAUSE);
        }

        internal GroupMembers? members;
        public int changes = 0;
        public bool showBackground = false;
        public bool closeAfterSend = false;
        internal ChatImage background = new();
        public CHAT_ID to = new();
        public RenderDisplayList systemName = new();
        public RenderDisplayList localName = new();
        public RenderDisplayList groupName = new();
        public RenderDisplayList consoleName = new();
        public RenderDisplayList universeName = new();

        protected override void Destruct()
        {
            universeName.Delete();
            consoleName.Delete();
            groupName.Delete();
            localName.Delete();
            systemName.Delete();
            background.Delete();
            base.Destruct();
        }
    }

    internal static ChatLog? chatLog;
    internal static NameCache? systemNames;
    internal static NameCache? shipNames;
    internal static NameCache? baseNames;
    internal static GroupMembers? groupMembers;
    internal static MsgWin? msgWindow;
    internal static NN_GroupControl? groupControl;
    internal static bool msgWindowShown = false;
    internal static int motdVersion = 0;

    internal static CHAT_ID ChatTarget_target;

    internal static ref CHAT_ID ChatTarget()
    {
        return ref ChatTarget_target;
    }

    internal static RenderDisplayList? Motd_motd;

    internal static RenderDisplayList Motd()
    {
        Motd_motd ??= new RenderDisplayList();
        return Motd_motd;
    }

    public partial class ChatPrefixes
    {
        public RenderDisplayList newPlayer = new();
        public RenderDisplayList departingPlayer = new();
        public RenderDisplayList newAffiliation = new();
        public RenderDisplayList lostAffiliation = new();

        protected virtual void Destruct()
        {
            lostAffiliation.Delete();
            newAffiliation.Delete();
            departingPlayer.Delete();
            newPlayer.Delete();
        }

        public void Delete() => Destruct();
    }

    internal static ChatPrefixes? Prefixes_prefixes;

    internal static ChatPrefixes Prefixes()
    {
        Prefixes_prefixes ??= new ChatPrefixes();
        return Prefixes_prefixes;
    }

    internal static bool GroupListed()
    {
        return groupControl != null && !groupControl.groupPlayers.empty();
    }

    internal static void DropLogLine(RenderDisplayList? line)
    {
        if (chatLog != null)
        {
            chatLog.remove(line);
        }
    }

    internal static void Chat_OpenInput(bool open)
    {
        ChatTextInputDisplay? input = (ChatTextInputDisplay?)Win3D_Find("CTID");
        if (open)
        {
            if (input == null)
            {
                input = (ChatTextInputDisplay?)Win3D_CreateWindow("CTID", "ChatTextInputDisplay", null, 0);
                if (input == null)
                {
                    return;
                }
                input.move_to(new Vector(INPUT_X, INPUT_Y, -1.0f));
            }
            input.closeAfterSend = true;
            input.set_target(ChatTarget());
            input.focus();
            input.set_max_length(80);
            input.set_wrap(true);
            input.set_follow_end(true);
        }
        else if (input != null)
        {
            input.clear_text();
            input.unfocus(true);
        }
    }

    internal static void SetChatTarget(in CHAT_ID id)
    {
        ChatTarget() = id;
        ChatTextInputDisplay? input = (ChatTextInputDisplay?)Win3D_Find("CTID");
        if (input != null)
        {
            input.set_target(id);
            input.rebuild();
        }
    }

    internal static void AddLogLine(RenderDisplayList prefix, string? text)
    {
        RenderDisplayList? line = Chat_NewLogLine();
        line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(prefix)));
        line.nodes.push_back(new RDLNodePtr(new TextNode(text!, -1)));
        if (chatLog != null)
        {
            chatLog.rebuild();
        }
    }

    public partial class ChatHandler : Event.Handler
    {
        public ChatHandler()
        {
            ((Event.Handler)this).add(USER_CHAT);
        }

        public virtual bool handle(int @event)
        {
            if (@event == USER_CHAT && !global::Liberty.Game.Common.Globals.SinglePlayer() && msgWindowShown)
            {
                Chat_OpenInput(true);
                return true;
            }
            return false;
        }
    }

    internal static ChatHandler chatHandler;
    internal static WINFACTORY<ChatTextInputDisplay> textInputFactory;
    internal static WINFACTORY<NN_GroupControl> groupControlFactory;
    internal static WINFACTORY<MsgWin> msgWinFactory;
    internal static WINFACTORY<ChatControl> chatControlFactory;

    internal static int CompareName(object? a, object? b)
    {
        return lex_compare(((GroupRow)a!).member!.name,
            ((GroupRow)b!).member!.name, false);
    }

    internal static int CompareValue(object? a, object? b)
    {
        return ((GroupRow)a!).member!.value - ((GroupRow)b!).member!.value;
    }

    internal static int CompareRank(object? a, object? b)
    {
        return ((GroupRow)a!).member!.rank - ((GroupRow)b!).member!.rank;
    }

    internal static int CompareSystem(object? a, object? b)
    {
        return lex_compare(systemNames!.get(((GroupRow)a!).member!.system),
            systemNames.get(((GroupRow)b!).member!.system), false);
    }

    internal static int CompareNameDescending(object? a, object? b)
    {
        return -CompareName(a, b);
    }

    internal static int CompareValueDescending(object? a, object? b)
    {
        return CompareValue(b, a);
    }

    internal static int CompareRankDescending(object? a, object? b)
    {
        return CompareRank(b, a);
    }

    internal static int CompareSystemDescending(object? a, object? b)
    {
        return -CompareSystem(a, b);
    }

    public delegate int Comparer(object? arg0, object? arg1);

    internal static Comparer?[] ASCENDING_COMPARERS = new Comparer?[] { CompareName, CompareValue, CompareRank, CompareSystem };
    internal static Comparer?[] DESCENDING_COMPARERS = new Comparer?[] { CompareNameDescending, CompareValueDescending,
        CompareRankDescending, CompareSystemDescending };

    internal static void BroadcastScrolled(object? data, int pos, int count)
    {
        if (data != null)
        {
            ((ChatControl)data).fill_broadcast(pos, count);
        }
    }

    internal static void PrivateScrolled(object? data, int pos, int count)
    {
        if (data != null)
        {
            ((ChatControl)data).fill_private(pos, count);
        }
    }

    public partial class ChatImage
    {

        public bool draw(in Transform transform, float w, float h)
        {
            if (width == 0.0f || height == 0.0f || !loaded)
            {
                return false;
            }

            set_render_states(ClientDALib.Pipeline, flat_blend_states);
            set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
            set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
            ClientDALib.Pipeline!.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
            ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
            global::Liberty.Graphics.Textures.TextureFrame frame;
            if (ClientDALib.TextureLib!.GetFrame(texture, 0, out frame) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                ClientDALib.Pipeline.SetTexture(0, frame.Texture);
            }
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline, transform);

            TPrimitiveBuilder<RPVertex> builder = new(ClientDALib.Pipeline);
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
            builder.Delete();
            return true;
        }
    }

    public partial class ChatTextInputDisplay
    {

        public override bool setup(Win3D? parent, MsgArg param)
        {
            bool result = base.setup(parent, 0);
            outline = true;
            showBackground = true;
            closeAfterSend = false;
            background.width = 0.08f;
            background.height = 0.05333333f;
            background.name = "ChatBackground";
            width = INPUT_WIDTH;
            height = INPUT_HEIGHT;
            ReadText(systemName, 0, 0x6003B, "DEBUG - system");
            ReadText(localName, 0, 0x6003A, "DEBUG - local");
            ReadText(groupName, 0, 0x60039, "DEBUG - group");
            ReadText(consoleName, 0, 0x60038, "DEBUG - console");
            ReadText(universeName, 0, 0x6003C, "DEBUG - universe");
            if (groupMembers != null)
            {
                members = groupMembers;
            }
            set_use_style(true);
            set_target(CHATID_SYSTEM);
            rebuild();
            size = new WinSize(width * 0.5f, height * 0.5f, 0.0f);
            mouseAreaOffset = new Vector(width * 0.5f, height * 0.5f, 0.0f);
            zOrder = 7;
            layer = 7;
            return result;
        }

        public void next_target()
        {
            CHAT_ID next = new();
            CHAT_ID self = new(clientID);
            if (to == CHATID_SYSTEM)
            {
                next = CHATID_SYSTEM;
                foreach (ref var entry in members!.members)
                {
                    if (!entry.first.channel && entry.first != self)
                    {
                        next = entry.first;
                        break;
                    }
                }
            }
            else if (to == CHATID_GROUP)
            {
                next = CHATID_SYSTEM;
            }
            else
            {
                var it = members!.members.find(to);
                if (it != members.members.end())
                {
                    for (;;)
                    {
                        ++it;
                        if (it == members.members.end())
                        {
                            next = CHATID_GROUP;
                            break;
                        }
                        if (it.Value.first != self)
                        {
                            next = it.Value.first;
                            break;
                        }
                    }
                }
            }
            if (next == CHATID_GROUP && !GroupListed())
            {
                next = CHATID_SYSTEM;
            }
            set_target(next);
        }

        public void previous_target()
        {
            CHAT_ID previous = new();
            CHAT_ID self = new(clientID);
            if (to == CHATID_SYSTEM && GroupListed())
            {
                previous = CHATID_GROUP;
            }
            else if (to == CHATID_GROUP || to == CHATID_SYSTEM)
            {
                previous = CHATID_SYSTEM;
                for (var it = members!.members.rbegin(); it != members.members.rend(); ++it)
                {
                    if (it.Value.first.channel)
                    {
                        break;
                    }
                    if (it.Value.first != self)
                    {
                        previous = it.Value.first;
                        break;
                    }
                }
            }
            else
            {
                previous = CHATID_SYSTEM;
                var it = members!.members.find(to);
                if (it != members.members.end())
                {
                    while (it != members.members.begin())
                    {
                        --it;
                        if (it.Value.first.channel)
                        {
                            break;
                        }
                        if (it.Value.first != self)
                        {
                            previous = it.Value.first;
                            break;
                        }
                    }
                }
            }
            if (previous == CHATID_GROUP && !GroupListed())
            {
                previous = CHATID_SYSTEM;
            }
            set_target(previous);
        }

        public void set_target(in CHAT_ID id)
        {
            string text = " ";
            RenderDisplayList? name = null;
            ushort style;
            if (id == CHATID_SYSTEM)
            {
                style = RICHTEXT_SYSTEM_STYLE;
                name = systemName;
                set_outline_color(colorLightBlue);
            }
            else if (id == CHATID_LOCAL)
            {
                style = STYLE_LOCAL;
                name = localName;
                set_outline_color(colorGreen);
            }
            else if (id == CHATID_GROUP)
            {
                style = STYLE_GROUP;
                name = groupName;
                set_outline_color(COLOR_GROUP);
            }
            else if (id == CHATID_UNIVERSE)
            {
                style = STYLE_UNIVERSE;
                name = universeName;
                set_outline_color(COLOR_UNIVERSE);
            }
            else if (id == CHATID_CONSOLE)
            {
                style = STYLE_CONSOLE;
                name = consoleName;
                set_outline_color(colorGreen);
            }
            else
            {
                style = STYLE_PLAYER;
                if (members != null)
                {
                    name = members.find_name(id);
                }
                else
                {
                    text = " ????";
                }
                set_outline_color(colorGreen);
            }
            to = id;
            prefix.nodes.clear();
            prefix.nodes.push_back(new RDLNodePtr(new StyleNode(style)));
            prefix.nodes.push_back(new RDLNodePtr(new TextNode(text, -1)));
            if (name != null)
            {
                AppendNodes(prefix, name);
            }
            prefix.nodes.push_back(new RDLNodePtr(new TextNode("->", -1)));
            get_style().nodes.clear();
            get_style().nodes.push_back(new RDLNodePtr(new StyleNode(style)));
        }

        public override void update()
        {
            if (members != null && changes != members.changes)
            {
                if (!members.has(to))
                {
                    SetChatTarget(CHATID_SYSTEM);
                    rebuild();
                }
                changes = members.changes;
            }
            base.update();
        }

        public override void draw()
        {
            NeuroNet_FlushControls();
            if (showBackground)
            {
                if (!background.loaded)
                {
                    background.load();
                }
                background.draw(transform, width, height);
            }
            base.draw();
        }

        public override bool handle(int @event)
        {
            if (@event != USER_PAUSE)
            {
                return base.handle(@event);
            }
            clear_text();
            Chat_OpenInput(false);
            KeyMap_SendEvent(USER_PAUSE, false);
            return true;
        }

        public override bool handle_key(KeyMapState? state)
        {
            if (state!.down && active)
            {
                switch (state.key)
                {
                    case VK_RETURN:
                        if (get_text(ref global::System.Runtime.CompilerServices.Unsafe.NullRef<string>(), 0) > 0)
                        {
                            Chat_Send(text, to);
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
            return base.handle_key(state);
        }
    }

    public partial class NN_GroupControl
    {
        public NN_GroupControl()
        {
            members = null;
            membersChanges = 0;
            requestClient = CHATID_CONSOLE;
            requestShip = 0;
            closeButton = null;
            leaveButton = null;
            acceptButton = null;
            declineButton = null;
            requestDisplay = null;
            attentionTitle = null;
        }

        protected override void Destruct()
        {
            if (groupControl == this)
            {
                groupControl = null;
            }
            titleText.Delete();
            memberDiedText.Delete();
            notInGroupText.Delete();
            joinFullText.Delete();
            joinMemberText.Delete();
            notInvitedText.Delete();
            joinSelfText.Delete();
            inviteMemberText.Delete();
            inviteFullText.Delete();
            inviteSelfText.Delete();
            onMissionText.Delete();
            ownMissionText.Delete();
            memberLeftText.Delete();
            leftText.Delete();
            newMemberText.Delete();
            joinedText.Delete();
            inviteSentText.Delete();
            noRequestText.Delete();
            declineTradeText.Delete();
            acceptTradeText.Delete();
            declineText.Delete();
            acceptText.Delete();
            tradeRequestText.Delete();
            invitedText.Delete();
            leaveText.Delete();
            base.Destruct();
        }

        internal void set_members(GroupMembers? value)
        {
            members = value;
            show_first_request();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            if (!base.setup(parent, 0))
            {
                return false;
            }
            offset = new Vector(0.0f, 0.052f, 0.0f);
            set_model("Interface\\intro\\objects\\MULTI_attentionreq'd.cmp", null);
            unknown2D2 = true;

            ReadText(invitedText, 0, 0x60064, "DEBUG - You have received a group invitation from:");
            ReadText(tradeRequestText, 0, 0x6006F, "DEBUG - You have received a trade request from:");
            ReadText(leaveText, RICHTEXT_BUTTON_STYLE, 0x60020, "DEBUG - Leave Group");
            ReadText(acceptText, RICHTEXT_BUTTON_STYLE, 0x60013, "DEBUG - Accept");
            ReadText(declineText, RICHTEXT_BUTTON_STYLE, 0x6001A, "DEBUG - Decline");
            ReadText(acceptTradeText, RICHTEXT_BUTTON_STYLE, 0x60014, "DEBUG - Accept Trade");
            ReadText(declineTradeText, RICHTEXT_BUTTON_STYLE, 0x6001B, "DEBUG - Decline Trade");
            ReadText(noRequestText, RICHTEXT_TEXT_STYLE, 0x6006D, "DEBUG - There are no outstanding group invitations.");
            ReadText(inviteSentText, RICHTEXT_NOTICE_STYLE, 0x60065, "DEBUG - Group invitation sent to:");
            ReadText(joinedText, RICHTEXT_NOTICE_STYLE, 0x60067, "DEBUG - You have joined into a group with:");
            ReadText(newMemberText, RICHTEXT_NOTICE_STYLE, 0x60066, "DEBUG - New group member:");
            ReadText(leftText, RICHTEXT_NOTICE_STYLE, 0x60069, "DEBUG - You have left your group.");
            ReadText(memberLeftText, RICHTEXT_NOTICE_STYLE, 0x60068, "DEBUG - A group member has left:");
            ReadText(ownMissionText, RICHTEXT_NOTICE_STYLE, 0x60060, "DEBUG - You must abort or complete your mission.");
            ReadText(onMissionText, RICHTEXT_NOTICE_STYLE, 0x60061,
                "DEBUG - A player failed to join your group due to already being involved in a mission: ");
            ReadText(inviteSelfText, RICHTEXT_NOTICE_STYLE, 0x6005B, "DEBUG - You cannot invite yourself to join a group.");
            ReadText(inviteFullText, RICHTEXT_NOTICE_STYLE, 0x60059, "DEBUG - Your group is full.");
            ReadText(inviteMemberText, RICHTEXT_NOTICE_STYLE, 0x6005A,
                "DEBUG - You cannot invite a player already in your group.");
            ReadText(joinSelfText, RICHTEXT_NOTICE_STYLE, 0x6005E, "DEBUG - You cannot join your own group.");
            ReadText(notInvitedText, RICHTEXT_NOTICE_STYLE, 0x60062,
                "DEBUG - You have not received an invitation to this group:");
            ReadText(joinMemberText, RICHTEXT_NOTICE_STYLE, 0x6005D, "DEBUG - You are already a member of this group:");
            ReadText(joinFullText, RICHTEXT_NOTICE_STYLE, 0x6005C, "DEBUG - Sorry, but this group is now full:");
            ReadText(notInGroupText, RICHTEXT_NOTICE_STYLE, 0x6005F,
                "DEBUG - You cannot leave your group because you are not in a group.");
            ReadText(memberDiedText, RICHTEXT_NOTICE_STYLE, 0x60051, "DEBUG - A player has died:");
            ReadText(titleText, 0, 0x60012, "DEBUG - ATTENTION REQUIRED");

            requestDisplay = (RichTextWin?)Win3D_CreateWindow("RequestDisplay", "RichTextWin", this, 0);
            if (requestDisplay != null)
            {
                requestDisplay.set_position(new Vector(REQUEST_X, REQUEST_Y, 0.0f));
                requestDisplay.set_size(REQUEST_WIDTH, REQUEST_HEIGHT);
                requestDisplay.set_auto_scroll_bar(true);
                requestDisplay.set_outline_color(colorLightBlueAlpha);
                requestDisplay.set_vertical_align(RICHTEXT_ALIGN_CENTER);
                requestDisplay.get_tool_tip()!.ids = IDS_TIP_REQUEST;
                requestDisplay.set_has_tip(true);
            }
            acceptButton = create_rich_text_button("BtnAccept", "ui_select_item", ACCEPT_POSITION, GROUP_BUTTON_SIZE, false,
                false, (int)IDS_TIP_ACCEPT, 0, 0, 0);
            acceptButton!.richTextRef!.append(new RDLRefNode(acceptText));
            declineButton = create_rich_text_button("BtnDecline", "ui_select_item", DECLINE_POSITION, GROUP_BUTTON_SIZE, false,
                false, (int)IDS_TIP_DECLINE, 0, 0, 0);
            declineButton!.richTextRef!.append(new RDLRefNode(declineText));
            leaveButton = create_rich_text_button("BtnLeave", "ui_select_item", LEAVE_POSITION, GROUP_BUTTON_SIZE, false,
                false, (int)IDS_TIP_LEAVE, 0, 0, 0);
            leaveButton!.richTextRef!.append(new RDLRefNode(leaveText));
            closeButton = create_button_control("BtnClose", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.23f, 0.23f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                false, false, (int)IDS_CLOSE, 0, 0);
            attentionTitle = create_rich_text("AttentionTitle", REQUEST_WIDTH, ATTENTION_TITLE_HEIGHT,
                new Vector(REQUEST_X, ATTENTION_TITLE_HEIGHT + REQUEST_Y, 0.0f), false);
            attentionTitle!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
            attentionTitle.append(new StyleNode(RICHTEXT_TITLE_STYLE));
            attentionTitle.append(new RDLRefNode(titleText));
            leaveButton.show();
            acceptButton.show();
            declineButton.show();
            if (groupMembers != null)
            {
                set_members(groupMembers);
            }
            show_first_request();
            requestClient = CHATID_CONSOLE;
            requestShip = 0;
            size.set(@object);
            return true;
        }

        public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
        {
            switch (command)
            {
                case WIN_COMMAND_SHOW:
                    if (parent != null)
                    {
                        move_to(parent.transform.Translation);
                    }
                    show_first_request();
                    return true;

                case WIN_COMMAND_HIDE:
                    if (parent != null)
                    {
                        Win3D_SetParent(this, null);
                    }
                    hide();
                    show_first_request();
                    return true;
            }
            return base.handle_command(command, arg1, arg2);
        }

        public override void update_disabled()
        {
            if (members != null && !visible)
            {
                bool dropped = false;
                uint now = ChatTime();
                var it = requests.begin();
                while (it != requests.end() && now - it.Value.time > REQUEST_TIMEOUT)
                {
                    if (it.Value.client != CHATID_CONSOLE && it.Value.ship != 0)
                    {
                        Globals.g_pServer!.StopTradeRequest(it.Value.client.id);
                    }
                    it = requests.erase(it);
                    dropped = true;
                }
                if (dropped)
                {
                    show_first_request();
                }
            }
            base.update_disabled();
        }

        public override void update()
        {
            if (members != null && membersChanges != members.changes)
            {
                membersChanges = members.changes;
                show_first_request();
            }
            update_Own();
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message == WIN_CLICKED)
            {
                if (arg1 == MsgArg.Of(acceptButton))
                {
                    if (requestClient != CHATID_CONSOLE)
                    {
                        if (requestShip == 0)
                        {
                            Chat_SendGroupMessage(GROUP_JOIN, requestClient);
                        }
                        else
                        {
                            GameObject? own = ObjDB_FindByID(playerShip, (int)OBJDB_SHIP);
                            GameObject? other = ObjDB_FindByID(requestShip, (int)OBJDB_SHIP);
                            if (own != null && other != null)
                            {
                                Ship.cast(own)!.get_cship()!.set_target(other);
                                Globals.g_pServer!.RequestTrade(clientID, requestClient.id);
                            }
                        }
                        requests.pop_front();
                        show_first_request();
                        if (requests.empty())
                        {
                            NeuroNet_CloseWindow();
                        }
                    }
                    return 0;
                }
                if (arg1 == MsgArg.Of(declineButton))
                {
                    if (requestClient != CHATID_CONSOLE)
                    {
                        if (requestShip != 0)
                        {
                            Globals.g_pServer!.StopTradeRequest(requestClient.id);
                        }
                        requests.pop_front();
                        show_first_request();
                        if (requests.empty())
                        {
                            NeuroNet_CloseWindow();
                        }
                    }
                }
                else if (arg1 == MsgArg.Of(leaveButton))
                {
                    Chat_SendGroupMessage(GROUP_LEAVE, new CHAT_ID(clientID));
                    return 0;
                }
                else if (arg1 == MsgArg.Of(closeButton))
                {
                    NeuroNet_CloseWindow();
                }
            }
            return base.handle_message(message, arg1, arg2);
        }

        public void show_first_request()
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
                acceptButton!.active = false;
                declineButton!.active = false;
                requestDisplay!.clear();
                requestDisplay.append(new JustifyNode(JUSTIFY_CENTER));
                requestDisplay.append(new StyleNode(RICHTEXT_TEXT_STYLE));
                requestDisplay.append(new RDLRefNode(noRequestText));
                if (openMainButton != null && !visible)
                {
                    openMainButton.set_group_red(false);
                    openMainButton.set_group_request(0);
                }
            }
            else
            {
                acceptButton!.active = true;
                declineButton!.active = true;
                requestDisplay!.clear();
                requestDisplay.append(new JustifyNode(JUSTIFY_CENTER));
                requestDisplay.append(new StyleNode(RICHTEXT_TEXT_STYLE));
                RichTextWin? acceptLabel = acceptButton.richTextRef;
                RichTextWin? declineLabel = declineButton.richTextRef;
                acceptLabel!.clear();
                declineLabel!.clear();
                if (requestShip == 0)
                {
                    requestDisplay.append(new RDLRefNode(invitedText));
                    acceptLabel.append(new RDLRefNode(acceptText));
                    declineLabel.append(new RDLRefNode(declineText));
                }
                else
                {
                    requestDisplay.append(new RDLRefNode(tradeRequestText));
                    acceptLabel.append(new RDLRefNode(acceptTradeText));
                    declineLabel.append(new RDLRefNode(declineTradeText));
                }
                requestDisplay.append(new ParagraphNode());
                requestDisplay.append(new JustifyNode(JUSTIFY_CENTER));
                requestDisplay.append(new StyleNode(STYLE_NAME));
                if (members != null)
                {
                    RenderDisplayList? name = members.find_name(requestClient);
                    if (name != null)
                    {
                        requestDisplay.append(name);
                    }
                }
                if (openMainButton != null && !visible)
                {
                    openMainButton.set_group_red(true);
                    openMainButton.set_group_request(requestShip == 0 ? 2 : 1);
                }
            }
            leaveButton!.active = !groupPlayers.empty();
        }

        public void add_trade_request(uint ship)
        {
            foreach (TradeRequest request in requests)
            {
                if (request.from(ship))
                {
                    return;
                }
            }

            TradeRequest request2 = new();
            request2.ship = ship;
            GameObject? @object = ObjDB_FindByID(ship, (int)OBJDB_SHIP);
            if (@object != null)
            {
                request2.client = new CHAT_ID(@object.owner_player());
            }
            request2.time = ChatTime();
            requests.push_back(request2.Clone());
            show_first_request();

            RenderDisplayList? line = Chat_NewLogLine();
            RenderDisplayList? name = groupMembers!.find_name(request2.client);
            if (name != null)
            {
                line!.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_NOTICE_STYLE)));
                line.nodes.push_back(new RDLNodePtr(new RDLRefNode(tradeRequestText)));
                AppendNodes(line, name);
                if (chatLog != null)
                {
                    chatLog.rebuild();
                }
            }
            else
            {
                DropLogLine(line);
            }
        }

        public bool drop_invites()
        {
            bool dropped = false;
            var it = requests.begin();
            while (it != requests.end())
            {
                if (it.Value.ship == 0 && it.Value.client != CHATID_CONSOLE)
                {
                    it = requests.erase(it);
                    dropped = true;
                }
                else
                {
                    ++it;
                }
            }
            return dropped;
        }

        public void drop_invite(uint player)
        {
            CHAT_ID id = new(player);
            if (id == CHATID_CONSOLE)
            {
                return;
            }
            for (var it = requests.begin(); it != requests.end(); ++it)
            {
                if (it.Value.ship == 0 && it.Value.client == id)
                {
                    requests.erase(it);
                    show_first_request();
                    break;
                }
            }
        }

        public void reset()
        {
            groupPlayers.clear();
            requests.clear();
            show_first_request();
        }

        public void receive(global::System.ReadOnlySpan<byte> rdl, uint length)
        {
            if (length != 8)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/nn/NN_Chat.cpp", 1636,
                    "Received mis-sized invite message.\n");
                return;
            }

            RenderDisplayList? line = Chat_NewLogLine();
            GroupMessagePacket message = new();
            message.type = global::System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(rdl.Slice(0, 4));
            message.player = global::System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(rdl.Slice(4, 4));
            CHAT_ID player = new(message.player);

            bool with_name(RenderDisplayList text)
            {
                RenderDisplayList? name = groupMembers!.find_name(player);
                if (name == null)
                {
                    return false;
                }
                line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(text)));
                AppendNodes(line, name);
                return true;
            }

            bool shown = true;
            switch (message.type)
            {
                case GROUP_INVITE:
                case GROUP_LEAVE:
                case GROUP_JOIN:
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/nn/NN_Chat.cpp", 1662,
                        "Received a group command on a client. This is illegal.\n");
                    shown = false;
                    break;

                case GROUP_INVITE_SENT:
                    shown = with_name(inviteSentText);
                    break;

                case GROUP_INVITED:
                {
                    bool listed = false;
                    foreach (TradeRequest request in requests)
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
                    TradeRequest request2 = new();
                    request2.client = player;
                    request2.time = ChatTime();
                    requests.push_back(request2.Clone());
                    show_first_request();
                    RenderDisplayList? name = groupMembers!.find_name(player);
                    if (name == null)
                    {
                        shown = false;
                        break;
                    }
                    line!.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_NOTICE_STYLE)));
                    line.nodes.push_back(new RDLNodePtr(new RDLRefNode(invitedText)));
                    AppendNodes(line, name);
                    break;
                }

                case GROUP_JOINED:
                    if (drop_invites())
                    {
                        show_first_request();
                    }
                    groupPlayers.insert(player);
                    show_first_request();
                    shown = with_name(joinedText);
                    break;

                case GROUP_NEW_MEMBER:
                    drop_invite(message.player);
                    groupPlayers.insert(player);
                    show_first_request();
                    shown = with_name(newMemberText);
                    break;

                case GROUP_LEFT:
                    groupPlayers.clear();
                    show_first_request();
                    if (hudManeuvers != null)
                    {
                        CShip? ship = CShip.cast(Space_GetPlayer());
                        if (ship != null)
                        {
                            IBehaviorManager? behavior = ship.get_behavior_interface();
                            if (behavior != null && behavior.behaviorID == BEHAVIOR_FORMATION)
                            {
                                hudManeuvers.start_maneuver(BEHAVIOR_FREE_FLIGHT, false);
                            }
                        }
                    }
                    line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(leftText)));
                    break;

                case GROUP_MEMBER_LEFT:
                    groupPlayers.erase(player);
                    show_first_request();
                    shown = with_name(memberLeftText);
                    break;

                case GROUP_ON_MISSION:
                    if (message.player == clientID)
                    {
                        line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(ownMissionText)));
                    }
                    else
                    {
                        shown = with_name(onMissionText);
                    }
                    break;

                case GROUP_INVITE_SELF:
                    line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(inviteSelfText)));
                    break;

                case GROUP_INVITE_FULL:
                    line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(inviteFullText)));
                    break;

                case GROUP_INVITE_MEMBER:
                    shown = with_name(inviteMemberText);
                    break;

                case GROUP_JOIN_SELF:
                    line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(joinSelfText)));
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
                    line!.nodes.push_back(new RDLNodePtr(new RDLRefNode(notInGroupText)));
                    break;

                case GROUP_MEMBER_DIED:
                    shown = with_name(memberDiedText);
                    break;

                default:
                    shown = false;
                    break;
            }

            if (!shown)
            {
                DropLogLine(line);
            }
            else if (chatLog != null)
            {
                chatLog.rebuild();
            }
        }
    }

    public partial class ChatControl
    {
        public ChatControl()
        {
            membersChanges = 0;
            groupIcon = null;
            systemIcon = null;
            inactiveIcon = null;
            upPip = null;
            downPip = null;
            sortColumn = 1;
            members = null;
            history = null;
            historyTitle = null;
            broadcastTitle = null;
            privateTitle = null;
            broadcastList = null;
            privateList = null;
            closeButton = null;
        }

        protected override void Destruct()
        {
            for (int i = columnTitles.Length - 1; i >= 0; i--)
            {
                columnTitles[i].Delete();
            }
            noneText.Delete();
            privateTitleText.Delete();
            broadcastTitleText.Delete();
            historyTitleText.Delete();
            base.Destruct();
        }

        public void refresh()
        {
            update_ranges();
            fill_private(privateList!.get_pos(), (int)privateList.get_row_count());
            fill_broadcast(broadcastList!.get_pos(), (int)broadcastList.get_row_count());
        }

        public void open()
        {
            if (parent != null)
            {
                move_to(parent.transform.Translation);
            }
            refresh();
            show();
            history!.update();
            history.layout();
            history.scroll_to_end();
            if (msgWindow != null)
            {
                msgWindow.hide();
            }
        }

        public void select(UIScrollTable? table)
        {
            CHAT_ID id = CHATID_SYSTEM;
            uint row = 0;
            if (table!.get_selection(ref row))
            {
                RowData? data = RowData.get(table.get_row(row));
                if (data != null)
                {
                    id = data.id;
                }
            }
            if (id != ChatTarget())
            {
                SetChatTarget(id);
                refresh();
            }
        }

        public void fill_broadcast(int pos, int count)
        {
            if (members == null)
            {
                return;
            }
            CHAT_ID current = ChatTarget();
            StdVector<GroupRow> rows = new(() => new GroupRow());
            foreach (ref var entry in members.members)
            {
                if (entry.first.channel)
                {
                    rows.push_back(new GroupRow { id = entry.first, member = entry.second });
                }
            }
            int n = rows.size();

            broadcastList!.clear_selection();
            int i = 0;
            for (; pos + i < n && i < count; i++)
            {
                GroupRow entry = rows[pos + i];
                RenderDisplayList? cell = null;
                if (!broadcastList.get_cell((uint)i, 0, ref cell))
                {
                    continue;
                }
                bool enabled = true;
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_LEFT)));
                if (entry.id == current)
                {
                    cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_SELECTED_STYLE)));
                }
                else
                {
                    cell.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_PLAYER)));
                    if (entry.id == CHATID_SYSTEM)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_SYSTEM_STYLE)));
                    }
                    else if (entry.id == CHATID_LOCAL)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_LOCAL)));
                    }
                    else if (entry.id == CHATID_GROUP)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_SYSTEM_STYLE)));
                        if (groupControl != null)
                        {
                            enabled = !groupControl.groupPlayers.empty();
                        }
                    }
                    else if (entry.id == CHATID_CONSOLE)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_CONSOLE)));
                    }
                    else if (entry.id == CHATID_UNIVERSE)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_UNIVERSE)));
                    }
                    else
                    {
                        cell.nodes.push_back(new RDLNodePtr(new StyleNode(STYLE_PLAYER)));
                    }
                }

                uint tip = 0;
                if (entry.id == CHATID_SYSTEM)
                {
                    tip = IDS_TIP_SYSTEM;
                }
                else if (entry.id == CHATID_LOCAL)
                {
                    tip = IDS_TIP_LOCAL;
                }
                else if (entry.id == CHATID_GROUP)
                {
                    tip = IDS_TIP_GROUP;
                }
                else if (entry.id == CHATID_CONSOLE)
                {
                    tip = IDS_TIP_CONSOLE;
                }
                ToolTipInfo? info = broadcastList.get_row_tip((uint)i);
                if (info != null)
                {
                    info.ids = tip;
                }

                if (!enabled)
                {
                    cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_INACTIVE_STYLE)));
                }
                cell.nodes.push_back(new RDLNodePtr(new TextNode("  ", -1)));
                if (enabled)
                {
                    if (entry.id == CHATID_SYSTEM)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new ImageNode(systemIcon)));
                    }
                    else if (entry.id == CHATID_GROUP)
                    {
                        cell.nodes.push_back(new RDLNodePtr(new ImageNode(groupIcon)));
                    }
                }
                else
                {
                    cell.nodes.push_back(new RDLNodePtr(new ImageNode(inactiveIcon)));
                }
                cell.nodes.push_back(new RDLNodePtr(new TextNode("  ", -1)));
                AppendNodes(cell, entry.member!.name);

                UIFastTable.Row row = broadcastList.get_row((uint)i)!;
                row.highlight = enabled;
                row.selectable = enabled;
                row.line = true;
                RowData.get(row)!.id = entry.id;
                if (entry.id == current)
                {
                    broadcastList.select((uint)i);
                }
                broadcastList.update_cell((uint)i, 0);
            }
            for (; i < count; i++)
            {
                broadcastList.clear_cell((uint)i, 0);
                UIFastTable.Row row = broadcastList.get_row((uint)i)!;
                row.highlight = false;
                row.selectable = false;
                row.line = false;
            }
        }

        internal void fill_player(uint row, GroupRow player, bool other)
        {
            bool current = player.id == ChatTarget();
            RenderDisplayList? cell = null;
            if (privateList!.get_cell(row, 0, ref cell))
            {
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_LEFT)));
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(current ? RICHTEXT_ROW_SELECTED_STYLE : RICHTEXT_ROW_STYLE)));
                if (!other)
                {
                    cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_INACTIVE_STYLE)));
                }
                AppendNodes(cell, player.member!.name);
                privateList.set_cell_span(row, 0, true);
                privateList.update_cell(row, 0);
            }
            for (int column = 1; column < COLUMN_COUNT; column++)
            {
                if (privateList.get_cell(row, (uint)column, ref cell))
                {
                    cell!.nodes.clear();
                }
            }
            UIFastTable.Row first = privateList.get_row(row)!;
            first.highlight = other;
            first.selectable = other;
            first.line = true;
            first.group = (int)row;
            RowData.get(first)!.id = player.id;
            if (current)
            {
                privateList.select(row);
            }

            row++;
            UIFastTable.Row? second = privateList.get_row(row);
            if (second == null)
            {
                return;
            }
            ushort valueStyle = current ? STYLE_SELECTED_VALUE : STYLE_LIST_VALUE;
            string text;
            if (privateList.get_cell(row, 1, ref cell))
            {
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(valueStyle)));
                if (player.member!.value != 0)
                {
                    text = CFormat.Swprintf("%u", (uint)player.member.value);
                    cell.nodes.push_back(new RDLNodePtr(new TextNode(text, -1)));
                }
                else
                {
                    cell.nodes.push_back(new RDLNodePtr(new RDLRefNode(noneText)));
                }
                privateList.set_cell_span(row, 1, false);
                privateList.update_cell(row, 1);
            }
            if (privateList.get_cell(row, 2, ref cell))
            {
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(valueStyle)));
                text = CFormat.Swprintf("%u", (uint)player.member!.rank);
                cell.nodes.push_back(new RDLNodePtr(new TextNode(text, -1)));
                privateList.set_cell_span(row, 2, false);
                privateList.update_cell(row, 2);
            }
            if (privateList.get_cell(row, 3, ref cell))
            {
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(valueStyle)));
                if (systemNames != null)
                {
                    cell.nodes.push_back(new RDLNodePtr(new RDLRefNode(systemNames.get(player.member!.system))));
                }
                privateList.set_cell_span(row, 3, false);
                privateList.update_cell(row, 3);
            }
            second.highlight = other;
            second.selectable = other;
            second.line = false;
            second.group = (int)(row - 1);
            RowData.get(second)!.id = player.id;
        }

        public void fill_private(int pos, int count)
        {
            if (members == null)
            {
                return;
            }
            CHAT_ID self = new(clientID);
            bool listed(in CHAT_ID id)
            {
                return !id.channel && id != CHATID_CONSOLE;
            }
            bool grouped(in CHAT_ID id)
            {
                return id != self && groupControl != null && groupControl.groupPlayers.count(id) != 0;
            }

            int selfRows = members.has(self) ? 1 : 0;
            StdVector<GroupRow> rows = new(members.members.size(), () => new GroupRow());
            int inGroup = 0;
            foreach (ref var entry in members.members)
            {
                if (listed(entry.first) && grouped(entry.first))
                {
                    inGroup++;
                }
            }
            int total = 0;
            int groupCount = 0;
            int otherCount = 0;
            foreach (ref var entry in members.members)
            {
                CHAT_ID id = entry.first;
                if (!listed(id))
                {
                    continue;
                }
                GroupRow row2;
                if (id == self)
                {
                    row2 = rows[0];
                    total++;
                }
                else if (grouped(id))
                {
                    row2 = rows[selfRows + groupCount++];
                }
                else
                {
                    row2 = rows[inGroup + selfRows + otherCount++];
                }
                row2.id = id;
                row2.member = entry.second;
            }
            total += otherCount + groupCount;

            Comparer? comparer = ascending[sortColumn] ? ASCENDING_COMPARERS[sortColumn]
                : DESCENDING_COMPARERS[sortColumn];
            if (groupCount != 0)
            {
                Std.qsort(rows.data().Slice(selfRows, groupCount), (a, b) => comparer!(a, b));
            }
            if (otherCount != 0)
            {
                Std.qsort(rows.data().Slice(groupCount + selfRows, otherCount), (a, b) => comparer!(a, b));
            }

            for (int column = 0; column < COLUMN_COUNT; column++)
            {
                RenderDisplayList? cell = null;
                if (!privateList!.get_cell(0, (uint)column, ref cell))
                {
                    continue;
                }
                cell!.nodes.clear();
                cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                bool sorted = column == (int)sortColumn;
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(sorted ? STYLE_COLUMN_SORTED : STYLE_COLUMN)));
                cell.nodes.push_back(new RDLNodePtr(new RDLRefNode(columnTitles[column])));
                if (sorted)
                {
                    cell.nodes.push_back(new RDLNodePtr(new ImageNode(ascending[column] ? downPip : upPip)));
                }
            }
            UIFastTable.Row header = privateList!.get_row(0)!;
            header.highlight = false;
            header.selectable = false;
            privateList.clear_selection();

            uint row = 1;
            for (int i = (int)((uint)pos >> 1); i < total; i++, row += 2)
            {
                if (row >= privateList.get_row_count())
                {
                    break;
                }
                fill_player(row, rows[i], rows[i].id != self);
            }
            bool first = true;
            for (; row < (uint)count; row++)
            {
                for (int column = 0; column < COLUMN_COUNT; column++)
                {
                    privateList.clear_cell(row, (uint)column);
                }
                UIFastTable.Row tableRow = privateList.get_row(row)!;
                tableRow.highlight = false;
                tableRow.selectable = false;
                tableRow.line = first;
                first = false;
            }

            privateTitle!.clear();
            privateTitle.append(new RDLRefNode(privateTitleText));
            string text = CFormat.Swprintf(" (%d)", total);
            privateTitle.append(new TextNode(text, -1));
        }

        public override void on_close()
        {
            DeviceTRC context = privateList!.get_context();
            context.destroy_image(upPip);
            context.destroy_image(downPip);
            context.destroy_image(groupIcon);
            context.destroy_image(systemIcon);
            context.destroy_image(inactiveIcon);
            base.on_close();
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            if (!base.setup(parent, 0))
            {
                return false;
            }
            offset = new Vector(0.0f, 0.056f, 0.0f);
            set_model("Interface\\NeuroNet\\Chat\\CHAT_background.cmp", null);
            unknown2D2 = true;
            ReadText(broadcastTitleText, STYLE_WINDOW_TITLE, 0x6002C, "DEBUG - Broadcast Channels");
            ReadText(historyTitleText, STYLE_WINDOW_TITLE, 0x60032, "DEBUG - Chat History");
            ReadText(privateTitleText, STYLE_WINDOW_TITLE, 0x60033, "DEBUG - Private Channels");
            ReadText(noneText, 0, 0x60054, "DEBUG - None");
            for (int i = 0; i < COLUMN_COUNT; i++)
            {
                if (RichText_ReadInfocard(COLUMN_TITLES[i], columnTitles[i]))
                {
                    RichText_RemoveLastParagraph(columnTitles[i]);
                }
            }

            history = (MsgWin?)Win3D_CreateWindow("HistoryDisplay", "MsgWin", this, 0);
            if (history != null)
            {
                history.set_position(new Vector(HISTORY_X, HISTORY_Y, 0.0f));
                history.set_size(HISTORY_WIDTH, HISTORY_HEIGHT);
                history.set_auto_scroll_bar(true);
                history.set_text(chatLog != null ? chatLog.log : null);
                history.set_outline_color(colorLightBlueAlpha);
                history.set_outline(false);
                history.set_follow_end(true);
                history.get_tool_tip()!.ids = IDS_TIP_HISTORY;
                history.set_has_tip(true);
            }
            closeButton = create_button_control("BtnCCClose", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.44f, 0.23f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                false, false, (int)IDS_CLOSE, 0, 0);

            UIFastTable.Create create = new();
            create.width = LIST_WIDTH;
            create.height = BROADCAST_HEIGHT;
            create.rows = (uint)BROADCAST_ROWS;
            create.columns = 1;
            broadcastList = (UIScrollTable?)Win3D_CreateWindow("BroadcastList", "UIScrollTable", this,
                MsgArg.Of(create));
            if (broadcastList != null)
            {
                broadcastList.set_position(new Vector(LIST_X, BROADCAST_Y, 0.0f));
                broadcastList.set_line_color(colorLightBlueAlpha);
                broadcastList.set_resizable(false, false);
                broadcastList.set_single_line(true);
                broadcastList.set_border(false, false, false, true);
                broadcastList.set_selection_bar(false);
                broadcastList.set_tip_mode(UIFastTable.TIP_ROW);
                broadcastList.set_has_tip(true);
                broadcastList.set_scroll_distance(broadcastList.get_margin() * 4.0f);
                broadcastList.set_callback(BroadcastScrolled, this);
                for (int i = 0; i < BROADCAST_ROWS; i++)
                {
                    UIFastTable.Row? row = broadcastList.get_row((uint)i);
                    if (row != null)
                    {
                        RowData data = new RowData(CHATID_SYSTEM);
                        row.data.CopyFrom(data);
                        data.release();
                    }
                }
            }
            create.width = LIST_WIDTH;
            create.height = PRIVATE_HEIGHT;
            create.rows = (uint)PRIVATE_ROWS;
            create.columns = (uint)COLUMN_COUNT;
            privateList = (UIScrollTable?)Win3D_CreateWindow("PrivateList", "UIScrollTable", this,
                MsgArg.Of(create));
            if (privateList != null)
            {
                privateList.set_position(new Vector(LIST_X, PRIVATE_Y, 0.0f));
                privateList.set_line_color(colorLightBlueAlpha);
                privateList.set_resizable(false, false);
                privateList.set_single_line(true);
                privateList.set_column_lines(false);
                privateList.set_border(false, false, false, true);
                privateList.set_selection_bar(false);
                privateList.set_margins(2, 0);
                privateList.set_tip_mode(UIFastTable.TIP_TABLE);
                privateList.get_tool_tip()!.ids = IDS_TIP_PRIVATE_LIST;
                privateList.set_has_tip(true);
                privateList.set_scroll_distance(privateList.get_margin() * 4.0f);
                privateList.set_callback(PrivateScrolled, this);
                for (int i = 0; i < PRIVATE_ROWS; i++)
                {
                    UIFastTable.Row? row = privateList.get_row((uint)i);
                    if (row != null)
                    {
                        RowData data = new RowData(CHATID_SYSTEM);
                        row.data.CopyFrom(data);
                        data.release();
                    }
                }
                UITableState state = new();
                privateList.get_state(state);
                for (int column = 0; column < COLUMN_COUNT; column++)
                {
                    state.columns[column] = COLUMN_POSITIONS[column];
                }
                privateList.set_state(state);
            }

            DeviceTRC context = privateList!.get_context();
            upPip = context.create_image("interface\\intro\\images\\uppip.bmp");
            downPip = context.create_image("interface\\intro\\images\\DownPip.bmp");
            groupIcon = context.create_image("interface\\intro\\images\\GroupColor.bmp");
            systemIcon = context.create_image("interface\\intro\\images\\SystemColor.bmp");
            inactiveIcon = context.create_image("interface\\intro\\images\\InactiveColor.bmp");
            broadcastTitle = create_rich_text("BroadcastTitle", LIST_WIDTH, TITLE_HEIGHT,
                new Vector(LIST_X, TITLE_HEIGHT + BROADCAST_Y, 0.0f), false);
            broadcastTitle!.append(new RDLRefNode(broadcastTitleText));
            historyTitle = create_rich_text("HistoryTitle", LIST_WIDTH, TITLE_HEIGHT,
                new Vector(HISTORY_X, TITLE_HEIGHT + HISTORY_Y, 0.0f), false);
            historyTitle!.append(new RDLRefNode(historyTitleText));
            privateTitle = create_rich_text("PrivateTitle", LIST_WIDTH, TITLE_HEIGHT,
                new Vector(LIST_X, TITLE_HEIGHT + PRIVATE_Y, 0.0f), false);
            privateTitle!.append(new RDLRefNode(privateTitleText));
            if (groupMembers != null)
            {
                members = groupMembers;
            }
            refresh();
            size.set(@object);
            return true;
        }

        public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
        {
            bool fromList = arg1 == MsgArg.Of(broadcastList) ||
                arg1 == MsgArg.Of(privateList);
            switch (command)
            {
                case WIN_COMMAND_SHOW:
                    open();
                    return true;

                case WIN_COMMAND_HIDE:
                    if (parent != null)
                    {
                        Win3D_SetParent(this, null);
                    }
                    hide();
                    if (msgWindow != null)
                    {
                        if (msgWindowShown)
                        {
                            msgWindow.show();
                        }
                        else
                        {
                            msgWindow.hide();
                        }
                    }
                    return true;

                case TABLE_SELECTED:
                    if (fromList)
                    {
                        select(arg1.AsObject<UIScrollTable>());
                        return true;
                    }
                    break;

                case TABLE_CLICKED:
                    if (fromList)
                    {
                        if (arg1 == MsgArg.Of(privateList))
                        {
                            uint column = (uint)(arg2.Value & 0xFFFF);
                            if ((arg2.Value & 0xFFFF0000) == 0 && column < (uint)COLUMN_COUNT)
                            {
                                if (column == sortColumn)
                                {
                                    ascending[sortColumn] = !ascending[sortColumn];
                                }
                                else
                                {
                                    sortColumn = column;
                                }
                                refresh();
                            }
                        }
                        return true;
                    }
                    break;

                case TABLE_DOUBLECLICKED:
                    if (fromList)
                    {
                        return true;
                    }
                    break;
            }
            return base.handle_command(command, arg1, arg2);
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message == WIN_CLICKED && arg1 == MsgArg.Of(closeButton))
            {
                NeuroNet_CloseWindow();
                return 1;
            }
            return base.handle_message(message, arg1, arg2);
        }

        public override void update()
        {
            if (members != null && membersChanges != members.changes)
            {
                refresh();
                membersChanges = members.changes;
            }
            update_Own();
        }

        public void update_ranges()
        {
            int players = 0;
            int channels = 0;
            if (members != null)
            {
                foreach (ref var entry in members.members)
                {
                    if (entry.first == CHATID_CONSOLE)
                    {
                        continue;
                    }
                    if (entry.first.channel)
                    {
                        channels++;
                    }
                    else
                    {
                        players++;
                    }
                }
            }
            privateList!.set_range(players * 2, 1);
            broadcastList!.set_range(channels, 0);
        }
    }

    public partial class MsgWin
    {

        public override void update()
        {
            StdMap<uint, uint>? changed = Reputation.GetChangedAffiliationClientMap();
            if (changed != null)
            {
                for (var it = changed.begin(); it != changed.end(); ++it)
                {
                    uint faction = it.Value.second;
                    if (it.Value.first != clientID)
                    {
                        continue;
                    }
                    uint old = unchecked((uint)(-1));
                    Reputation.Vibe.GetAffiliation(Player_GetReputation(), ref old, false);
                    string name = "";
                    if (faction != unchecked((uint)(-1)))
                    {
                        if (LoadResourceString(Reputation.get_name(faction), ref name, 128) == 0)
                        {
                            name = "";
                        }
                        AddLogLine(Prefixes().newAffiliation, name);
                    }
                    if (old != unchecked((uint)(-1)))
                    {
                        if (LoadResourceString(Reputation.get_name(old), ref name, 128) == 0)
                        {
                            name = "";
                        }
                        AddLogLine(Prefixes().lostAffiliation, name);
                    }
                }
                changed.clear();
            }
            if (text != null)
            {
                if (chatLog != null && ChatTime() - chatLog.time > chatLog.maxAge)
                {
                    chatLog.rebuild_recent();
                }
                if (changes != text.changes)
                {
                    show_text();
                }
            }
            base.update();
        }

        public void show_text()
        {
            if (text != null)
            {
                clear();
                append(new RDLRefNode(text.list));
                changes = text.changes;
            }
        }
    }
}
