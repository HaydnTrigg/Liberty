using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;
using Liberty.Platform;

namespace Liberty.Client.Screens;

public class ChatControl : WindowControl
{
    public class RowData : UIFastTable.CountedRowData
    {
        public RowData(in ChatId id)
        {
            this.Id = id;
        }

        internal static ChatControl.RowData? Get(UIFastTable.Row row)
        {
            return (ChatControl.RowData?)row.Data.Target;
        }

        internal static ChatControl.RowData Require(UIFastTable.Row row)
        {
            return Get(row) ?? throw new InvalidOperationException("The row has no chat data.");
        }

        public ChatId Id = new();
    }

    public int MembersChanges;
    public RenderDisplayList HistoryTitleText = new();
    public RenderDisplayList BroadcastTitleText = new();
    public RenderDisplayList PrivateTitleText = new();
    public RenderDisplayList NoneText = new();
    public RenderDisplayList[] ColumnTitles = Arrays.New<RenderDisplayList>(4);
    public TextRenderContext.Image? GroupIcon;
    public TextRenderContext.Image? SystemIcon;
    public TextRenderContext.Image? InactiveIcon;
    public TextRenderContext.Image? UpPip;
    public TextRenderContext.Image? DownPip;
    public uint SortColumn;
    public bool[] Ascending = new bool[4];
    internal Chat.GroupMembers? _members;
    internal MessageWindow? _history;
    public RichTextWindow? HistoryTitle;
    public RichTextWindow? BroadcastTitle;
    private UIScrollTable? _broadcastList;
    private UIScrollTable? _privateList;
    public ButtonControl? CloseButton;

    private MessageWindow History => _history ?? throw new InvalidOperationException("The chat window has no history.");

    public RichTextWindow PrivateTitle { get => field ?? throw new InvalidOperationException("The chat window has no private title."); private set; }

    public UIScrollTable BroadcastList => _broadcastList ?? throw new InvalidOperationException("The chat window has no broadcast list.");

    public UIScrollTable PrivateList => _privateList ?? throw new InvalidOperationException("The chat window has no private list.");

    public ChatControl()
    {
        MembersChanges = 0;
        GroupIcon = null;
        SystemIcon = null;
        InactiveIcon = null;
        UpPip = null;
        DownPip = null;
        SortColumn = Chat.GroupColumn;
        _members = null;
        _history = null;
        HistoryTitle = null;
        BroadcastTitle = null;
        _broadcastList = null;
        _privateList = null;
        CloseButton = null;
    }

    protected override void Destruct()
    {
        for (int column = ColumnTitles.Length - 1; column >= 0; column--)
        {
            ColumnTitles[column].Delete();
        }
        NoneText.Delete();
        PrivateTitleText.Delete();
        BroadcastTitleText.Delete();
        HistoryTitleText.Delete();
        base.Destruct();
    }

    public void Refresh()
    {
        UpdateRanges();
        FillPrivate(PrivateList.GetFirstRow(), (int)PrivateList.GetRowCount());
        FillBroadcast(BroadcastList.GetFirstRow(), (int)BroadcastList.GetRowCount());
    }

    public void Open()
    {
        if (Parent != null)
        {
            MoveTo(Parent.Transform.Translation);
        }
        Refresh();
        Show();
        History.Update();
        History.Layout();
        History.ScrollToEnd();
        if (Chat.s_messageWindow != null)
        {
            Chat.s_messageWindow.Hide();
        }
    }

    public void Select(UIScrollTable table)
    {
        ChatId id = ChatId.System;
        uint row = 0;
        if (table.GetSelection(ref row))
        {
            RowData? rowData = RowData.Get(table.RequireRow(row));
            if (rowData != null)
            {
                id = rowData.Id;
            }
        }
        if (id != Chat.ChatTarget())
        {
            Chat.SetChatTarget(id);
            Refresh();
        }
    }

    public void FillBroadcast(int firstRow, int count)
    {
        if (_members == null)
        {
            return;
        }
        ChatId current = Chat.ChatTarget();
        List<Chat.GroupRow> rows = [];
        foreach (KeyValuePair<ChatId, Chat.GroupMember> entry in _members._members)
        {
            if (entry.Key.IsChannel)
            {
                rows.Add(new Chat.GroupRow { Id = entry.Key, Member = entry.Value });
            }
        }
        int channelCount = rows.Count;

        BroadcastList.ClearSelection();
        int rowIndex = 0;
        for (; firstRow + rowIndex < channelCount && rowIndex < count; rowIndex++)
        {
            Chat.GroupRow entry = rows[firstRow + rowIndex];
            RenderDisplayList? cell = null;
            if (!BroadcastList.GetCell((uint)rowIndex, 0, ref cell))
            {
                continue;
            }
            bool enabled = true;
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Left)));
            if (entry.Id == current)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.RowSelected)));
            }
            else
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Private)));
                if (entry.Id == ChatId.System)
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.System)));
                }
                else if (entry.Id == ChatId.Local)
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Local)));
                }
                else if (entry.Id == ChatId.Group)
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.System)));
                    if (Chat.s_groupControl != null)
                    {
                        enabled = Chat.s_groupControl.GroupPlayers.Count != 0;
                    }
                }
                else if (entry.Id == ChatId.Console)
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Console)));
                }
                else if (entry.Id == ChatId.Universe)
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Universe)));
                }
                else
                {
                    cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Private)));
                }
            }

            StringId tip = StringId.None;
            if (entry.Id == ChatId.System)
            {
                tip = Chat.IdsTipSystem;
            }
            else if (entry.Id == ChatId.Local)
            {
                tip = Chat.IdsTipLocal;
            }
            else if (entry.Id == ChatId.Group)
            {
                tip = Chat.IdsTipGroup;
            }
            else if (entry.Id == ChatId.Console)
            {
                tip = Chat.IdsTipConsole;
            }
            ToolTipInfo? rowTip = BroadcastList.GetRowTip((uint)rowIndex);
            if (rowTip != null)
            {
                rowTip.TextId = tip;
            }

            if (!enabled)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.RowInactive)));
            }
            cell.Nodes.Add(new RdlEntry(new TextNode("  ", -1)));
            if (enabled)
            {
                if (entry.Id == ChatId.System)
                {
                    cell.Nodes.Add(new RdlEntry(new ImageNode(SystemIcon)));
                }
                else if (entry.Id == ChatId.Group)
                {
                    cell.Nodes.Add(new RdlEntry(new ImageNode(GroupIcon)));
                }
            }
            else
            {
                cell.Nodes.Add(new RdlEntry(new ImageNode(InactiveIcon)));
            }
            cell.Nodes.Add(new RdlEntry(new TextNode("  ", -1)));
            Chat.AppendNodes(cell, entry.Member.Name);

            UIFastTable.Row row = BroadcastList.RequireRow((uint)rowIndex);
            row.Highlight = enabled;
            row.Selectable = enabled;
            row.Line = true;
            RowData.Require(row).Id = entry.Id;
            if (entry.Id == current)
            {
                BroadcastList.Select((uint)rowIndex);
            }
            BroadcastList.UpdateCell((uint)rowIndex, 0);
        }
        for (; rowIndex < count; rowIndex++)
        {
            BroadcastList.ClearCell((uint)rowIndex, 0);
            UIFastTable.Row row = BroadcastList.RequireRow((uint)rowIndex);
            row.Highlight = false;
            row.Selectable = false;
            row.Line = false;
        }
    }

    internal void FillPlayer(uint row, Chat.GroupRow player, bool otherPlayer)
    {
        bool current = player.Id == Chat.ChatTarget();
        RenderDisplayList? cell = null;
        if (PrivateList.GetCell(row, Chat.PlayerColumn, ref cell))
        {
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Left)));
            cell.Nodes.Add(new RdlEntry(new StyleNode(current ? TextStyle.RowSelected : TextStyle.Row)));
            if (!otherPlayer)
            {
                cell.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.RowInactive)));
            }
            Chat.AppendNodes(cell, player.Member.Name);
            PrivateList.SetCellSpan(row, Chat.PlayerColumn, true);
            PrivateList.UpdateCell(row, Chat.PlayerColumn);
        }
        for (int column = 1; column < Chat.ColumnCount; column++)
        {
            if (PrivateList.GetCell(row, (uint)column, ref cell))
            {
                cell.Nodes.Clear();
            }
        }
        UIFastTable.Row first = PrivateList.RequireRow(row);
        first.Highlight = otherPlayer;
        first.Selectable = otherPlayer;
        first.Line = true;
        first.Group = (int)row;
        RowData.Require(first).Id = player.Id;
        if (current)
        {
            PrivateList.Select(row);
        }

        row++;
        UIFastTable.Row? second = PrivateList.GetRow(row);
        if (second == null)
        {
            return;
        }
        TextStyle valueStyle = current ? TextStyle.SelectedValue : TextStyle.ListValue;
        string text;
        if (PrivateList.GetCell(row, Chat.GroupColumn, ref cell))
        {
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            cell.Nodes.Add(new RdlEntry(new StyleNode(valueStyle)));
            if (player.Member.GroupId != 0)
            {
                text = $"{(uint)player.Member.GroupId}";
                cell.Nodes.Add(new RdlEntry(new TextNode(text, -1)));
            }
            else
            {
                cell.Nodes.Add(new RdlEntry(new RdlReferenceNode(NoneText)));
            }
            PrivateList.SetCellSpan(row, Chat.GroupColumn, false);
            PrivateList.UpdateCell(row, Chat.GroupColumn);
        }
        if (PrivateList.GetCell(row, Chat.RankColumn, ref cell))
        {
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            cell.Nodes.Add(new RdlEntry(new StyleNode(valueStyle)));
            text = $"{(uint)player.Member.Rank}";
            cell.Nodes.Add(new RdlEntry(new TextNode(text, -1)));
            PrivateList.SetCellSpan(row, Chat.RankColumn, false);
            PrivateList.UpdateCell(row, Chat.RankColumn);
        }
        if (PrivateList.GetCell(row, Chat.SystemColumn, ref cell))
        {
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            cell.Nodes.Add(new RdlEntry(new StyleNode(valueStyle)));
            if (Chat.s_systemNames != null)
            {
                cell.Nodes.Add(new RdlEntry(new RdlReferenceNode(Chat.s_systemNames.Get(player.Member.System))));
            }
            PrivateList.SetCellSpan(row, Chat.SystemColumn, false);
            PrivateList.UpdateCell(row, Chat.SystemColumn);
        }
        second.Highlight = otherPlayer;
        second.Selectable = otherPlayer;
        second.Line = false;
        second.Group = (int)(row - 1);
        RowData.Require(second).Id = player.Id;
    }

    public void FillPrivate(int firstRow, int count)
    {
        if (_members == null)
        {
            return;
        }
        ChatId self = new(Player.ClientId);
        bool IsPlayer(in ChatId id)
        {
            return !id.IsChannel && id != ChatId.Console;
        }
        bool IsInGroup(in ChatId id)
        {
            return id != self && Chat.s_groupControl != null && Chat.s_groupControl.GroupPlayers.Contains(id);
        }

        int selfRows = _members.Has(self) ? 1 : 0;
        Chat.GroupRow[] rows = new Chat.GroupRow[_members._members.Count];
        for (int groupRowIndex = 0; groupRowIndex < rows.Length; groupRowIndex++)
        {
            rows[groupRowIndex] = new Chat.GroupRow();
        }
        int groupedPlayerCount = 0;
        foreach (KeyValuePair<ChatId, Chat.GroupMember> entry in _members._members)
        {
            if (IsPlayer(entry.Key) && IsInGroup(entry.Key))
            {
                groupedPlayerCount++;
            }
        }
        int total = 0;
        int groupCount = 0;
        int otherCount = 0;
        foreach (KeyValuePair<ChatId, Chat.GroupMember> entry in _members._members)
        {
            ChatId id = entry.Key;
            if (!IsPlayer(id))
            {
                continue;
            }
            Chat.GroupRow playerRow;
            if (id == self)
            {
                playerRow = rows[0];
                total++;
            }
            else if (IsInGroup(id))
            {
                playerRow = rows[selfRows + groupCount++];
            }
            else
            {
                playerRow = rows[groupedPlayerCount + selfRows + otherCount++];
            }
            playerRow.Id = id;
            playerRow.Member = entry.Value;
        }
        total += otherCount + groupCount;

        Func<Chat.GroupRow, Chat.GroupRow, int> comparer = Ascending[SortColumn] ? Chat.s_ascendingComparers[SortColumn]
            : Chat.s_descendingComparers[SortColumn];
        CRuntimeSort.QuickSort<Chat.GroupRow>(rows.AsSpan(selfRows, groupCount), comparer);
        CRuntimeSort.QuickSort<Chat.GroupRow>(rows.AsSpan(groupCount + selfRows, otherCount), comparer);

        for (int column = 0; column < Chat.ColumnCount; column++)
        {
            RenderDisplayList? cell = null;
            if (!PrivateList.GetCell(0, (uint)column, ref cell))
            {
                continue;
            }
            cell.Nodes.Clear();
            cell.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            bool sorted = column == (int)SortColumn;
            cell.Nodes.Add(new RdlEntry(new StyleNode(sorted ? TextStyle.SmallHeaderActive : TextStyle.SmallHeader)));
            cell.Nodes.Add(new RdlEntry(new RdlReferenceNode(ColumnTitles[column])));
            if (sorted)
            {
                cell.Nodes.Add(new RdlEntry(new ImageNode(Ascending[column] ? DownPip : UpPip)));
            }
        }
        UIFastTable.Row header = PrivateList.RequireRow(0);
        header.Highlight = false;
        header.Selectable = false;
        PrivateList.ClearSelection();

        uint row = 1;
        for (int playerIndex = (int)((uint)firstRow >> 1); playerIndex < total; playerIndex++, row += 2)
        {
            if (row >= PrivateList.GetRowCount())
            {
                break;
            }
            FillPlayer(row, rows[playerIndex], rows[playerIndex].Id != self);
        }
        bool first = true;
        for (; row < (uint)count; row++)
        {
            for (int column = 0; column < Chat.ColumnCount; column++)
            {
                PrivateList.ClearCell(row, (uint)column);
            }
            UIFastTable.Row tableRow = PrivateList.RequireRow(row);
            tableRow.Highlight = false;
            tableRow.Selectable = false;
            tableRow.Line = first;
            first = false;
        }

        PrivateTitle.Clear();
        PrivateTitle.Append(new RdlReferenceNode(PrivateTitleText));
        string text = $" ({total})";
        PrivateTitle.Append(new TextNode(text, -1));
    }

    public override void OnClose()
    {
        GdiTextContext context = PrivateList.GetContext();
        context.DestroyImage(UpPip);
        context.DestroyImage(DownPip);
        context.DestroyImage(GroupIcon);
        context.DestroyImage(SystemIcon);
        context.DestroyImage(InactiveIcon);
        base.OnClose();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, null))
        {
            return false;
        }
        Offset = new Vector(0.0f, 0.056f, 0.0f);
        SetModel("Interface\\NeuroNet\\Chat\\CHAT_background.cmp", null);
        Chat.ReadText(BroadcastTitleText, TextStyle.WindowTitle, IdsBroadcastTitle, "DEBUG - Broadcast Channels");
        Chat.ReadText(HistoryTitleText, TextStyle.WindowTitle, IdsHistoryTitle, "DEBUG - Chat History");
        Chat.ReadText(PrivateTitleText, TextStyle.WindowTitle, IdsPrivateTitle, "DEBUG - Private Channels");
        Chat.ReadText(NoneText, TextStyle.None, IdsNone, "DEBUG - None");
        for (int columnIndex = 0; columnIndex < Chat.ColumnCount; columnIndex++)
        {
            if (RichText.ReadInfocard(Chat.s_columnTitles[columnIndex], ColumnTitles[columnIndex]))
            {
                RichText.RemoveLastParagraph(ColumnTitles[columnIndex]);
            }
        }

        _history = (MessageWindow?)WindowManager.CreateWindow("HistoryDisplay", "MsgWin", this, null);
        if (_history != null)
        {
            _history.SetPosition(new Vector(Chat.HistoryX, Chat.HistoryY, 0.0f));
            _history.SetSize(Chat.HistoryWidth, Chat.HistoryHeight);
            _history.SetAutoScrollBar(true);
            _history.SetText(Chat.s_chatLog != null ? Chat.s_chatLog._wholeLog : null);
            _history.SetOutlineColor(InterfaceColors.LightBlueAlpha);
            _history.SetOutline(false);
            _history.SetFollowEnd(true);
            _history.Tip.TextId = Chat.IdsTipHistory;
            _history.SetHasTip(true);
        }
        CloseButton = CreateButtonControl("BtnCCClose", "Interface\\NeuroNet\\Inventory\\X.3db", null,
            "ui_select_item", null, new Vector(0.44f, 0.23f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);

        UIFastTable.Create create = new();
        create.Width = Chat.ListWidth;
        create.Height = Chat.BroadcastHeight;
        create.Rows = (uint)Chat.BroadcastRows;
        create.Columns = 1;
        _broadcastList = (UIScrollTable?)WindowManager.CreateWindow("BroadcastList", "UIScrollTable", this,
            create);
        if (_broadcastList != null)
        {
            BroadcastList.SetPosition(new Vector(Chat.ListX, Chat.BroadcastY, 0.0f));
            BroadcastList.SetLineColor(InterfaceColors.LightBlueAlpha);
            BroadcastList.SetResizable(false);
            BroadcastList.SetSingleLine(true);
            BroadcastList.SetBorder(false, false, false, true);
            BroadcastList.SetSelectionBar(false);
            BroadcastList.SetTipMode(TableToolTipMode.Row);
            BroadcastList.SetHasTip(true);
            BroadcastList.SetScrollDistance(BroadcastList.GetMargin() * 4.0f);
            BroadcastList.SetCallback(FillBroadcast);
            for (int rowIndex = 0; rowIndex < Chat.BroadcastRows; rowIndex++)
            {
                UIFastTable.Row? row = BroadcastList.GetRow((uint)rowIndex);
                if (row != null)
                {
                    RowData rowData = new RowData(ChatId.System);
                    row.Data.CopyFrom(rowData);
                    rowData.Release();
                }
            }
        }
        create.Width = Chat.ListWidth;
        create.Height = Chat.PrivateHeight;
        create.Rows = (uint)Chat.PrivateRows;
        create.Columns = (uint)Chat.ColumnCount;
        _privateList = (UIScrollTable?)WindowManager.CreateWindow("PrivateList", "UIScrollTable", this,
            create);
        if (_privateList != null)
        {
            PrivateList.SetPosition(new Vector(Chat.ListX, Chat.PrivateY, 0.0f));
            PrivateList.SetLineColor(InterfaceColors.LightBlueAlpha);
            PrivateList.SetResizable(false);
            PrivateList.SetSingleLine(true);
            PrivateList.SetColumnLines(false);
            PrivateList.SetBorder(false, false, false, true);
            PrivateList.SetSelectionBar(false);
            PrivateList.SetMargins(2, 0);
            PrivateList.SetTipMode(TableToolTipMode.Table);
            PrivateList.Tip.TextId = Chat.IdsTipPrivateList;
            PrivateList.SetHasTip(true);
            PrivateList.SetScrollDistance(PrivateList.GetMargin() * 4.0f);
            PrivateList.SetCallback(FillPrivate);
            for (int rowIndex = 0; rowIndex < Chat.PrivateRows; rowIndex++)
            {
                UIFastTable.Row? row = PrivateList.GetRow((uint)rowIndex);
                if (row != null)
                {
                    RowData rowData = new RowData(ChatId.System);
                    row.Data.CopyFrom(rowData);
                    rowData.Release();
                }
            }
            UITableState state = new();
            PrivateList.GetState(state);
            for (int column = 0; column < Chat.ColumnCount; column++)
            {
                state.Columns[column] = Chat.s_columnPositions[column];
            }
            PrivateList.SetState(state);
        }

        GdiTextContext context = PrivateList.GetContext();
        UpPip = context.CreateImage("interface\\intro\\images\\uppip.bmp");
        DownPip = context.CreateImage("interface\\intro\\images\\DownPip.bmp");
        GroupIcon = context.CreateImage("interface\\intro\\images\\GroupColor.bmp");
        SystemIcon = context.CreateImage("interface\\intro\\images\\SystemColor.bmp");
        InactiveIcon = context.CreateImage("interface\\intro\\images\\InactiveColor.bmp");
        BroadcastTitle = CreateRichText("BroadcastTitle", Chat.ListWidth, Chat.TitleHeight,
            new Vector(Chat.ListX, Chat.TitleHeight + Chat.BroadcastY, 0.0f), false);
        BroadcastTitle.Append(new RdlReferenceNode(BroadcastTitleText));
        HistoryTitle = CreateRichText("HistoryTitle", Chat.ListWidth, Chat.TitleHeight,
            new Vector(Chat.HistoryX, Chat.TitleHeight + Chat.HistoryY, 0.0f), false);
        HistoryTitle.Append(new RdlReferenceNode(HistoryTitleText));
        PrivateTitle = CreateRichText("PrivateTitle", Chat.ListWidth, Chat.TitleHeight,
            new Vector(Chat.ListX, Chat.TitleHeight + Chat.PrivateY, 0.0f), false);
        PrivateTitle.Append(new RdlReferenceNode(PrivateTitleText));
        if (Chat.s_groupMembers != null)
        {
            _members = Chat.s_groupMembers;
        }
        Refresh();
        Size.Set(Object);
        return true;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        bool fromList = sender == _broadcastList ||
            sender == _privateList;
        switch (command)
        {
            case WindowCommand.Show:
                Open();
                return true;

            case WindowCommand.Hide:
                if (Parent != null)
                {
                    WindowManager.SetParent(this, null);
                }
                Hide();
                if (Chat.s_messageWindow != null)
                {
                    if (Chat.s_messageWindowShown)
                    {
                        Chat.s_messageWindow.Show();
                    }
                    else
                    {
                        Chat.s_messageWindow.Hide();
                    }
                }
                return true;

            case WindowCommand.TableSelected:
                if (fromList && sender is UIScrollTable table)
                {
                    Select(table);
                    return true;
                }
                break;

            case WindowCommand.ItemClicked:
                if (fromList)
                {
                    if (sender == _privateList)
                    {
                        uint column = (uint)(value & 0xFFFF);
                        if ((value & 0xFFFF0000) == 0 && column < (uint)Chat.ColumnCount)
                        {
                            if (column == SortColumn)
                            {
                                Ascending[SortColumn] = !Ascending[SortColumn];
                            }
                            else
                            {
                                SortColumn = column;
                            }
                            Refresh();
                        }
                    }
                    return true;
                }
                break;

            case WindowCommand.ItemDoubleClicked:
                if (fromList)
                {
                    return true;
                }
                break;
        }
        return base.HandleCommand(command, sender, value);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked && sender == CloseButton)
        {
            NeuroNet.CloseWindow();
            return true;
        }
        return base.HandleMessage(message, sender, value);
    }

    public override void Update()
    {
        if (_members != null && MembersChanges != _members.ChangeCount)
        {
            Refresh();
            MembersChanges = _members.ChangeCount;
        }
        UpdateOwn();
    }

    public void UpdateRanges()
    {
        int playerCount = 0;
        int channelCount = 0;
        if (_members != null)
        {
            foreach (KeyValuePair<ChatId, Chat.GroupMember> entry in _members._members)
            {
                if (entry.Key == ChatId.Console)
                {
                    continue;
                }
                if (entry.Key.IsChannel)
                {
                    channelCount++;
                }
                else
                {
                    playerCount++;
                }
            }
        }
        PrivateList.SetRange(playerCount * 2, 1);
        BroadcastList.SetRange(channelCount, 0);
    }

    internal const StringId IdsBroadcastTitle = (StringId)0x6002C;
    internal const StringId IdsHistoryTitle = (StringId)0x60032;
    internal const StringId IdsPrivateTitle = (StringId)0x60033;
    internal const StringId IdsNone = (StringId)0x60054;
}
