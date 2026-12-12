using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Files.Text;

namespace Liberty.Client.Interface;

public class PageServerSelect : UIPage.MasterWindow
{
    public class ServerRowData : UIFastTable.CountedRowData
    {
        public ServerRowData(ServerInfo server)
        {
            this.Server = server.Clone();
        }

        public ServerInfo Server = new();
    }

    public const int ColumnName = 0;

    public const int ColumnAddress = 1;

    public const int ColumnLogin = 2;

    public const int ColumnPing = 3;

    public const int ColumnPlayers = 4;

    public const int ColumnVersion = 5;

    public const int ColumnLan = 6;

    public const int ColumnMarks = 7;

    public const int ColumnCount = 8;

    public const uint NoServer = 0xFFFFFFFF;

    public PageServerSelect() : base(null)
    {
        Description = Loader.GetPage();
        NextState = Intro.None;
        First = 0;
        SortColumn = ColumnLogin;
        Selected = NoServer;
        for (int column = 0; column < ColumnCount; column++)
        {
            Ascending[column] = true;
        }
        Version = null;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        if (Table.Window != null)
        {
            Table.Window.GetState(TableState);
            Intro.SaveTableState(TableState, "ServerTable");
            foreach (TextRenderContext.Image? image in new TextRenderContext.Image?[] { SortImage, SortImageAscending, Locked, Skull,
                GrayLocked, GraySkull, BlueLocked, BlueSkull })
            {
                Table.Window.GetContext().DestroyImage(image);
            }
        }
        base.OnClose();
        if (Version != null)
        {
            Version.Delete();
        }
        Version = null;
        Connect.CopyFrom(null);
        MainMenu.CopyFrom(null);
        SetFilter.CopyFrom(null);
        Table.CopyFrom(null);
        Scroll.CopyFrom(null);
        ServerDetails.CopyFrom(null);
        ListServerStatus.CopyFrom(null);
        Refresh.CopyFrom(null);
        Title.CopyFrom(null);
        ServerInfoBox.CopyFrom(null);
        ServerSelectBox.CopyFrom(null);
        Subtitle.CopyFrom(null);
        Legend.CopyFrom(null);
        Mouse.SetCursor("Arrow", true);
    }

    public static void ReadText(RenderDisplayList list, uint ids, ushort style)
    {
        list.Nodes.Clear();
        if (style != 0)
        {
            list.Nodes.Add(new RdlEntry(new StyleNode(style)));
        }
        Intro.ReadInfocard(ids, list);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, 0))
        {
            return false;
        }
        Selected = NoServer;
        NextState = Intro.None;
        Connect.CopyFrom(Find("Connect"));
        MainMenu.CopyFrom(Find("MainMenu"));
        SetFilter.CopyFrom(Find("SetFilter"));
        Table.CopyFrom(Find("ServerTable"));
        Scroll.CopyFrom(Find("ServerScroll"));
        ServerDetails.CopyFrom(Find("ServerDetails"));
        ListServerStatus.CopyFrom(Find("ListServerStatus"));
        Refresh.CopyFrom(Find("Refresh"));
        Title.CopyFrom(Find("Title"));
        ServerInfoBox.CopyFrom(Find("ServerInfoBox"));
        ServerSelectBox.CopyFrom(Find("ServerSelectBox"));
        Subtitle.CopyFrom(Find("SubTitle"));
        Legend.CopyFrom(Find("Legend"));

        Version = (TextControl?)WindowManager.CreateWindow("Version", "TextControl", this, null);
        if (Version != null)
        {
            float height = (uint)Font.FindFont("Normal").GetHeight() * 0.002f;
            Version.Initialize("Normal", new Vector(0.32f, -0.35f, -1.0f), null, 0.25f, height, 0, 1, 0, false);
            string format = "";
            ResourceStrings.Load(1271, ref format, 256);
            string text = ResourceFormat.FormatWide(format, (int)(byte)(ClientMain.ClientVersion >> 24), (int)((ClientMain.ClientVersion >> 16) & 0xFF));
            Version.ReplaceText(text);
            Version.Hide();
        }
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        SortImage = Table.Window.GetContext().CreateImage("interface\\intro\\images\\uppip.bmp");
        SortImageAscending = Table.Window.GetContext().CreateImage("interface\\intro\\images\\DownPip.bmp");
        Locked = Table.Window.GetContext().CreateImage("interface\\intro\\images\\Locked.bmp");
        Skull = Table.Window.GetContext().CreateImage("interface\\intro\\images\\Skull.bmp");
        GrayLocked = Table.Window.GetContext().CreateImage("interface\\intro\\images\\GrayLocked.bmp");
        GraySkull = Table.Window.GetContext().CreateImage("interface\\intro\\images\\GraySkull.bmp");
        BlueLocked = Table.Window.GetContext().CreateImage("interface\\intro\\images\\BlueLocked.bmp");
        BlueSkull = Table.Window.GetContext().CreateImage("interface\\intro\\images\\BlueSkull.bmp");
        Connect.Window.GetToolTip().TextId = 2759;
        MainMenu.Window.GetToolTip().TextId = 2758;
        SetFilter.Window.GetToolTip().TextId = 2800;
        ServerDetails.Window.GetToolTip().TextId = 2760;
        Refresh.Window.GetToolTip().TextId = 2761;
        Table.Window.SetTipMode(UIFastTable.TipCell);

        YesText.Nodes.Clear();
        RichText.ReadInfocard(1831, YesText);
        NoText.Nodes.Clear();
        RichText.ReadInfocard(1832, NoText);
        PingNotAsked.CopyFrom(Intro.TextList("????"));
        PingNoAnswer.CopyFrom(Intro.TextList("--"));
        DetailsHeading.Nodes.Clear();
        RichText.ReadInfocard(1860, DetailsHeading);
        PasswordText.Nodes.Clear();
        RichText.ReadInfocard(1872, PasswordText);
        NoNewPlayersText.Nodes.Clear();
        RichText.ReadInfocard(1871, NoNewPlayersText);
        ReadText(NotesHeading, 0x6007C, 0);
        ReadText(SubtitleText, 0x6007D, RichTextStyle.Subtitle);
        ReadText(TitleText, 0x60072, RichTextStyle.Title);
        ReadText(LegendSkullText, 0x6007B, 0);
        ReadText(LegendLockedText, 0x6007A, 0);
        ReadText(LanText, 0x601EF, StyleDialog);
        ReadText(InternetText, 0x601EE, StyleDialog);

        for (int column = 0; column < ColumnCount; column++)
        {
            Headers[column].Nodes.Clear();
            RichText.ReadInfocard(s_serverHeadings[column], Headers[column]);
            ToolTipInfo? tip = Table.Window.GetCellTip(0, (uint)column);
            if (tip != null)
            {
                tip.TextId = s_serverTips[column];
            }
        }
        Table.Window.SetLineColor(InterfaceColors.LightBlueAlpha);
        Table.Window.SetResizable(true);
        Table.Window.SetSingleLine(true);
        Table.Window.SetHeaderRows(1);
        Table.Window.SetBorder(false, false, false, true);
        Table.Window.SetSelectionBar(false);
        Table.Window.SetMargins(2, 2);
        Scroll.Window.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetRange(0.0f, (float)(Table.Window.GetRowCount() - 1));
        Scroll.Window.SetPage((float)(Table.Window.GetRowCount() - 1));
        Scroll.Window.SetStep(1.0f);
        Scroll.Window.SetScrollValue(0.0f);
        Scroll.Window.Hide();
        ServerDetails.Window.SetAutoScrollBar(true);

        if (!Intro.LoadTableState(TableState, "ServerTable"))
        {
            Table.Window.GetState(TableState);
            for (int column = 0; column < ColumnCount; column++)
            {
                TableState.Columns[column] = s_serverColumns[column];
            }
        }
        Table.Window.SetState(TableState);
        ShowHeadings();

        Title.Window.Clear();
        Title.Window.Append(new JustifyNode(TextJustify.Center));
        Title.Window.Append(new RdlReferenceNode(TitleText));
        Subtitle.Window.Clear();
        Subtitle.Window.Append(new JustifyNode(TextJustify.Left));
        Subtitle.Window.Append(new RdlReferenceNode(SubtitleText));
        Subtitle.Window.Append(new ParagraphNode());
        Subtitle.Window.Append(LoginManager.UseInternet ? InternetText : LanText);
        Refresh.Window.Enabled = true;
        ClearRows();

        Legend.Window.Clear();
        Legend.Window.Append(new StyleNode(RichTextStyle.Body));
        Legend.Window.Append(new JustifyNode(TextJustify.Center));
        Legend.Window.Append(new ImageNode(BlueLocked));
        Legend.Window.Append(new RdlReferenceNode(LegendLockedText));
        Legend.Window.Append(new TextNode("                ", -1));
        Legend.Window.Append(new ImageNode(BlueSkull));
        Legend.Window.Append(new RdlReferenceNode(LegendSkullText));

        Time = -1.5;
        Closing = false;
        Choice = 0;
        HideWindows();
        FreezeButtons(true);
        ServerInfoBoxPosition = ServerInfoBox.Window.Transform.Translation;
        ServerSelectBoxPosition = ServerSelectBox.Window.Transform.Translation;
        ClearDetails();
        return true;
    }

    public void SetCell(uint row, uint column, RenderDisplayList? list, bool active, bool isSelected)
    {
        Intro.SetTableCell(Table.Window, row, column, list, active, isSelected, SortColumn, Ascending[column], SortImage,
            SortImageAscending);
    }

    public void ShowHeadings()
    {
        if (Table.Window.Columns.Length == ColumnCount)
        {
            for (uint column = 0; column < ColumnCount; column++)
            {
                SetCell(0, column, Headers[column], false, false);
            }
            Table.Window.GetRow(0).Highlight = false;
        }
    }

    public void FreezeButtons(bool frozen)
    {
        Connect.Window.SetFrozen(frozen);
        MainMenu.Window.SetFrozen(frozen);
        SetFilter.Window.SetFrozen(frozen);
        Refresh.Window.SetFrozen(frozen);
    }

    public void HideWindows()
    {
        Table.Window.Hide();
        Scroll.Window.Hide();
        Legend.Window.Hide();
        ServerDetails.Window.Hide();
        Title.Window.Hide();
        Subtitle.Window.Hide();
        ListServerStatus.Window.Hide();
    }

    public void ClearRows()
    {
        int rows = (int)Table.Window.GetRowCount();
        for (int row = 1; row < rows; row++)
        {
            ClearRow((uint)row);
            Table.Window.GetRow((uint)row).Selectable = false;
            Table.Window.GetRow((uint)row).Highlight = false;
        }
        ClearDetails();
    }

    public void ClearDetails()
    {
        ServerDetails.Window.Clear();
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
        ServerDetails.Window.Append(new RdlReferenceNode(DetailsHeading));
        ServerDetails.Window.Append(new ParagraphNode());
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Intro.SetOffset(MainMenu.Window, right);
        Intro.SetOffset(SetFilter.Window, right);
        Intro.SetOffset(Connect.Window, left);
        Intro.SetOffset(Refresh.Window, left);
        ServerInfoBox.Window.MoveTo(ServerInfoBoxPosition + left);
        ServerSelectBox.Window.MoveTo(ServerSelectBoxPosition + right);
    }

    public override void Update()
    {
        if (!(Time <= 1.0 && !Closing) && !(Closing && Choice != 0))
        {
            UpdateList();
        }

        if (Time <= 1.0 && !Closing)
        {
            Intro.SlideIn(ref Time, 1.5);
            if (Time <= 0.0)
            {
                Slide();
            }
            else
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                Intro.SetOffset(MainMenu.Window, none);
                Intro.SetOffset(SetFilter.Window, none);
                Intro.SetOffset(Connect.Window, none);
                Intro.SetOffset(Refresh.Window, none);
                ServerInfoBox.Window.MoveTo(ServerInfoBoxPosition);
                ServerSelectBox.Window.MoveTo(ServerSelectBoxPosition);
                Table.Window.Show();
                Legend.Window.Show();
                ServerDetails.Window.Show();
                Title.Window.Show();
                Subtitle.Window.Show();
                Version.Show();
                FreezeButtons(false);
                SetTips(true);
                Time = 2.0;
            }
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
        }
        if (Closing && Choice != 0)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time <= -1.5)
            {
                MainMenu.Window.Hide();
                SetFilter.Window.Hide();
                Connect.Window.Hide();
                Refresh.Window.Hide();
                ServerInfoBox.Window.Hide();
                ServerSelectBox.Window.Hide();
                Version.Hide();
                if (Choice == unchecked((uint)-1))
                {
                    NextState = Intro.Menu;
                }
                else if (Choice == 1)
                {
                    NextState = Intro.Login;
                    LoadingScreen.Show();
                }
                Closing = false;
            }
        }

        UpdateOwn();
    }

    public void Fill()
    {
        global::System.Collections.Generic.List<ServerInfo?> servers = new();
        global::System.Func<ServerInfo?, ServerInfo?, bool> compare = (Ascending[SortColumn] ? s_serverLess[SortColumn] : s_serverGreater[SortColumn]).Invoke;
        LoginManager.Instance.GetServerList(servers, compare, Filter);
        Table.Window.ClearSelection();
        int count = servers.Count;
        int rows = (int)Table.Window.GetRowCount();
        Scroll.Window.SetRange(0.0f, (float)count);
        int page = rows - 1;
        Scroll.Window.SetPage((float)page);
        Scroll.Window.SetStep(1.0f);
        First = FloatToInt(Scroll.Window.GetScrollValue());
        if (count > page && !Closing)
        {
            Scroll.Window.Show();
        }
        else
        {
            Scroll.Window.Hide();
        }

        int row = 1;
        for (int serverIndex = First; serverIndex < count && row < rows; serverIndex++, row++)
        {
            SetRow((uint)row, servers[serverIndex]);
            if (servers[serverIndex].Id == Selected)
            {
                Table.Window.Select((uint)row);
            }
        }
        for (; row < rows; row++)
        {
            ClearRow((uint)row);
            Table.Window.GetRow((uint)row).Selectable = false;
            Table.Window.GetRow((uint)row).Highlight = false;
        }
    }

    public void SetText(uint row, uint column, string? text, bool active, bool isSelected)
    {
        RenderDisplayList list = Intro.TextList(text);
        SetCell(row, column, list, active, isSelected);
    }

    public void SetReference(uint row, uint column, RenderDisplayList text, bool active, bool isSelected)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new RdlReferenceNode(text)));
        SetCell(row, column, list, active, isSelected);
    }

    public void SetRow(uint row, ServerInfo? server)
    {
        bool active = server.Version == ClientMain.ClientVersion;
        bool isSelected = server.Id == Selected;
        SetText(row, ColumnAddress, server.Address, active, isSelected);

        if (server.Ping == ServerInfo.PingNotAsked)
        {
            SetReference(row, ColumnPing, PingNotAsked, active, isSelected);
        }
        else if (server.Ping == ServerInfo.PingNoAnswer)
        {
            SetReference(row, ColumnPing, PingNoAnswer, active, isSelected);
        }
        else
        {
            SetText(row, ColumnPing, server.Ping.ToString(CultureInfo.InvariantCulture), active, isSelected);
        }

        SetCell(row, ColumnLogin, LoginManager.Instance.HasLogin(server) ? YesText : NoText, active, isSelected);
        SetText(row, ColumnName, server.Name, active, isSelected);
        {
            SetText(row, ColumnPlayers, $"{server.Players}/{server.MaxPlayers}", active, isSelected);
        }

        {
            string text = $"{(byte)(server.Version >> 24)}.{(server.Version >> 16) & 0xFF}";
            RenderDisplayList list = new();
            if (server.Version != ClientMain.ClientVersion)
            {
                TextRenderAttributes red = new(false, false, false, 0, 0x1D1DBF);
                list.Nodes.Add(new RdlEntry(new TextAttributesNode(red, 0xFFFFFF00, 0)));
            }
            list.Nodes.Add(new RdlEntry(new TextNode(text, -1)));
            SetCell(row, ColumnVersion, list, active, isSelected);
        }

        SetCell(row, ColumnLan, server.Lan ? YesText : NoText, active, isSelected);

        {
            RenderDisplayList marks = new();
            if (server.RequiresPassword)
            {
                marks.Nodes.Add(new RdlEntry(new ImageNode(isSelected ? Locked : active ? BlueLocked : GrayLocked)));
            }
            if (server.AllowPvp)
            {
                marks.Nodes.Add(new RdlEntry(new ImageNode(isSelected ? Skull : active ? BlueSkull : GraySkull)));
            }
            SetCell(row, ColumnMarks, marks, active, isSelected);
        }

        UIFastTable.Row? tableRow = Table.Window.GetRow(row);
        tableRow.Selectable = active;
        tableRow.Highlight = active;
        PageServerSelect.ServerRowData data = new(server);
        tableRow.Data.CopyFrom(data);
        data.Release();
    }

    public PageServerSelect.ServerRowData? RowData(uint row)
    {
        return (PageServerSelect.ServerRowData?)Table.Window.GetRow(row).Data.Target;
    }

    public void RefreshServers()
    {
        int rows = (int)Table.Window.GetRowCount();
        for (int row = 1; row < rows; row++)
        {
            ClearRow((uint)row);
            Table.Window.GetRow((uint)row).Selectable = false;
            Table.Window.GetRow((uint)row).Highlight = false;
        }
        ClearDetails();
        ServerDetails.Window.SetScroll(0, 0);
        LoginManager.Instance.ResetServerLists();
    }

    public bool ConnectSelected(ref bool connected)
    {
        uint row = 0;
        if (Table.Window.GetSelection(ref row))
        {
            PageServerSelect.ServerRowData? data = RowData(row);
            if (data == null)
            {
                return false;
            }
            connected = ConnectTo(data.Server);
            return true;
        }
        if (Selected == NoServer)
        {
            return false;
        }
        ServerInfo? server = LoginManager.Instance.FindServer(Selected);
        if (server == null)
        {
            return false;
        }
        connected = ConnectTo(server);
        return true;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            switch (value)
            {
                case ServerButtonFilter:
                    SetTips(false);
                    if (!ServerFilter.RunDialog(this, Filter))
                    {
                        global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
                        return false;
                    }
                    SetTips(true);
                    Fill();
                    return false;

                case ServerButtonBack:
                    Close();
                    Choice = unchecked((uint)-1);
                    return false;

                case ServerButtonRefresh:
                    RefreshServers();
                    return false;

                case Intro.PageButtonLoad:
                {
                    bool connected = false;
                    if (ConnectSelected(ref connected) && connected)
                    {
                        Close();
                        Choice = 1;
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case ControlNotification.TableClicked:
                if (sender == Table.Window)
                {
                    uint column = (uint)(value & 0xFFFF);
                    if ((value & 0xFFFF0000) == 0 && column < ColumnCount)
                    {
                        if (column == SortColumn)
                        {
                            Ascending[SortColumn] = !Ascending[SortColumn];
                        }
                        else
                        {
                            SortColumn = column;
                        }
                        for (uint columnIndex = 0; columnIndex < ColumnCount; columnIndex++)
                        {
                            SetCell(0, columnIndex, Headers[columnIndex], false, false);
                        }
                        Table.Window.GetRow(0).Highlight = false;
                        Fill();
                        return true;
                    }
                }
                break;

            case ControlNotification.TableSelected:
                if (sender == Table.Window)
                {
                    ClearDetails();
                    uint old = Selected;
                    Selected = NoServer;
                    uint row = 0;
                    if (Table.Window.GetSelection(ref row))
                    {
                        PageServerSelect.ServerRowData? data = RowData(row);
                        if (data != null)
                        {
                            ShowDetails(data.Server, data.Server.Id != old);
                            Selected = data.Server.Id;
                            SetRow(row, data.Server);
                            RefreshRow(old);
                        }
                    }
                    return true;
                }
                break;

            case ControlNotification.TableDoubleClicked:
                if (sender == Table.Window)
                {
                    bool connected = false;
                    if (ConnectSelected(ref connected) && connected)
                    {
                        Close();
                        Choice = 1;
                    }
                    return true;
                }
                break;

            case Intro.PageButtonCancelled:
                NextState = Intro.Menu;
                Mouse.SetCursor("Arrow", true);
                return true;

            case ControlNotification.ScrollMoved:
                Fill();
                return true;
        }
        return false;
    }

    public void RefreshRow(uint id)
    {
        for (uint row = 1; row < Table.Window.GetRowCount(); row++)
        {
            PageServerSelect.ServerRowData? data = RowData(row);
            if (data != null && data.Server.Id == id)
            {
                SetRow(row, data.Server);
                break;
            }
        }
    }

    public void ClearRow(uint row)
    {
        for (uint column = 0; column < Table.Window.GetColumnCount(); column++)
        {
            Table.Window.ClearCell(row, column);
        }
        UIFastTable.Row? tableRow = Table.Window.GetRow(row);
        if (tableRow != null)
        {
            tableRow.Data.CopyFrom(null);
        }
    }

    public void ShowDetails(ServerInfo? server, bool changed)
    {
        ServerDetails.Window.Clear();
        if (changed)
        {
            int scrollX = 0;
            int scrollY = 0;
            ServerDetails.Window.GetScroll(ref scrollX, ref scrollY);
            ServerDetails.Window.SetScroll(scrollX, 0);
        }
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
        ServerDetails.Window.Append(new RdlReferenceNode(DetailsHeading));
        ServerDetails.Window.Append(new ParagraphNode());
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.Body));
        RenderDisplayList description = new();
        RichText.ReadText(server.Description, (uint)server.Description.Length, description, false);
        ServerDetails.Window.Append(description);
        ServerDetails.Window.Append(new ParagraphNode());
        if (!server.AllowNewPlayers || server.RequiresPassword)
        {
            ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
            ServerDetails.Window.Append(new RdlReferenceNode(NotesHeading));
            ServerDetails.Window.Append(new ParagraphNode());
            ServerDetails.Window.Append(new StyleNode(RichTextStyle.Body));
            if (!server.AllowNewPlayers)
            {
                ServerDetails.Window.Append(new RdlReferenceNode(NoNewPlayersText));
                ServerDetails.Window.Append(new ParagraphNode());
            }
            if (server.RequiresPassword)
            {
                ServerDetails.Window.Append(new RdlReferenceNode(PasswordText));
                ServerDetails.Window.Append(new ParagraphNode());
            }
        }
    }

    public void UpdateList()
    {
        if (LoginManager.Instance.UpdateServerLists())
        {
            Fill();
        }
        uint row = 0;
        bool any = Table.Window.GetSelection(ref row) || Selected != NoServer;
        Connect.Window.Active = any;
        Connect.Window.Enabled = any;
    }

    public void SetTips(bool value)
    {
        Table.Window.SetHasTip(value);
        Connect.Window.SetHasTip(value);
        MainMenu.Window.SetHasTip(value);
        SetFilter.Window.SetHasTip(value);
        ServerDetails.Window.SetHasTip(value);
        Legend.Window.SetHasTip(false);
        Refresh.Window.SetHasTip(value);
    }

    public void Close()
    {
        Closing = true;
        Time = 0.0;
        HideWindows();
        Version.Hide();
        Connect.Window.Enabled = false;
        MainMenu.Window.Enabled = false;
        SetFilter.Window.Enabled = false;
        Refresh.Window.Enabled = false;
        FreezeButtons(true);
        InterfaceSound.Play(InterfaceSound.MotionSwish);
        SetTips(false);
    }

    public bool ConnectTo(ServerInfo? server)
    {
        if (!LoginManager.Instance.SetServer(server))
        {
            GameLog.Error("Internal error: invalid server data.");
            return false;
        }

        string password = "";
        if (server.RequiresPassword && !GeneralDialogs.AskText(0x60071, ref password))
        {
            GameLog.Notice("Password cancelled.");
            return false;
        }
        LoginManager.Instance.ServerPassword = password;
        if (ListServer.Join(ClientConfig.Current.IniFile))
        {
            return true;
        }
        GameLog.Notice("Failed to connect to the server.");
        return false;
    }

    public override bool Handle(int @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return base.Handle(@event);
        }
        if (!Closing)
        {
            NextState = Intro.Menu;
            Mouse.SetCursor("Arrow", true);
        }
        return true;
    }

    public UIPage.PageLoader Loader = new();

    public int NextState;

    public UIPage.WindowReference<UITextMessageButton> Connect = new();

    public UIPage.WindowReference<UITextMessageButton> MainMenu = new();

    public UIPage.WindowReference<UITextMessageButton> SetFilter = new();

    public UIPage.WindowReference<UIFastTable> Table = new();

    public UIPage.WindowReference<UIScroll> Scroll = new();

    public UIPage.WindowReference<RichTextWindow> ListServerStatus = new();

    public UIPage.WindowReference<RichTextWindow> ServerDetails = new();

    public UIPage.WindowReference<UITextMessageButton> Refresh = new();

    public UIPage.WindowReference<RichTextWindow> Title = new();

    public UIPage.WindowReference<RichTextWindow> Subtitle = new();

    public UIPage.WindowReference<Window3D> ServerInfoBox = new();

    public UIPage.WindowReference<Window3D> ServerSelectBox = new();

    public UIPage.WindowReference<RichTextWindow> Legend = new();

    public TextControl? Version;

    public Vector ServerInfoBoxPosition;

    public Vector ServerSelectBoxPosition;

    public double Time;

    public bool Closing;

    public uint Choice;

    public int First;

    public RenderDisplayList[] Headers = Arrays.New<RenderDisplayList>(8);

    public RenderDisplayList DetailsHeading = new();

    public RenderDisplayList NotesHeading = new();

    public RenderDisplayList PingNotAsked = new();

    public RenderDisplayList PingNoAnswer = new();

    public RenderDisplayList YesText = new();

    public RenderDisplayList NoText = new();

    public RenderDisplayList PasswordText = new();

    public RenderDisplayList NoNewPlayersText = new();

    public RenderDisplayList TitleText = new();

    public RenderDisplayList SubtitleText = new();

    public RenderDisplayList LegendSkullText = new();

    public RenderDisplayList LegendLockedText = new();

    public RenderDisplayList LanText = new();

    public RenderDisplayList InternetText = new();

    public TextRenderContext.Image? SortImage;

    public TextRenderContext.Image? SortImageAscending;

    public TextRenderContext.Image? Locked;

    public TextRenderContext.Image? Skull;

    public TextRenderContext.Image? GrayLocked;

    public TextRenderContext.Image? GraySkull;

    public TextRenderContext.Image? BlueLocked;

    public TextRenderContext.Image? BlueSkull;

    public uint SortColumn;

    public bool[] Ascending = new bool[8];

    public ServerFilter Filter = new();

    public uint Selected;

    public UITableState TableState = new();

    protected override void Destruct()
    {
        InternetText.Delete();
        LanText.Delete();
        LegendLockedText.Delete();
        LegendSkullText.Delete();
        SubtitleText.Delete();
        TitleText.Delete();
        NoNewPlayersText.Delete();
        PasswordText.Delete();
        NoText.Delete();
        YesText.Delete();
        PingNoAnswer.Delete();
        PingNotAsked.Delete();
        NotesHeading.Delete();
        DetailsHeading.Delete();
        for (int column = ColumnCount - 1; column >= 0; column--)
        {
            Headers[column].Delete();
        }
        Loader.Delete();
        base.Destruct();
    }

    public const int ServerButtonBack = 1001;

    public const int ServerButtonFilter = 1002;

    public const int ServerButtonRefresh = 1003;

    internal static bool ServerGreaterAddress(ServerInfo? left, ServerInfo? right)
    {
        return left.IpAddress > right.IpAddress;
    }

    internal static bool ServerGreaterLan(ServerInfo? left, ServerInfo? right)
    {
        if (left.Lan != right.Lan)
        {
            return right.Lan;
        }
        return left.CreationOrder > right.CreationOrder;
    }

    internal static bool ServerGreaterLogin(ServerInfo? left, ServerInfo? right)
    {
        bool leftLoggedIn = LoginManager.Instance.HasLogin(left);
        bool rightLoggedIn = LoginManager.Instance.HasLogin(right);
        if (leftLoggedIn != rightLoggedIn)
        {
            return rightLoggedIn;
        }
        if (leftLoggedIn)
        {
            return (uint)LoginManager.Instance.GetLoginTime(left) < (uint)LoginManager.Instance.GetLoginTime(right);
        }
        return string.CompareOrdinal(left.Name, right.Name) > 0;
    }

    internal static bool ServerGreaterName(ServerInfo? left, ServerInfo? right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name) > 0;
    }

    internal static bool ServerGreaterPassword(ServerInfo? left, ServerInfo? right)
    {
        if (left.RequiresPassword != right.RequiresPassword)
        {
            return right.RequiresPassword;
        }
        if (left.AllowPvp != right.AllowPvp)
        {
            return right.AllowPvp;
        }
        return left.CreationOrder > right.CreationOrder;
    }

    internal static bool ServerGreaterPing(ServerInfo? left, ServerInfo? right)
    {
        return left.Ping > right.Ping;
    }

    internal static bool ServerGreaterPlayers(ServerInfo? left, ServerInfo? right)
    {
        if (left.Players == right.Players)
        {
            return left.MaxPlayers > right.MaxPlayers;
        }
        return left.Players > right.Players;
    }

    internal static bool ServerGreaterVersion(ServerInfo? left, ServerInfo? right)
    {
        return left.Version > right.Version;
    }

    internal static bool ServerLessAddress(ServerInfo? left, ServerInfo? right)
    {
        return left.IpAddress < right.IpAddress;
    }

    internal static bool ServerLessLan(ServerInfo? left, ServerInfo? right)
    {
        if (left.Lan != right.Lan)
        {
            return left.Lan;
        }
        return left.CreationOrder < right.CreationOrder;
    }

    internal static bool ServerLessLogin(ServerInfo? left, ServerInfo? right)
    {
        bool leftLoggedIn = LoginManager.Instance.HasLogin(left);
        bool rightLoggedIn = LoginManager.Instance.HasLogin(right);
        if (leftLoggedIn != rightLoggedIn)
        {
            return leftLoggedIn;
        }
        if (leftLoggedIn)
        {
            return (uint)LoginManager.Instance.GetLoginTime(left) > (uint)LoginManager.Instance.GetLoginTime(right);
        }
        return string.CompareOrdinal(left.Name, right.Name) < 0;
    }

    internal static bool ServerLessName(ServerInfo? left, ServerInfo? right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name) < 0;
    }

    internal static bool ServerLessPassword(ServerInfo? left, ServerInfo? right)
    {
        if (left.RequiresPassword != right.RequiresPassword)
        {
            return left.RequiresPassword;
        }
        if (left.AllowPvp != right.AllowPvp)
        {
            return left.AllowPvp;
        }
        return left.CreationOrder < right.CreationOrder;
    }

    internal static bool ServerLessPing(ServerInfo? left, ServerInfo? right)
    {
        return left.Ping < right.Ping;
    }

    internal static bool ServerLessPlayers(ServerInfo? left, ServerInfo? right)
    {
        if (left.Players == right.Players)
        {
            return left.MaxPlayers < right.MaxPlayers;
        }
        return left.Players < right.Players;
    }

    internal static bool ServerLessVersion(ServerInfo? left, ServerInfo? right)
    {
        return left.Version < right.Version;
    }

    public const int StyleDialog = 0xC9B7;

    internal static readonly float[] s_serverColumns = new float[] { 0.0f, 0.371596f, 0.553895f, 0.664526f, 0.756824f, 0.875789f, 0.992122f, 1.06442f };

    internal static readonly ServerCompare?[] s_serverGreater = new ServerCompare?[]
    {
        ServerGreaterName,
        ServerGreaterAddress,
        ServerGreaterLogin,
        ServerGreaterPing,
        ServerGreaterPlayers,
        ServerGreaterVersion,
        ServerGreaterLan,
        ServerGreaterPassword,
    };

    internal static readonly uint[] s_serverHeadings = new uint[] { 1863, 1861, 1862, 1864, 1865, 1866, 1867, 1868 };

    internal static readonly ServerCompare?[] s_serverLess = new ServerCompare?[]
    {
        ServerLessName,
        ServerLessAddress,
        ServerLessLogin,
        ServerLessPing,
        ServerLessPlayers,
        ServerLessVersion,
        ServerLessLan,
        ServerLessPassword,
    };

    internal static readonly uint[] s_serverTips = new uint[] { 2752, 2750, 2751, 2753, 2754, 2755, 2756, 2757 };
}
