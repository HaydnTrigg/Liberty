using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public static class Chat
{
    public static void RemoveMember(uint player, bool announce)
    {
        ChatId id = new(player);
        if (s_groupMembers == null)
        {
            return;
        }
        RenderDisplayList? name = s_groupMembers.FindName(id);
        if (name == null)
        {
            return;
        }

        if (announce)
        {
            RenderDisplayList? line = NewLogLine();
            line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(Prefixes().DepartingPlayer)));
            AppendNodes(line, name);
            if (s_chatLog != null)
            {
                s_chatLog.Rebuild();
            }
        }

        s_groupMembers.Remove(id);
    }

    public static RenderDisplayList? GetMessageOfTheDay()
    {
        return MessageOfTheDay();
    }

    public static int GetMessageOfTheDayVersion()
    {
        return s_messageOfTheDayVersion;
    }

    public static void SetMessageOfTheDay(string? text)
    {
        RenderDisplayList messageOfTheDay = MessageOfTheDay();
        messageOfTheDay.Nodes.Clear();
        RichText.ReadText(text, (uint)text!.Length, messageOfTheDay, false);
        s_messageOfTheDayVersion++;
    }

    public static void Reset()
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }
        if (s_groupControl != null)
        {
            s_groupControl.Reset();
        }
        if (s_groupMembers != null)
        {
            s_groupMembers.RemovePlayers();
        }
        s_messageWindowShown = false;
        if (s_messageWindow != null)
        {
            s_messageWindow.Hide();
        }
        SetInputOpen(false);
        if (s_chatLog != null)
        {
            s_chatLog.Clear();
        }
        SetChatTarget(ChatId.System);
    }

    public static RenderDisplayList? GetMemberName(ChatId client)
    {
        return s_groupMembers != null ? s_groupMembers.FindName(client) : null;
    }

    public static void SetMessageWindowLayout(int layout)
    {
        if (s_messageWindow == null)
        {
            return;
        }
        switch (layout)
        {
            case 0:
                s_messageWindow.MoveTo(s_messagePositionDefault);
                s_messageWindow.SetSize(MessageWidthDefault, MessageHeightDefault);
                break;

            case 1:
                s_messageWindow.MoveTo(s_messagePositionTrading);
                s_messageWindow.SetSize(MessageWidthTrading, MessageHeightTrading);
                break;
        }
    }

    public static void AddTradeRequest(uint ship)
    {
        if (s_groupControl != null)
        {
            s_groupControl.AddTradeRequest(ship);
        }
    }

    public static void RemoveTradeRequest(uint ship)
    {
        NeuroNetGroupControl? control = s_groupControl;
        if (control == null)
        {
            return;
        }
        int index = control._requests.FindIndex(request => request.From(ship));
        if (index != -1)
        {
            control._requests.RemoveAt(index);
            control.ShowFirstRequest();
        }
    }

    public static void CreateMessageWindow()
    {
        if (s_messageWindow != null || s_chatLog == null)
        {
            return;
        }
        s_messageWindow = (MessageWindow?)WindowManager.CreateWindow("MsgWin", "MsgWin", null, null);
        if (s_messageWindow == null)
        {
            return;
        }
        s_messageWindow.MoveTo(s_messagePositionDefault);
        s_messageWindow.SetSize(MessageWidthDefault, MessageHeightDefault);
        s_messageWindow.SetText(s_chatLog._recentLines);
        s_messageWindow.Show();
        s_messageWindow.SetOutline(false);
        s_messageWindow.SetVerticalAlign(BaseRichTextWindow.AlignBottom);
        s_messageWindow.SetAutoScrollBar(false);
    }

    public static void DestroyMessageWindow()
    {
        if (s_messageWindow != null)
        {
            WindowManager.Destroy(s_messageWindow);
            s_messageWindow = null;
        }
    }

    public static RenderDisplayList GetSystemName(uint system)
    {
        return s_systemNames!.Get(system);
    }

    public static RenderDisplayList GetShipName(uint ship)
    {
        return s_shipNames!.Get(ship);
    }

    public static RenderDisplayList GetBaseName(uint @base)
    {
        return s_baseNames!.Get(@base);
    }

    public static void SendGroupMessage(GroupMessageType type, ChatId player)
    {
        if (ClientMain.ChatServer != null)
        {
            byte[] bytes = new GroupMessage { Type = type, Client = player.Id }.ToBytes();
            ClientMain.ChatServer.SubmitChat(new ChatId(Player.ClientId), (uint)bytes.Length, bytes, ChatId.GroupControl, -1);
        }
    }

    internal static RenderDisplayList? s_logFallbackLine;

    public static RenderDisplayList? NewLogLine()
    {
        s_logFallbackLine ??= new RenderDisplayList();
        if (s_chatLog != null)
        {
            return s_chatLog.NewLine();
        }
        return s_logFallbackLine;
    }

    public static void RebuildLog()
    {
        if (s_chatLog != null)
        {
            s_chatLog.Rebuild();
        }
    }

    public static void RegisterStyles()
    {
        foreach (ChatStyle style in s_chatStyles)
        {
            StyleCollection.SetStyle(style.Id, new TextRenderAttributes(style.Font, style.Color));
        }

        TextRenderAttributes attributes = new(0x00, 0);
        attributes.R = InterfaceColors.LightBlueAlpha.R;
        attributes.G = InterfaceColors.LightBlueAlpha.G;
        attributes.B = InterfaceColors.LightBlueAlpha.B;
        StyleCollection.SetStyle(RichTextStyle.Text, attributes);
        StyleCollection.SetStyle(RichTextStyle.Body, attributes);
        attributes.Flags = 0x28;
        StyleCollection.SetStyle(StyleTextLarge, attributes);
        attributes.Flags = 0x01;
        StyleCollection.SetStyle(RichTextStyle.Heading, attributes);
        attributes.Flags = 0x00;
        attributes.R = InterfaceColors.Yellow.R;
        attributes.G = InterfaceColors.Yellow.G;
        attributes.B = InterfaceColors.Yellow.B;
        StyleCollection.SetStyle(RichTextStyle.Highlight, attributes);

        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new TextAttributesNode(new TextRenderAttributes(0x08, 0xE0C387), 0xFFFFFFFF, 0)));
        list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        StyleCollection.SetStyle(RichTextStyle.CenteredHeading, list);
    }

    public static void Startup()
    {
        s_systemNames = new NameCache(TryGetSystemNameIds);
        s_shipNames = new NameCache(TryGetShipNameIds);
        s_baseNames = new NameCache(TryGetBaseNameIds);
        s_chatLog = new ChatLog(32, 32, 10000);
        ChatTarget() = ChatId.System;

        ChatPrefixes prefixes = Prefixes();
        ReadText(prefixes.NewPlayer, RichTextStyle.Notice, 0x60052, "DEBUG - New player:");
        ReadText(prefixes.DepartingPlayer, RichTextStyle.Notice, 0x60053, "DEBUG - Departing player:");
        ReadText(prefixes.NewAffiliation, RichTextStyle.Notice, 0x6004F, "DEBUG - New affiliation:");
        ReadText(prefixes.LostAffiliation, RichTextStyle.Notice, 0x60050, "DEBUG - Lost affiliation:");

        s_groupMembers = new GroupMembers();
        s_groupMembers.AddName(ChatId.System, 0x6003D);
        s_groupMembers.AddName(ChatId.Group, 0x60036);
        s_groupMembers.AddName(ChatId.Console, 0x60035);
        s_groupControl = (NeuroNetGroupControl?)WindowManager.CreateWindow("NN_GroupControl", "NN_GroupControl", null, null);
        if (s_groupControl != null)
        {
            s_groupControl.MoveTo(new Vector(0.0f, 0.0f, -1.0f));
            s_groupControl.Hide();
        }
    }

    public static void Shutdown()
    {
        if (s_groupControl != null)
        {
            WindowManager.Destroy(s_groupControl);
            s_groupControl = null;
        }
        if (s_messageWindow != null)
        {
            WindowManager.Destroy(s_messageWindow);
            s_messageWindow = null;
        }
        s_groupMembers = null;
        s_chatLog?.Delete();
        s_chatLog = null;
        s_systemNames = null;
        s_shipNames = null;
        s_baseNames = null;
    }

    public static void Send(RenderDisplayList line, ChatId recipient)
    {
        byte[] buffer = new byte[1024];
        uint written = 0;
        BinaryRdlWriter writer = new();
        if (writer.WriteBuffer(line, buffer, (uint)buffer.Length, ref written) && ClientMain.ChatServer != null)
        {
            ClientMain.ChatServer.SubmitChat(new ChatId(Player.ClientId), written, buffer, recipient, -1);
        }
    }

    public static void SendText(string? text, ChatId recipient)
    {
        RenderDisplayList line = new();
        line.Nodes.Add(new RdlEntry(new TextNode(text!, -1)));
        Send(line, recipient);
    }

    public static void Receive(ChatId from, global::System.ReadOnlySpan<byte> rdl, uint size)
    {
        if (from == ChatId.GroupControl)
        {
            if (s_groupControl != null)
            {
                s_groupControl.Receive(rdl, size);
            }
            return;
        }

        RenderDisplayList? line = NewLogLine();
        BinaryRdlReader reader = new();
        if (!reader.ReadBuffer(line!, rdl, size))
        {
            DropLogLine(line);
            GameLog.Notice("Failed to decode a chat message!");
            return;
        }
        if (s_chatLog != null)
        {
            s_chatLog.Rebuild();
        }
    }

    public static void ShowMessageWindow(bool show)
    {
        s_messageWindowShown = show;
        if (s_messageWindow != null)
        {
            if (show)
            {
                s_messageWindow.Show();
            }
            else
            {
                s_messageWindow.Hide();
            }
        }
    }

    public static void AddMember(string? name, uint player, bool announce)
    {
        if (s_groupMembers != null)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new TextNode(name!, -1)));
            s_groupMembers.Add(new ChatId(player), list);
        }
        if (announce)
        {
            RenderDisplayList? line = NewLogLine();
            line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(Prefixes().NewPlayer)));
            line.Nodes.Add(new RdlEntry(new TextNode(name!, -1)));
            if (s_chatLog != null)
            {
                s_chatLog.Rebuild();
            }
        }
    }

    public static void SetMemberGroupId(uint client, uint groupId)
    {
        if (s_groupMembers != null)
        {
            GroupMember? member = s_groupMembers.Find(new ChatId(client));
            if (member != null)
            {
                member.GroupId = (int)groupId;
                s_groupMembers.ChangeCount++;
            }
        }
    }

    public static void SetMemberRank(uint client, uint rank)
    {
        if (s_groupMembers != null)
        {
            GroupMember? member = s_groupMembers.Find(new ChatId(client));
            if (member != null)
            {
                member.Rank = (int)rank;
                s_groupMembers.ChangeCount++;
            }
        }
    }

    public static void SetMemberSystem(uint client, uint system)
    {
        if (s_groupMembers != null)
        {
            GroupMember? member = s_groupMembers.Find(new ChatId(client));
            if (member != null)
            {
                member.System = system;
                s_groupMembers.ChangeCount++;
            }
        }
    }

    internal const ushort StyleRequestPlayerName = 0xD5EC;
    internal const ushort StyleConsole = 0x73F7;
    internal const ushort StyleUniverse = 0xD681;
    internal const ushort StyleLocal = 0x1D9D;
    internal const ushort StylePlayer = 0x8283;
    internal const ushort StyleGroup = 0xBA28;
    internal const ushort StyleListValue = 0x5203;
    internal const ushort StyleSelectedValue = 0x3DBC;
    internal const ushort StyleColumn = 0x3DF7;
    internal const ushort StyleColumnSorted = 0xDA80;
    internal const ushort StyleWindowTitle = 0xFAA9;

    public class ChatStyle
    {
        public ushort Id;
        public byte Font;
        public uint Color;
    }

    internal static ChatStyle[] s_chatStyles = new ChatStyle[]
    {
        new() { Id = StyleRequestPlayerName, Font = 0x10, Color = 0xFFFFFF },
        new() { Id = StyleConsole, Font = 0x16, Color = 0x1DBF3B },
        new() { Id = StyleUniverse, Font = 0x00, Color = 0xFFFFFF },
        new() { Id = RichTextStyle.System, Font = 0x00, Color = 0xE0C387 },
        new() { Id = StyleLocal, Font = 0x00, Color = 0x1DBF3B },
        new() { Id = StylePlayer, Font = 0x02, Color = 0x1DBF3B },
        new() { Id = 0xE784, Font = 0x01, Color = 0xFFFFFF },
        new() { Id = RichTextStyle.Notice, Font = 0x01, Color = 0x1D1DBF },
        new() { Id = StyleGroup, Font = 0x00, Color = 0xFD7EFF },
        new() { Id = 0x66B7, Font = 0x01, Color = 0x52EAF5 },
        new() { Id = 0x2B34, Font = 0x06, Color = 0x52EAF5 },
        new() { Id = 0x66AC, Font = 0x00, Color = 0xFFFFFF },
        new() { Id = RichTextStyle.Button, Font = 0x08, Color = 0xE0C387 },
        new() { Id = RichTextStyle.Title, Font = 0x18, Color = 0xE0C387 },
        new() { Id = RichTextStyle.Subtitle, Font = 0x18, Color = 0xE0C387 },
        new() { Id = RichTextStyle.Column, Font = 0x08, Color = 0xE0C387 },
        new() { Id = RichTextStyle.ColumnSorted, Font = 0x08, Color = 0x52EAF5 },
        new() { Id = RichTextStyle.Row, Font = 0x00, Color = 0xE0C387 },
        new() { Id = RichTextStyle.RowSelected, Font = 0x00, Color = 0x52EAF5 },
        new() { Id = RichTextStyle.RowInactive, Font = 0x00, Color = 0xB6B6B6 },
        new() { Id = StyleListValue, Font = 0x08, Color = 0xE0C387 },
        new() { Id = StyleSelectedValue, Font = 0x08, Color = 0x52EAF5 },
        new() { Id = 0x867F, Font = 0x08, Color = 0xB6B6B6 }
    };
    internal const ushort StyleTextLarge = 0x686C;
    internal const uint IdsTipSystem = 0x1B76;
    internal const uint IdsTipLocal = 0x1B77;
    internal const uint IdsTipGroup = 0x1B78;
    internal const uint IdsTipConsole = 0x1B8C;
    internal const uint IdsTipPrivateList = 0x1B74;
    internal const uint IdsTipHistory = 0x1B7C;
    internal const uint IdsTipAccept = 0x1B80;
    internal const uint IdsTipDecline = 0x1B81;
    internal const uint IdsTipLeave = 0x1B82;
    internal const uint IdsTipRequest = 0x1B83;
    internal static readonly uint[] s_columnTitles = new uint[] { 0x6002E, 0x6002D, 0x6002F, 0x60030 };
    internal static readonly float[] s_columnPositions = new float[] { 0.0f, 0.086143f, 0.163329f, 0.234f };
    internal const int ColumnCount = 4;
    internal static readonly Vector s_messagePositionDefault = new(-0.51f, 0.25f, -1.0f);
    internal const float MessageWidthDefault = 1.0f;
    internal const float MessageHeightDefault = 0.39f;
    internal static readonly Vector s_messagePositionTrading = new(-0.275f, 0.045f, -1.0f);
    internal const float MessageWidthTrading = 0.56f;
    internal const float MessageHeightTrading = 0.39f;
    internal const float InputWidth = 0.46f;
    internal const float InputHeight = 0.065f;
    internal const float InputX = -0.23000000417232513f;
    internal const float InputY = -0.265f;
    internal const float HistoryX = -0.05f;
    internal const float HistoryY = 0.215f;
    internal const float HistoryWidth = 0.46f;
    internal const float HistoryHeight = 0.335f;
    internal const float TitleHeight = 0.03f;
    internal const float ListX = -0.45f;
    internal const float ListWidth = 0.35f;
    internal const float BroadcastY = 0.215f;
    internal const float BroadcastHeight = 0.05f;
    internal const float PrivateY = 0.11000000685453415f;
    internal const float PrivateHeight = 0.235f;
    internal const int BroadcastRows = 2;
    internal const int PrivateRows = 11;
    internal const float RequestX = -0.23f;
    internal const float RequestY = 0.2f;
    internal const float RequestWidth = 0.46f;
    internal const float RequestHeight = 0.15f;
    internal const float AttentionTitleHeight = 0.035f;
    internal static readonly Vector s_groupButtonSize = new(0.089f, 0.021f, 0.0f);
    internal static readonly Vector s_acceptPosition = new(-0.11f, -0.03f, 0.0f);
    internal static readonly Vector s_declinePosition = new(0.12f, -0.03f, 0.0f);
    internal static readonly Vector s_leavePosition = new(0.0f, -0.1f, 0.0f);
    internal static readonly Rgba s_colorUniverse = new(255, 255, 255, 255);
    internal static readonly Rgba s_colorGroup = new(255, 126, 253, 255);
    internal static readonly Rgba s_colorInputBackground = new(0, 0, 128, 176);
    internal static readonly string? s_chatTextureDirectory = "Interface\\NeuroNet\\Chat\\";
    internal const uint RequestTimeoutMilliseconds = 20000;

    internal static uint ChatTime()
    {
        return unchecked((uint)(Environment.TickCount64 / 1000 * 1000));
    }

    internal static void AppendNodes(RenderDisplayList list, RenderDisplayList other)
    {
        foreach (RdlEntry node in other.Nodes)
        {
            list.Nodes.Add(node.Clone());
        }
    }

    internal static void ReadText(RenderDisplayList list, ushort style, uint infocardIds, string? fallback)
    {
        if (style != 0)
        {
            list.Nodes.Add(new RdlEntry(new StyleNode(style)));
        }
        if (RichText.ReadInfocard(infocardIds, list))
        {
            RichText.RemoveLastParagraph(list);
        }
        else
        {
            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            list.Nodes.Add(new RdlEntry(new TextNode(fallback!, -1)));
        }
    }

    public class ChatLine
    {
        public void Reset()
        {
            Text.Nodes.Clear();
            Time = 0;
        }

        public RenderDisplayList Text = new();
        public uint Time = 0;

        protected virtual void Destruct()
        {
            Text.Delete();
        }

        public void Delete() => Destruct();
    }

    public class ChatText
    {
        public int ChangeCount = 0;
        public RenderDisplayList List = new();

        protected virtual void Destruct()
        {
            List.Delete();
        }

        public void Delete() => Destruct();
    }

    public class ChatLog
    {
        public ChatLog(int lineCount, int maxLines, uint maxAgeMilliseconds)
        {
            this.MaxAgeMilliseconds = maxAgeMilliseconds;
            this.MaxLines = maxLines;
            for (int lineIndex = 0; lineIndex < lineCount; lineIndex++)
            {
                _spare.Add(new ChatLine());
            }
        }

        public RenderDisplayList NewLine()
        {
            if (_spare.Count == 0)
            {
                DropOldest();
            }
            ChatLine line = _spare[0];
            line.Reset();
            line.Time = ChatTime();
            _spare.RemoveAt(0);
            _lines.Add(line);
            return line.Text;
        }

        public void Remove(RenderDisplayList? text)
        {
            int index = _lines.FindIndex(line => line.Text == text);
            if (index != -1)
            {
                ChatLine line = _lines[index];
                line.Reset();
                _lines.RemoveAt(index);
                _spare.Add(line);
            }
        }

        public void Rebuild()
        {
            RebuildWholeLog();
            RebuildRecent();
        }

        public void RebuildWholeLog()
        {
            _wholeLog.List.Nodes.Clear();
            foreach (ChatLine line in _lines)
            {
                _wholeLog.List.Nodes.Add(new RdlEntry(new RdlReferenceNode(line.Text)));
                _wholeLog.List.Nodes.Add(new RdlEntry(new ParagraphNode()));
            }
            _wholeLog.ChangeCount++;
        }

        public void RebuildRecent()
        {
            uint now = ChatTime();
            OldestRecentTime = now;
            int count = 0;
            int firstRecent = _lines.Count;
            for (; firstRecent > 0; firstRecent--)
            {
                ChatLine line = _lines[firstRecent - 1];
                if (now - line.Time > MaxAgeMilliseconds || count > MaxLines)
                {
                    break;
                }
                OldestRecentTime = line.Time;
                count++;
            }

            if (count > 0 || _recentLines.List.Nodes.Count != 0)
            {
                _recentLines.List.Nodes.Clear();
                _recentLines.ChangeCount++;
            }

            for (int lineIndex = firstRecent; lineIndex < _lines.Count; lineIndex++)
            {
                _recentLines.List.Nodes.Add(new RdlEntry(new RdlReferenceNode(_lines[lineIndex].Text)));
                _recentLines.List.Nodes.Add(new RdlEntry(new ParagraphNode()));
            }
        }

        public void Clear()
        {
            foreach (ChatLine line in _lines)
            {
                line.Reset();
            }
            _spare.AddRange(_lines);
            _lines.Clear();
            Rebuild();
        }

        internal ChatText _wholeLog = new();
        internal ChatText _recentLines = new();
        public uint OldestRecentTime = 0;
        public uint MaxAgeMilliseconds;
        public int MaxLines;

        private void DropOldest()
        {
            if (_lines.Count != 0)
            {
                ChatLine line = _lines[0];
                line.Reset();
                _lines.RemoveAt(0);
                _spare.Add(line);
                Rebuild();
            }
        }

        private List<ChatLine> _lines = [];
        private List<ChatLine> _spare = [];

        protected virtual void Destruct()
        {
            foreach (ChatLine line in _spare)
            {
                line.Delete();
            }
            foreach (ChatLine line in _lines)
            {
                line.Delete();
            }
            _recentLines.Delete();
            _wholeLog.Delete();
        }

        public void Delete() => Destruct();
    }

    public class ChatIdGreater
    {
        public bool Invoke(in ChatId left, in ChatId right)
        {
            return left.Value() > right.Value();
        }

        private static readonly ChatIdGreater s_instance = new();
        internal static readonly global::System.Collections.Generic.IComparer<ChatId> s_order =
            global::System.Collections.Generic.Comparer<ChatId>.Create((left, right) => s_instance.Invoke(left, right) ? -1 : s_instance.Invoke(right, left) ? 1 : 0);
    }

    public class ChatIdLess
    {
        public bool Invoke(in ChatId left, in ChatId right)
        {
            return left.Value() < right.Value();
        }

        private static readonly ChatIdLess s_instance = new();
        internal static readonly global::System.Collections.Generic.IComparer<ChatId> s_order =
            global::System.Collections.Generic.Comparer<ChatId>.Create((left, right) => s_instance.Invoke(left, right) ? -1 : s_instance.Invoke(right, left) ? 1 : 0);
    }

    public class GroupMember
    {
        public RenderDisplayList Name = new();
        public int GroupId = 0;
        public int Rank = 0;
        public uint System = 0;
    }

    public class GroupMembers
    {
        public void Add(in ChatId id, RenderDisplayList name)
        {
            if (!_members.TryGetValue(id, out GroupMember? found))
            {
                GroupMember member = new();
                _members[id] = member;
                member.Name.CopyFrom(name);
                ChangeCount++;
                GameLog.Notice("Channel add successful.");
            }
            else
            {
                GameLog.Notice("Channel add attempted on existing channel. Modifying instead.");
                GroupMember member = found;
                member.Name.CopyFrom(name);
                member.GroupId = 0;
                member.Rank = 0;
                member.System = 0;
                ChangeCount++;
            }
        }

        public void AddName(in ChatId id, uint idsName)
        {
            RenderDisplayList name = new();
            if (RichText.ReadInfocard(idsName, name))
            {
                Add(id, name);
            }
        }

        public void Remove(in ChatId id)
        {
            if (_members.Remove(id))
            {
                ChangeCount++;
            }
        }

        public void RemovePlayers()
        {
            foreach (ChatId id in _members.Keys.Where(id => !id.IsChannel && id != ChatId.Console).ToList())
            {
                _members.Remove(id);
            }
            ChangeCount++;
        }

        public bool Has(in ChatId id)
        {
            return _members.ContainsKey(id);
        }

        public RenderDisplayList? FindName(in ChatId id)
        {
            return _members.TryGetValue(id, out GroupMember? member) ? member.Name : null;
        }

        internal GroupMember? Find(in ChatId id)
        {
            return _members.TryGetValue(id, out GroupMember? member) ? member : null;
        }

        internal List<ChatId> Ids() => [.. _members.Keys];

        internal SortedDictionary<ChatId, GroupMember> _members = new(ChatIdGreater.s_order);
        public int ChangeCount = 0;
    }

    public class GroupRow
    {
        public ChatId Id = new();
        internal GroupMember? _member;
    }

    public class NameCache
    {
        public delegate bool Lookup(uint id, ref uint idsName);

        internal NameCache(NameCache.Lookup? lookup)
        {
            _lookup = lookup;
        }

        public RenderDisplayList Get(uint id)
        {
            if (!_names.TryGetValue(id, out RenderDisplayList? entry))
            {
                entry = new RenderDisplayList();
                _names[id] = entry;
                uint idsName = 0;
                if (!_lookup!(id, ref idsName) || !RichText.ReadInfocard(idsName, entry))
                {
                    entry.Nodes.Clear();
                    entry.Nodes.Add(new RdlEntry(new TextSpanNode("????", -1)));
                }
            }
            return entry;
        }

        private NameCache.Lookup? _lookup;
        private Dictionary<uint, RenderDisplayList> _names = [];
    }

    internal static bool TryGetSystemNameIds(uint id, ref uint idsName)
    {
        Universe.StarSystem? system = Universe.GetSystem(id);
        if (system == null)
        {
            return false;
        }
        idsName = system.GetName();
        return true;
    }

    internal static bool TryGetShipNameIds(uint id, ref uint idsName)
    {
        Archetype.Ship? ship = Archetype.GetShip(id);
        if (ship == null)
        {
            return false;
        }
        idsName = ship.IdsName;
        return true;
    }

    internal static bool TryGetBaseNameIds(uint id, ref uint idsName)
    {
        Universe.Base? @base = Universe.GetBase(id);
        if (@base == null)
        {
            return false;
        }
        idsName = @base.GetName();
        return true;
    }

    public class TradeRequest
    {
        public uint Time = 0;
        public ChatId Requester = new();
        public uint Ship = 0;

        public bool From(uint id)
        {
            return Ship != 0 && Ship == id;
        }

        public TradeRequest Clone()
        {
            TradeRequest copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(TradeRequest other)
        {
            Time = other.Time;
            Requester = other.Requester;
            Ship = other.Ship;
        }
    }

    public class ChatImage
    {
        protected virtual void Destruct()
        {
            if (Loaded)
            {
                RenderHost.Textures!.ReleaseTexture(Texture);
            }
            if (Library != -1)
            {
                ModelLoader.ReleaseTextureLibrary(Library);
            }
        }

        public void Delete() => Destruct();

        public void Load()
        {
            if (Library == -1)
            {
                string path = s_chatTextureDirectory + "chat.txm";
                Library = ModelLoader.LoadTextureLibrary(path);
            }
            uint nameCrc = global::Liberty.Engine.Components.DacomCrc.Compute(Encoding.Latin1.GetBytes(Name));
            if (RenderHost.Textures!.GetTextureIdByCrc(nameCrc, true, out uint found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                Texture = found;
                Loaded = true;
            }
        }

        public string? Name;
        public bool Loaded = false;
        public int Library = -1;
        public uint Texture = 0;
        public float RepeatWidth = 0.0f;
        public float RepeatHeight = 0.0f;

        public void Draw(in Transform transform, float width, float height)
        {
            if (RepeatWidth == 0.0f || RepeatHeight == 0.0f || !Loaded)
            {
                return;
            }

            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.FlatBlend);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
            RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
            RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
            global::Liberty.Graphics.Textures.TextureFrame frame;
            if (RenderHost.Textures!.GetFrame(Texture, 0, out frame) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                RenderHost.Pipeline.SetTexture(0, frame.Texture);
            }
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, transform);

            PrimitiveBuilder<PipelineVertex> builder = new(RenderHost.Pipeline);
            builder.Color4ub(s_colorInputBackground.R, s_colorInputBackground.G, s_colorInputBackground.B,
                s_colorInputBackground.A);
            builder.Begin(PrimitiveMode.Quads);
            builder.TexCoord2f(0.0f, height / RepeatHeight);
            builder.Vertex2f(0.0f, 0.0f);
            builder.TexCoord2f(width / RepeatWidth, height / RepeatHeight);
            builder.Vertex2f(width, 0.0f);
            builder.TexCoord2f(width / RepeatWidth, 0.0f);
            builder.Vertex2f(width, -height);
            builder.TexCoord2f(0.0f, 0.0f);
            builder.Vertex2f(0.0f, -height);
            builder.End();
            builder.Delete();
        }
    }

    internal static ChatLog? s_chatLog;
    internal static NameCache? s_systemNames;
    internal static NameCache? s_shipNames;
    internal static NameCache? s_baseNames;
    internal static GroupMembers? s_groupMembers;
    internal static MessageWindow? s_messageWindow;
    internal static NeuroNetGroupControl? s_groupControl;
    internal static bool s_messageWindowShown = false;
    internal static int s_messageOfTheDayVersion = 0;
    internal static ChatId s_chatTarget;

    internal static ref ChatId ChatTarget()
    {
        return ref s_chatTarget;
    }

    internal static RenderDisplayList? s_messageOfTheDay;

    internal static RenderDisplayList MessageOfTheDay()
    {
        s_messageOfTheDay ??= new RenderDisplayList();
        return s_messageOfTheDay;
    }

    public class ChatPrefixes
    {
        public RenderDisplayList NewPlayer = new();
        public RenderDisplayList DepartingPlayer = new();
        public RenderDisplayList NewAffiliation = new();
        public RenderDisplayList LostAffiliation = new();
    }

    internal static ChatPrefixes? s_prefixes;

    internal static ChatPrefixes Prefixes()
    {
        s_prefixes ??= new ChatPrefixes();
        return s_prefixes;
    }

    internal static bool GroupHasPlayers()
    {
        return s_groupControl != null && s_groupControl.GroupPlayers.Count != 0;
    }

    internal static void DropLogLine(RenderDisplayList? line)
    {
        if (s_chatLog != null)
        {
            s_chatLog.Remove(line);
        }
    }

    internal static void SetInputOpen(bool open)
    {
        ChatTextInputDisplay? input = (ChatTextInputDisplay?)WindowManager.Find("CTID");
        if (open)
        {
            if (input == null)
            {
                input = (ChatTextInputDisplay?)WindowManager.CreateWindow("CTID", "ChatTextInputDisplay", null, null);
                if (input == null)
                {
                    return;
                }
                input.MoveTo(new Vector(InputX, InputY, -1.0f));
            }
            input.SetTarget(ChatTarget());
            input.Focus();
            input.SetMaxLength(80);
            input.SetWrap(true);
            input.SetFollowEnd(true);
        }
        else if (input != null)
        {
            input.ClearText();
            input.Unfocus(true);
        }
    }

    internal static void SetChatTarget(in ChatId id)
    {
        ChatTarget() = id;
        ChatTextInputDisplay? input = (ChatTextInputDisplay?)WindowManager.Find("CTID");
        if (input != null)
        {
            input.SetTarget(id);
            input.Rebuild();
        }
    }

    internal static void AddLogLine(RenderDisplayList prefix, string? text)
    {
        RenderDisplayList? line = NewLogLine();
        line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(prefix)));
        line.Nodes.Add(new RdlEntry(new TextNode(text!, -1)));
        if (s_chatLog != null)
        {
            s_chatLog.Rebuild();
        }
    }

    public class ChatHandler : Event.IHandler
    {
        public ChatHandler()
        {
            ((Event.IHandler)this).Add(UserCommand.Chat);
        }

        public virtual bool Handle(int @event)
        {
            if (@event == UserCommand.Chat && !GameMode.IsSinglePlayer() && s_messageWindowShown)
            {
                SetInputOpen(true);
                return true;
            }
            return false;
        }
    }

    internal static int CompareName(object? left, object? right)
    {
        return Game.Common.RichTextLayout.CompareText(((GroupRow)left!)._member!.Name,
            ((GroupRow)right!)._member!.Name, false);
    }

    internal static int CompareGroupId(object? left, object? right)
    {
        return ((GroupRow)left!)._member!.GroupId - ((GroupRow)right!)._member!.GroupId;
    }

    internal static int CompareRank(object? left, object? right)
    {
        return ((GroupRow)left!)._member!.Rank - ((GroupRow)right!)._member!.Rank;
    }

    internal static int CompareSystem(object? left, object? right)
    {
        return Game.Common.RichTextLayout.CompareText(s_systemNames!.Get(((GroupRow)left!)._member!.System),
            s_systemNames.Get(((GroupRow)right!)._member!.System), false);
    }

    internal static int CompareNameDescending(object? left, object? right)
    {
        return -CompareName(left, right);
    }

    internal static int CompareGroupIdDescending(object? left, object? right)
    {
        return CompareGroupId(right, left);
    }

    internal static int CompareRankDescending(object? left, object? right)
    {
        return CompareRank(right, left);
    }

    internal static int CompareSystemDescending(object? left, object? right)
    {
        return -CompareSystem(left, right);
    }

    public delegate int Comparer(object? left, object? right);

    internal static Comparer?[] s_ascendingComparers = new Comparer?[] { CompareName, CompareGroupId, CompareRank, CompareSystem };
    internal static Comparer?[] s_descendingComparers = new Comparer?[] { CompareNameDescending, CompareGroupIdDescending,
        CompareRankDescending, CompareSystemDescending };

    internal static void BroadcastScrolled(object? context, int firstRow, int count)
    {
        if (context != null)
        {
            ((ChatControl)context).FillBroadcast(firstRow, count);
        }
    }

    internal static void PrivateScrolled(object? context, int firstRow, int count)
    {
        if (context != null)
        {
            ((ChatControl)context).FillPrivate(firstRow, count);
        }
    }
}
