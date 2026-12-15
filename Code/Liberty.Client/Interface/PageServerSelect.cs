using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Files.Text;
using Liberty.Game.Common;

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
        NextState = IntroState.None;
        First = 0;
        SortColumn = ColumnLogin;
        Selected = NoServer;
        for (int column = 0; column < ColumnCount; column++)
        {
            Ascending[column] = true;
        }
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        if (_controls != null)
        {
            Controls.Table.GetState(TableState);
            Intro.SaveTableState(TableState, "ServerTable");
            foreach (TextRenderContext.Image? image in new TextRenderContext.Image?[] { SortImage, SortImageAscending, Locked, Skull,
                GrayLocked, GraySkull, BlueLocked, BlueSkull })
            {
                Controls.Table.GetContext().DestroyImage(image);
            }
        }
        base.OnClose();
        _controls?.Version.Delete();
        _controls = null;
        Mouse.SetCursor("Arrow", true);
    }

    public static void ReadText(RenderDisplayList list, StringId ids, TextStyle style)
    {
        list.Nodes.Clear();
        if (style != TextStyle.None)
        {
            list.Nodes.Add(new RdlEntry(new StyleNode(style)));
        }
        Intro.ReadInfocard(ids, list);
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, null))
        {
            return false;
        }
        Selected = NoServer;
        NextState = IntroState.None;
        _controls = new ControlSet(this);

        float height = (uint)Font.RequireFont("Normal").GetHeight() * 0.002f;
        Controls.Version.Initialize("Normal", new Vector(0.32f, -0.35f, -1.0f), null, 0.25f, height, StringId.None, TextAlignment.Center, StringId.None, false);
        string format = "";
        ResourceStrings.Load(ResourceStrings.IdsVersionFormat, ref format, 256);
        string text = ResourceFormat.FormatWide(format, (int)(byte)(ClientMain.ClientVersion >> 24), (int)((ClientMain.ClientVersion >> 16) & 0xFF));
        Controls.Version.ReplaceText(text);
        Controls.Version.Hide();
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        SortImage = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\uppip.bmp");
        SortImageAscending = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\DownPip.bmp");
        Locked = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\Locked.bmp");
        Skull = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\Skull.bmp");
        GrayLocked = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\GrayLocked.bmp");
        GraySkull = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\GraySkull.bmp");
        BlueLocked = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\BlueLocked.bmp");
        BlueSkull = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\BlueSkull.bmp");
        Controls.Connect.Tip.TextId = IdsConnectTip;
        Controls.MainMenu.Tip.TextId = ResourceStrings.IdsBackToMainMenuTip;
        Controls.SetFilter.Tip.TextId = IdsFilterTip;
        Controls.ServerDetails.Tip.TextId = ResourceStrings.IdsServerDescriptionTip;
        Controls.Refresh.Tip.TextId = IdsRefreshTip;
        Controls.Table.SetTipMode(TableToolTipMode.Cell);

        YesText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsYesAnswer, YesText);
        NoText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsNoAnswer, NoText);
        PingNotAsked.CopyFrom(Intro.TextList("????"));
        PingNoAnswer.CopyFrom(Intro.TextList("--"));
        DetailsHeading.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsServerDescription, DetailsHeading);
        PasswordText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsPasswordRequired, PasswordText);
        NoNewPlayersText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsNoNewAccounts, NoNewPlayersText);
        ReadText(NotesHeading, ResourceStrings.IdsOtherInformation, TextStyle.None);
        ReadText(SubtitleText, IdsSelectServer, TextStyle.Subtitle);
        ReadText(TitleText, IdsServersTitle, TextStyle.Title);
        ReadText(LegendSkullText, IdsSkullLegend, TextStyle.None);
        ReadText(LegendLockedText, IdsLockedLegend, TextStyle.None);
        ReadText(LanText, IdsLanOnly, TextStyle.DialogSmall);
        ReadText(InternetText, IdsInternetAndLan, TextStyle.DialogSmall);

        for (int column = 0; column < ColumnCount; column++)
        {
            Headers[column].Nodes.Clear();
            RichText.ReadInfocard(s_serverHeadings[column], Headers[column]);
            ToolTipInfo? tip = Controls.Table.GetCellTip(0, (uint)column);
            if (tip != null)
            {
                tip.TextId = s_serverTips[column];
            }
        }
        Controls.Table.SetLineColor(InterfaceColors.LightBlueAlpha);
        Controls.Table.SetResizable(true);
        Controls.Table.SetSingleLine(true);
        Controls.Table.SetHeaderRows(1);
        Controls.Table.SetBorder(false, false, false, true);
        Controls.Table.SetSelectionBar(false);
        Controls.Table.SetMargins(2, 2);
        Controls.Scroll.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetRange(0.0f, (float)(Controls.Table.GetRowCount() - 1));
        Controls.Scroll.SetPage((float)(Controls.Table.GetRowCount() - 1));
        Controls.Scroll.SetStep(1.0f);
        Controls.Scroll.SetScrollValue(0.0f);
        Controls.Scroll.Hide();
        Controls.ServerDetails.SetAutoScrollBar(true);

        if (!Intro.LoadTableState(TableState, "ServerTable"))
        {
            Controls.Table.GetState(TableState);
            for (int column = 0; column < ColumnCount; column++)
            {
                TableState.Columns[column] = s_serverColumns[column];
            }
        }
        Controls.Table.SetState(TableState);
        ShowHeadings();

        Controls.Title.Clear();
        Controls.Title.Append(new JustifyNode(TextJustify.Center));
        Controls.Title.Append(new RdlReferenceNode(TitleText));
        Controls.Subtitle.Clear();
        Controls.Subtitle.Append(new JustifyNode(TextJustify.Left));
        Controls.Subtitle.Append(new RdlReferenceNode(SubtitleText));
        Controls.Subtitle.Append(new ParagraphNode());
        Controls.Subtitle.Append(LoginManager.UseInternet ? InternetText : LanText);
        Controls.Refresh.Enabled = true;
        ClearRows();

        Controls.Legend.Clear();
        Controls.Legend.Append(new StyleNode(TextStyle.Body));
        Controls.Legend.Append(new JustifyNode(TextJustify.Center));
        Controls.Legend.Append(new ImageNode(BlueLocked));
        Controls.Legend.Append(new RdlReferenceNode(LegendLockedText));
        Controls.Legend.Append(new TextNode("                ", -1));
        Controls.Legend.Append(new ImageNode(BlueSkull));
        Controls.Legend.Append(new RdlReferenceNode(LegendSkullText));

        Time = -1.5;
        Closing = false;
        Choice = PageChoice.None;
        HideWindows();
        FreezeButtons(true);
        ServerInfoBoxPosition = Controls.ServerInfoBox.Transform.Translation;
        ServerSelectBoxPosition = Controls.ServerSelectBox.Transform.Translation;
        ClearDetails();
        return true;
    }

    public void SetCell(uint row, uint column, RenderDisplayList list, bool active, bool isSelected)
    {
        Intro.SetTableCell(Controls.Table, row, column, list, active, isSelected, SortColumn, Ascending[column], SortImage,
            SortImageAscending);
    }

    public void ShowHeadings()
    {
        if (Controls.Table.Columns.Length == ColumnCount)
        {
            for (uint column = 0; column < ColumnCount; column++)
            {
                SetCell(0, column, Headers[column], false, false);
            }
            Controls.Table.RequireRow(0).Highlight = false;
        }
    }

    public void FreezeButtons(bool frozen)
    {
        Controls.Connect.SetFrozen(frozen);
        Controls.MainMenu.SetFrozen(frozen);
        Controls.SetFilter.SetFrozen(frozen);
        Controls.Refresh.SetFrozen(frozen);
    }

    public void HideWindows()
    {
        Controls.Table.Hide();
        Controls.Scroll.Hide();
        Controls.Legend.Hide();
        Controls.ServerDetails.Hide();
        Controls.Title.Hide();
        Controls.Subtitle.Hide();
        Controls.ListServerStatus.Hide();
    }

    public void ClearRows()
    {
        int rows = (int)Controls.Table.GetRowCount();
        for (int row = 1; row < rows; row++)
        {
            ClearRow((uint)row);
            Controls.Table.RequireRow((uint)row).Selectable = false;
            Controls.Table.RequireRow((uint)row).Highlight = false;
        }
        ClearDetails();
    }

    public void ClearDetails()
    {
        Controls.ServerDetails.Clear();
        Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.ServerDetails.Append(new RdlReferenceNode(DetailsHeading));
        Controls.ServerDetails.Append(new ParagraphNode());
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Intro.SetOffset(Controls.MainMenu, right);
        Intro.SetOffset(Controls.SetFilter, right);
        Intro.SetOffset(Controls.Connect, left);
        Intro.SetOffset(Controls.Refresh, left);
        Controls.ServerInfoBox.MoveTo(ServerInfoBoxPosition + left);
        Controls.ServerSelectBox.MoveTo(ServerSelectBoxPosition + right);
    }

    public override void Update()
    {
        if (!(Time <= 1.0 && !Closing) && !(Closing && Choice != PageChoice.None))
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
                Intro.SetOffset(Controls.MainMenu, none);
                Intro.SetOffset(Controls.SetFilter, none);
                Intro.SetOffset(Controls.Connect, none);
                Intro.SetOffset(Controls.Refresh, none);
                Controls.ServerInfoBox.MoveTo(ServerInfoBoxPosition);
                Controls.ServerSelectBox.MoveTo(ServerSelectBoxPosition);
                Controls.Table.Show();
                Controls.Legend.Show();
                Controls.ServerDetails.Show();
                Controls.Title.Show();
                Controls.Subtitle.Show();
                Controls.Version.Show();
                FreezeButtons(false);
                SetTips(true);
                Time = 2.0;
            }
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
        }
        if (Closing && Choice != PageChoice.None)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time <= -1.5)
            {
                Controls.MainMenu.Hide();
                Controls.SetFilter.Hide();
                Controls.Connect.Hide();
                Controls.Refresh.Hide();
                Controls.ServerInfoBox.Hide();
                Controls.ServerSelectBox.Hide();
                Controls.Version.Hide();
                if (Choice == PageChoice.Back)
                {
                    NextState = IntroState.Menu;
                }
                else if (Choice == PageChoice.Next)
                {
                    NextState = IntroState.Login;
                    LoadingScreen.Show();
                }
                Closing = false;
            }
        }

        UpdateOwn();
    }

    public void Fill()
    {
        global::System.Collections.Generic.List<ServerInfo> servers = new();
        global::System.Func<ServerInfo, ServerInfo, bool> compare = (Ascending[SortColumn] ? s_serverLess[SortColumn] : s_serverGreater[SortColumn]).Invoke;
        LoginManager.Instance.GetServerList(servers, compare, Filter);
        Controls.Table.ClearSelection();
        int count = servers.Count;
        int rows = (int)Controls.Table.GetRowCount();
        Controls.Scroll.SetRange(0.0f, (float)count);
        int page = rows - 1;
        Controls.Scroll.SetPage((float)page);
        Controls.Scroll.SetStep(1.0f);
        First = FloatToInt(Controls.Scroll.GetScrollValue());
        if (count > page && !Closing)
        {
            Controls.Scroll.Show();
        }
        else
        {
            Controls.Scroll.Hide();
        }

        int row = 1;
        for (int serverIndex = First; serverIndex < count && row < rows; serverIndex++, row++)
        {
            SetRow((uint)row, servers[serverIndex]);
            if (servers[serverIndex].Id == Selected)
            {
                Controls.Table.Select((uint)row);
            }
        }
        for (; row < rows; row++)
        {
            ClearRow((uint)row);
            Controls.Table.RequireRow((uint)row).Selectable = false;
            Controls.Table.RequireRow((uint)row).Highlight = false;
        }
    }

    public void SetText(uint row, uint column, string text, bool active, bool isSelected)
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

    public void SetRow(uint row, ServerInfo server)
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

        UIFastTable.Row tableRow = Controls.Table.RequireRow(row);
        tableRow.Selectable = active;
        tableRow.Highlight = active;
        PageServerSelect.ServerRowData data = new(server);
        tableRow.Data.CopyFrom(data);
        data.Release();
    }

    public PageServerSelect.ServerRowData? RowData(uint row)
    {
        return (PageServerSelect.ServerRowData?)Controls.Table.RequireRow(row).Data.Target;
    }

    public void RefreshServers()
    {
        int rows = (int)Controls.Table.GetRowCount();
        for (int row = 1; row < rows; row++)
        {
            ClearRow((uint)row);
            Controls.Table.RequireRow((uint)row).Selectable = false;
            Controls.Table.RequireRow((uint)row).Highlight = false;
        }
        ClearDetails();
        Controls.ServerDetails.SetScroll(0, 0);
        LoginManager.Instance.ResetServerLists();
    }

    public bool ConnectSelected(ref bool connected)
    {
        uint row = 0;
        if (Controls.Table.GetSelection(ref row))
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

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            switch ((ServerPageButton)value)
            {
                case ServerPageButton.Filter:
                    SetTips(false);
                    if (!ServerFilter.RunDialog(this, Filter))
                    {
                        global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
                        return false;
                    }
                    SetTips(true);
                    Fill();
                    return false;

                case ServerPageButton.Back:
                    Close();
                    Choice = PageChoice.Back;
                    return false;

                case ServerPageButton.Refresh:
                    RefreshServers();
                    return false;

                case ServerPageButton.Connect:
                {
                    bool connected = false;
                    if (ConnectSelected(ref connected) && connected)
                    {
                        Close();
                        Choice = PageChoice.Next;
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case WindowCommand.ItemClicked:
                if (sender == _controls?.Table)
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
                        Controls.Table.RequireRow(0).Highlight = false;
                        Fill();
                        return true;
                    }
                }
                break;

            case WindowCommand.TableSelected:
                if (sender == _controls?.Table)
                {
                    ClearDetails();
                    uint old = Selected;
                    Selected = NoServer;
                    uint row = 0;
                    if (Controls.Table.GetSelection(ref row))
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

            case WindowCommand.ItemDoubleClicked:
                if (sender == _controls?.Table)
                {
                    bool connected = false;
                    if (ConnectSelected(ref connected) && connected)
                    {
                        Close();
                        Choice = PageChoice.Next;
                    }
                    return true;
                }
                break;

            case WindowCommand.EditCancelled:
                NextState = IntroState.Menu;
                Mouse.SetCursor("Arrow", true);
                return true;

            case WindowCommand.ScrollMoved:
                Fill();
                return true;
        }
        return false;
    }

    public void RefreshRow(uint id)
    {
        for (uint row = 1; row < Controls.Table.GetRowCount(); row++)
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
        for (uint column = 0; column < Controls.Table.GetColumnCount(); column++)
        {
            Controls.Table.ClearCell(row, column);
        }
        UIFastTable.Row? tableRow = Controls.Table.GetRow(row);
        if (tableRow != null)
        {
            tableRow.Data.CopyFrom(null);
        }
    }

    public void ShowDetails(ServerInfo server, bool changed)
    {
        Controls.ServerDetails.Clear();
        if (changed)
        {
            int scrollX = 0;
            int scrollY = 0;
            Controls.ServerDetails.GetScroll(ref scrollX, ref scrollY);
            Controls.ServerDetails.SetScroll(scrollX, 0);
        }
        Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.ServerDetails.Append(new RdlReferenceNode(DetailsHeading));
        Controls.ServerDetails.Append(new ParagraphNode());
        Controls.ServerDetails.Append(new StyleNode(TextStyle.Body));
        RenderDisplayList description = new();
        RichText.ReadText(server.Description, (uint)server.Description.Length, description, false);
        Controls.ServerDetails.Append(description);
        Controls.ServerDetails.Append(new ParagraphNode());
        if (!server.AllowNewPlayers || server.RequiresPassword)
        {
            Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
            Controls.ServerDetails.Append(new RdlReferenceNode(NotesHeading));
            Controls.ServerDetails.Append(new ParagraphNode());
            Controls.ServerDetails.Append(new StyleNode(TextStyle.Body));
            if (!server.AllowNewPlayers)
            {
                Controls.ServerDetails.Append(new RdlReferenceNode(NoNewPlayersText));
                Controls.ServerDetails.Append(new ParagraphNode());
            }
            if (server.RequiresPassword)
            {
                Controls.ServerDetails.Append(new RdlReferenceNode(PasswordText));
                Controls.ServerDetails.Append(new ParagraphNode());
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
        bool any = Controls.Table.GetSelection(ref row) || Selected != NoServer;
        Controls.Connect.Active = any;
        Controls.Connect.Enabled = any;
    }

    public void SetTips(bool value)
    {
        Controls.Table.SetHasTip(value);
        Controls.Connect.SetHasTip(value);
        Controls.MainMenu.SetHasTip(value);
        Controls.SetFilter.SetHasTip(value);
        Controls.ServerDetails.SetHasTip(value);
        Controls.Legend.SetHasTip(false);
        Controls.Refresh.SetHasTip(value);
    }

    public void Close()
    {
        Closing = true;
        Time = 0.0;
        HideWindows();
        Controls.Version.Hide();
        Controls.Connect.Enabled = false;
        Controls.MainMenu.Enabled = false;
        Controls.SetFilter.Enabled = false;
        Controls.Refresh.Enabled = false;
        FreezeButtons(true);
        InterfaceSound.Play(InterfaceSoundId.MotionSwish);
        SetTips(false);
    }

    public bool ConnectTo(ServerInfo server)
    {
        if (!LoginManager.Instance.SetServer(server))
        {
            GameLog.Error("Internal error: invalid server data.");
            return false;
        }

        string password = "";
        if (server.RequiresPassword && !GeneralDialogs.AskText(IdsPasswordPrompt, ref password))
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

    public override bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return base.Handle(@event);
        }
        if (!Closing)
        {
            NextState = IntroState.Menu;
            Mouse.SetCursor("Arrow", true);
        }
        return true;
    }

    public UIPage.PageLoader Loader = new();

    public IntroState NextState;

    public ControlSet Controls => _controls ?? throw new InvalidOperationException("The page is not set up.");

    private ControlSet? _controls;

    public sealed class ControlSet(PageServerSelect page)
    {
        public readonly UITextMessageButton Connect = page.RequireWindow<UITextMessageButton>("Connect");

        public readonly UITextMessageButton MainMenu = page.RequireWindow<UITextMessageButton>("MainMenu");

        public readonly UITextMessageButton SetFilter = page.RequireWindow<UITextMessageButton>("SetFilter");

        public readonly UIFastTable Table = page.RequireWindow<UIFastTable>("ServerTable");

        public readonly UIScroll Scroll = page.RequireWindow<UIScroll>("ServerScroll");

        public readonly RichTextWindow ServerDetails = page.RequireWindow<RichTextWindow>("ServerDetails");

        public readonly RichTextWindow ListServerStatus = page.RequireWindow<RichTextWindow>("ListServerStatus");

        public readonly UITextMessageButton Refresh = page.RequireWindow<UITextMessageButton>("Refresh");

        public readonly RichTextWindow Title = page.RequireWindow<RichTextWindow>("Title");

        public readonly Window3D ServerInfoBox = page.RequireWindow<Window3D>("ServerInfoBox");

        public readonly Window3D ServerSelectBox = page.RequireWindow<Window3D>("ServerSelectBox");

        public readonly RichTextWindow Subtitle = page.RequireWindow<RichTextWindow>("SubTitle");

        public readonly RichTextWindow Legend = page.RequireWindow<RichTextWindow>("Legend");

        public readonly TextControl Version = WindowManager.RequireNewWindow<TextControl>("Version", "TextControl", page);
    }

    public Vector ServerInfoBoxPosition;

    public Vector ServerSelectBoxPosition;

    public double Time;

    public bool Closing;

    public PageChoice Choice;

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

    internal static bool ServerGreaterAddress(ServerInfo left, ServerInfo right)
    {
        return left.IpAddress > right.IpAddress;
    }

    internal static bool ServerGreaterLan(ServerInfo left, ServerInfo right)
    {
        if (left.Lan != right.Lan)
        {
            return right.Lan;
        }
        return left.CreationOrder > right.CreationOrder;
    }

    internal static bool ServerGreaterLogin(ServerInfo left, ServerInfo right)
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

    internal static bool ServerGreaterName(ServerInfo left, ServerInfo right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name) > 0;
    }

    internal static bool ServerGreaterPassword(ServerInfo left, ServerInfo right)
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

    internal static bool ServerGreaterPing(ServerInfo left, ServerInfo right)
    {
        return left.Ping > right.Ping;
    }

    internal static bool ServerGreaterPlayers(ServerInfo left, ServerInfo right)
    {
        if (left.Players == right.Players)
        {
            return left.MaxPlayers > right.MaxPlayers;
        }
        return left.Players > right.Players;
    }

    internal static bool ServerGreaterVersion(ServerInfo left, ServerInfo right)
    {
        return left.Version > right.Version;
    }

    internal static bool ServerLessAddress(ServerInfo left, ServerInfo right)
    {
        return left.IpAddress < right.IpAddress;
    }

    internal static bool ServerLessLan(ServerInfo left, ServerInfo right)
    {
        if (left.Lan != right.Lan)
        {
            return left.Lan;
        }
        return left.CreationOrder < right.CreationOrder;
    }

    internal static bool ServerLessLogin(ServerInfo left, ServerInfo right)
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

    internal static bool ServerLessName(ServerInfo left, ServerInfo right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name) < 0;
    }

    internal static bool ServerLessPassword(ServerInfo left, ServerInfo right)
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

    internal static bool ServerLessPing(ServerInfo left, ServerInfo right)
    {
        return left.Ping < right.Ping;
    }

    internal static bool ServerLessPlayers(ServerInfo left, ServerInfo right)
    {
        if (left.Players == right.Players)
        {
            return left.MaxPlayers < right.MaxPlayers;
        }
        return left.Players < right.Players;
    }

    internal static bool ServerLessVersion(ServerInfo left, ServerInfo right)
    {
        return left.Version < right.Version;
    }

    internal static readonly float[] s_serverColumns = new float[] { 0.0f, 0.371596f, 0.553895f, 0.664526f, 0.756824f, 0.875789f, 0.992122f, 1.06442f };

    internal static readonly ServerCompare[] s_serverGreater = new ServerCompare[]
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

    internal static readonly StringId[] s_serverHeadings = [(StringId)1863, (StringId)1861, (StringId)1862, (StringId)1864, (StringId)1865, (StringId)1866, (StringId)1867, (StringId)1868];

    internal static readonly ServerCompare[] s_serverLess = new ServerCompare[]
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

    internal static readonly StringId[] s_serverTips = [(StringId)2752, (StringId)2750, (StringId)2751, (StringId)2753, (StringId)2754, (StringId)2755, (StringId)2756, (StringId)2757];

    private const StringId IdsConnectTip = (StringId)2759;

    private const StringId IdsFilterTip = (StringId)2800;

    private const StringId IdsRefreshTip = (StringId)2761;

    private const StringId IdsSelectServer = (StringId)0x6007D;

    private const StringId IdsServersTitle = (StringId)0x60072;

    private const StringId IdsSkullLegend = (StringId)0x6007B;

    private const StringId IdsLockedLegend = (StringId)0x6007A;

    private const StringId IdsLanOnly = (StringId)0x601EF;

    private const StringId IdsInternetAndLan = (StringId)0x601EE;

    private const StringId IdsPasswordPrompt = (StringId)0x60071;
}
