using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Files.Text;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class PageCharacterSelect : UIPage.MasterWindow
{
    public class CharacterRowData : UIFastTable.CountedRowData
    {
        public CharacterRowData(in CharacterId id)
        {
            this.Id = id;
        }

        public CharacterId Id = new();
    }

    public const int ColumnName = 0;

    public const int ColumnRank = 1;

    public const int ColumnMoney = 2;

    public const int ColumnShip = 3;

    public const int ColumnSystem = 4;

    public const int ColumnCount = 5;

    public PageCharacterSelect() : base(null)
    {
        Description = Loader.GetPage();
        Gone = false;
        LoadNow = false;
        NextState = IntroState.None;
        SortColumn = 0;
        global::System.Array.Clear(Ascending);
        First = 0;
        MotdVersion = 0;
        Character = Intro.s_noCharacter;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        if (_controls != null)
        {
            Controls.Table.GetState(TableState);
            Intro.SaveTableState(TableState, "CharacterTable");
            Controls.Table.GetContext().DestroyImage(SortImage);
            Controls.Table.GetContext().DestroyImage(SortImageAscending);
        }
        base.OnClose();
        _controls = null;
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, null);
        NextState = IntroState.None;
        _controls = new ControlSet(this);
        Loading = false;
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        Controls.Table.SetTipMode(TableToolTipMode.Cell);
        Controls.Table.SetHasTip(true);
        SortImage = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\uppip.bmp");
        SortImageAscending = Controls.Table.GetContext().CreateImage("interface\\intro\\images\\DownPip.bmp");
        for (int column = 0; column < ColumnCount; column++)
        {
            Headers[column].Nodes.Clear();
            Intro.ReadInfocard(s_characterHeadings[column], Headers[column]);
            Ascending[column] = true;
            ToolTipInfo? tip = Controls.Table.GetCellTip(0, (uint)column);
            if (tip != null)
            {
                tip.TextId = s_characterTips[column];
            }
        }
        NameHeading.Nodes.Clear();
        RichText.ReadInfocard(IdsServerName, NameHeading);
        DescriptionHeading.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsServerDescription, DescriptionHeading);
        PasswordText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsPasswordRequired, PasswordText);
        NoNewPlayersText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsNoNewAccounts, NoNewPlayersText);
        TitleText.Nodes.Clear();
        Intro.ReadInfocard(IdsSelectCharacter, TitleText);
        MotdHeading.Nodes.Clear();
        Intro.ReadInfocard(IdsServerNews, MotdHeading);
        NotesHeading.Nodes.Clear();
        Intro.ReadInfocard(ResourceStrings.IdsOtherInformation, NotesHeading);

        Controls.Table.SetLineColor(InterfaceColors.LightBlueAlpha);
        Controls.Table.SetResizable(true);
        Controls.Table.SetSingleLine(true);
        Controls.Table.SetHeaderRows(1);
        Controls.Table.SetBorder(false, false, false, true);
        Controls.Table.SetSelectionBar(false);
        Controls.Scroll.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetRange(0.0f, (float)(Controls.Table.GetRowCount() - 1));
        Controls.Scroll.SetPage((float)(Controls.Table.GetRowCount() - 1));
        Controls.Scroll.SetStep(1.0f);
        Controls.Scroll.SetScrollValue(0.0f);
        Controls.ServerDetails.SetAutoScrollBar(true);
        Controls.Motd.SetAutoScrollBar(true);
        MotdVersion = 0;
        UpdateMotd();

        if (!Intro.LoadTableState(TableState, "CharacterTable"))
        {
            Controls.Table.GetState(TableState);
            for (int column = 0; column < ColumnCount; column++)
            {
                TableState.Columns[column] = s_characterColumns[column];
            }
        }
        Controls.Table.SetState(TableState);

        Controls.Title.Clear();
        Controls.Title.Append(new StyleNode(TextStyle.Title));
        Controls.Title.Append(new RdlReferenceNode(TitleText));

        Selected = Intro.s_noCharacter;
        ShowHeadings();

        ShowServer(LoginManager.Instance.GetServer());

        LoginManager.Instance.LoadNewCharacters();
        if (LoginManager.Instance.RequestCharacters() == WaitResult.Received)
        {
            Fill();
        }
        Controls.NewCharacter.Show();
        Controls.LoadCharacter.Show();
        Controls.DeleteCharacter.Show();
        UpdateButtons();

        Time = -1.0;
        Closing = false;
        Choice = CharacterPageChoice.Back;
        Controls.LoadCharacter.SetFrozen(true);
        Controls.NewCharacter.SetFrozen(true);
        Controls.DeleteCharacter.SetFrozen(true);
        Controls.Back.SetFrozen(true);
        Controls.MainMenu.SetFrozen(true);
        Controls.ServerDetails.Hide();
        Controls.Motd.Hide();
        Controls.Title.Hide();
        Controls.Table.Hide();
        Controls.Scroll.Hide();
        CharacterBoxPosition = Controls.CharacterBox.Transform.Translation;
        MotdBoxPosition = Controls.MotdBox.Transform.Translation;
        ServerDetailsBoxPosition = Controls.ServerDetailsBox.Transform.Translation;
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

    public void ShowServer(ServerInfo server)
    {
        Controls.ServerDetails.Clear();
        Controls.ServerDetails.Append(new JustifyNode(TextJustify.Center));
        Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.ServerDetails.Append(new RdlReferenceNode(NameHeading));
        Controls.ServerDetails.Append(new ParagraphNode());
        Controls.ServerDetails.Append(new JustifyNode(TextJustify.Left));
        Controls.ServerDetails.Append(new StyleNode(TextStyle.Body));
        Controls.ServerDetails.Append(new TextNode(server.Name, -1));
        Controls.ServerDetails.Append(new ParagraphNode());
        Controls.ServerDetails.Append(new JustifyNode(TextJustify.Center));
        Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.ServerDetails.Append(new RdlReferenceNode(DescriptionHeading));
        Controls.ServerDetails.Append(new ParagraphNode());
        Controls.ServerDetails.Append(new JustifyNode(TextJustify.Left));
        Controls.ServerDetails.Append(new StyleNode(TextStyle.Body));
        RenderDisplayList description = new();
        RichText.ReadText(server.Description, (uint)server.Description.Length, description, false);
        Controls.ServerDetails.Append(description);
        Controls.ServerDetails.Append(new ParagraphNode());
        if (!server.AllowNewPlayers || server.RequiresPassword)
        {
            Controls.ServerDetails.Append(new JustifyNode(TextJustify.Center));
            Controls.ServerDetails.Append(new StyleNode(TextStyle.CenteredHeading));
            Controls.ServerDetails.Append(new RdlReferenceNode(NotesHeading));
            Controls.ServerDetails.Append(new ParagraphNode());
            Controls.ServerDetails.Append(new StyleNode(TextStyle.Body));
            Controls.ServerDetails.Append(new JustifyNode(TextJustify.Left));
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

    public void Fill()
    {
        Controls.Table.ClearSelection();
        int count = LoginManager.Instance.GetCharacterCount();
        int rows = (int)Controls.Table.GetRowCount();
        Controls.Scroll.SetRange(0.0f, (float)count);
        int page = rows - 1;
        Controls.Scroll.SetPage((float)page);
        Controls.Scroll.SetStep(1.0f);
        First = FloatToInt(Controls.Scroll.GetScrollValue());
        if (count > page)
        {
            Controls.Scroll.Show();
        }
        else
        {
            Controls.Scroll.Hide();
        }

        CharacterSet.CharacterInfo[] characters = new CharacterSet.CharacterInfo[count];
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            characters[characterIndex] = LoginManager.Instance.RequireCharacter(characterIndex);
        }

        if (count != 0)
        {
            bool ascending = Ascending[SortColumn];
            characters = [.. characters.Order(Comparer<CharacterSet.CharacterInfo>.Create((left, right) =>
            {
                int order = 0;
                switch (SortColumn)
                {
                    case ColumnName:
                        order = CompareCharacterNames(left, right);
                        break;
                    case ColumnRank:
                        order = CompareCharacterValues(left.Rank, right.Rank);
                        break;
                    case ColumnMoney:
                        order = CompareCharacterValues(left.Money, right.Money);
                        break;
                    case ColumnShip:
                        order = CompareCharacterShips(left, right);
                        break;
                    case ColumnSystem:
                        order = CompareCharacterSystems(left, right);
                        break;
                }
                return ascending ? order : -Math.Sign(order);
            }))];
        }
        else
        {
            Selected = Intro.s_noCharacter;
        }

        int row = 1;
        for (int characterIndex = First; characterIndex < count; characterIndex++)
        {
            if (row >= rows)
            {
                return;
            }
            CharacterSet.CharacterInfo character = characters[characterIndex];
            SetRow((uint)row, character);
            if (character.Id == Selected && !character.InUse)
            {
                Controls.Table.Select((uint)row);
            }
            row++;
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

    public void SetRow(uint row, CharacterSet.CharacterInfo character)
    {
        bool active = !character.InUse;
        bool isSelected = active && character.Id == Selected;
        SetText(row, ColumnName, character.Name, active, isSelected);
        SetText(row, ColumnMoney, ((int)character.Money).ToString(CultureInfo.InvariantCulture), active, isSelected);
        SetText(row, ColumnRank, character.Rank.ToString(CultureInfo.InvariantCulture), active, isSelected);
        SetCell(row, ColumnShip, Chat.GetShipName(character.ShipArchetype), active, isSelected);
        SetCell(row, ColumnSystem, Chat.GetSystemName(character.System), active, isSelected);

        UIFastTable.Row tableRow = Controls.Table.RequireRow(row);
        tableRow.Selectable = active;
        tableRow.Highlight = active;
        PageCharacterSelect.CharacterRowData data = new(character.Id);
        tableRow.Data.CopyFrom(data);
        data.Release();
    }

    public PageCharacterSelect.CharacterRowData? RowData(uint row)
    {
        return (PageCharacterSelect.CharacterRowData?)Controls.Table.RequireRow(row).Data.Target;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            switch ((CharacterPageButton)value)
            {
                case CharacterPageButton.MainMenu:
                    Close();
                    Choice = CharacterPageChoice.MainMenu;
                    return true;

                case CharacterPageButton.Back:
                    Close();
                    Choice = CharacterPageChoice.Back;
                    return true;

                case CharacterPageButton.New:
                    Close();
                    Choice = CharacterPageChoice.NewCharacter;
                    return true;

                case CharacterPageButton.Load:
                    Close();
                    Choice = CharacterPageChoice.Load;
                    return true;

                case CharacterPageButton.Delete:
                {
                    uint row = 0;
                    if (Controls.Table.GetSelection(ref row))
                    {
                        PageCharacterSelect.CharacterRowData? data = RowData(row);
                        if (data != null)
                        {
                            NeuroNetLoadSave.ConfirmDelete(this, LoginManager.Instance.RequireCharacter(data.Id).Name, null);
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case WindowCommand.TableSelected:
                if (sender != _controls?.Table)
                {
                    break;
                }
                SelectRow();
                return true;

            case WindowCommand.ConfirmDeclined:
                HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)CharacterPageButton.Cancelled);
                return true;

            case WindowCommand.ConfirmAccepted:
            {
                uint row = 0;
                if (!Controls.Table.GetSelection(ref row))
                {
                    return true;
                }
                CharacterId id = Require(RowData(row)).Id;
                WaitResult result = LoginManager.Instance.DestroyCharacter(id);
                if (result == WaitResult.Received)
                {
                    Controls.Table.ClearSelection();
                    Selected = Intro.s_noCharacter;
                }
                else if (result == WaitResult.Cancelled)
                {
                    NextState = IntroState.Servers;
                }
                else
                {
                    GeneralDialogs.ShowError(ResourceStrings.IdsCharacterDestroyFailed, false);
                    LoginManager.Instance.LoadNewCharacters();
                    result = LoginManager.Instance.RequestCharacters();
                    if (result != WaitResult.Received)
                    {
                        if (result != WaitResult.Cancelled)
                        {
                            GeneralDialogs.ShowError(ResourceStrings.IdsCharacterListFailed, false);
                        }
                        NextState = IntroState.Servers;
                    }
                }
                Fill();
                UpdateButtons();
                return true;
            }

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

            case WindowCommand.ScrollMoved:
                Fill();
                return true;

            case WindowCommand.ItemDoubleClicked:
                if (sender == _controls?.Table)
                {
                    Close();
                    Choice = CharacterPageChoice.Load;
                    return true;
                }
                break;
        }
        return false;
    }

    public void SelectRow()
    {
        CharacterId old = Selected;
        Selected = Intro.s_noCharacter;
        uint row = 0;
        if (Controls.Table.GetSelection(ref row))
        {
            PageCharacterSelect.CharacterRowData? data = RowData(row);
            if (data != null)
            {
                Selected = data.Id;
                CharacterSet.CharacterInfo? newCharacter = null;
                CharacterSet.CharacterInfo? oldCharacter = null;
                int count = LoginManager.Instance.GetCharacterCount();
                for (int characterIndex = 0; characterIndex < count && (newCharacter == null || oldCharacter == null); characterIndex++)
                {
                    CharacterSet.CharacterInfo character = LoginManager.Instance.RequireCharacter(characterIndex);
                    if (character.Id == Selected)
                    {
                        newCharacter = character;
                    }
                    if (character.Id == old)
                    {
                        oldCharacter = character;
                    }
                }
                if (newCharacter != null)
                {
                    SetRow(row, newCharacter);
                }
                if (oldCharacter != null)
                {
                    for (uint oldRow = 1; oldRow < Controls.Table.GetRowCount(); oldRow++)
                    {
                        PageCharacterSelect.CharacterRowData? rowData = RowData(oldRow);
                        if (rowData != null && rowData.Id == old)
                        {
                            SetRow(oldRow, oldCharacter);
                            break;
                        }
                    }
                }
            }
        }
        UpdateButtons();
    }

    public void HideTips()
    {
        Controls.LoadCharacter.SetHasTip(false);
        Controls.NewCharacter.SetHasTip(false);
        Controls.DeleteCharacter.SetHasTip(false);
        Controls.Back.SetHasTip(false);
        Controls.MainMenu.SetHasTip(false);
        Controls.ServerDetails.SetHasTip(false);
        Controls.Motd.SetHasTip(false);
    }

    public void ShowTips()
    {
        Controls.LoadCharacter.SetHasTip(true);
        Controls.LoadCharacter.Tip.TextId = IdsLoadCharacterTip;
        Controls.NewCharacter.SetHasTip(true);
        Controls.NewCharacter.Tip.TextId = IdsNewCharacterTip;
        Controls.DeleteCharacter.SetHasTip(true);
        Controls.DeleteCharacter.Tip.TextId = IdsDeleteCharacterTip;
        Controls.Back.SetHasTip(true);
        Controls.Back.Tip.TextId = IdsSelectServerTip;
        Controls.MainMenu.SetHasTip(true);
        Controls.MainMenu.Tip.TextId = ResourceStrings.IdsBackToMainMenuTip;
        Controls.ServerDetails.SetHasTip(true);
        Controls.ServerDetails.Tip.TextId = ResourceStrings.IdsServerDescriptionTip;
        Controls.Motd.SetHasTip(true);
        Controls.Motd.Tip.TextId = IdsServerNewsTip;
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

    public void UpdateButtons()
    {
        bool any = Selected != Intro.s_noCharacter;
        Controls.LoadCharacter.Active = any;
        Controls.DeleteCharacter.Active = any;
        Controls.LoadCharacter.Enabled = any;
        Controls.DeleteCharacter.Enabled = any;

        bool room = LoginManager.Instance.GetCharacterCount() < 5;
        Controls.NewCharacter.Active = room;
        Controls.NewCharacter.Enabled = room;
    }

    public override bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Cancel)
        {
            return base.Handle(@event);
        }

        if (!Closing)
        {
            ListServer.Disconnect();
            if (!ListServer.Join(ClientConfig.Current.IniFile))
            {
                LoginManager.Instance.Reset();
                NextState = IntroState.Multiplayer;
            }
            else
            {
                NextState = IntroState.Servers;
            }
        }
        return true;
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Vector upward = new(0.0f, (float)Time, 0.0f);
        Intro.SetOffset(Controls.LoadCharacter, right);
        Intro.SetOffset(Controls.NewCharacter, right);
        Intro.SetOffset(Controls.DeleteCharacter, right);
        Intro.SetOffset(Controls.Back, right);
        Intro.SetOffset(Controls.MainMenu, right);
        Controls.CharacterBox.MoveTo(CharacterBoxPosition + left * 1.2f);
        Controls.MotdBox.MoveTo(MotdBoxPosition + upward);
        Controls.ServerDetailsBox.MoveTo(ServerDetailsBoxPosition + right * 1.2f);
    }

    public override void Update()
    {
        UpdateMotd();
        UpdateOwn();

        if (Time < 1.0 && !Closing)
        {
            Intro.SlideIn(ref Time, 1.3);
            if (Time < 0.0)
            {
                Slide();
            }
            else if (Time > 0.0)
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                Intro.SetOffset(Controls.LoadCharacter, none);
                Intro.SetOffset(Controls.NewCharacter, none);
                Intro.SetOffset(Controls.DeleteCharacter, none);
                Intro.SetOffset(Controls.Back, none);
                Intro.SetOffset(Controls.MainMenu, none);
                Controls.CharacterBox.MoveTo(CharacterBoxPosition);
                Controls.MotdBox.MoveTo(MotdBoxPosition);
                Controls.ServerDetailsBox.MoveTo(ServerDetailsBoxPosition);
                Controls.LoadCharacter.SetFrozen(false);
                Controls.NewCharacter.SetFrozen(false);
                Controls.DeleteCharacter.SetFrozen(false);
                Controls.Back.SetFrozen(false);
                Controls.MainMenu.SetFrozen(false);
                Controls.ServerDetails.Show();
                Controls.Motd.Show();
                Controls.Title.Show();
                Controls.Table.Show();
                if (LoginManager.Instance.GetCharacterCount() > (int)(Controls.Table.GetRowCount() - 1))
                {
                    Controls.Scroll.Show();
                }
                else
                {
                    Controls.Scroll.Hide();
                }
                ShowTips();
                Time = 2.0;
            }
            if (Time > -0.5 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
        }
        else if (Closing)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            if (Time > -0.9)
            {
                Slide();
            }
            else
            {
                Controls.LoadCharacter.Hide();
                Controls.NewCharacter.Hide();
                Controls.DeleteCharacter.Hide();
                Controls.Back.Hide();
                Controls.MainMenu.Hide();
                Controls.ServerDetails.Hide();
                Controls.Motd.Hide();
                Controls.Title.Hide();
                Controls.CharacterBox.Hide();
                Controls.MotdBox.Hide();
                Controls.ServerDetailsBox.Hide();
                Closing = false;
                switch (Choice)
                {
                    case CharacterPageChoice.MainMenu:
                        ListServer.Disconnect();
                        NextState = IntroState.Menu;
                        break;

                    case CharacterPageChoice.NewCharacter:
                    {
                        s_createCharacter.Request = new NewCharacterRequest();
                        NewCharacterOptions.Faction from = LoginManager.Instance.GetNewCharacters()[0];
                        s_createCharacter.Request.Nickname = from.Id;
                        s_createCharacter.Request.Base = from.Bases.Min;
                        s_createCharacter.Request.Package = from.Packages.Min;
                        s_createCharacter.Request.Pilot = from.Pilots.Min;
                        NextState = IntroState.NewCharacter;
                        break;
                    }

                    case CharacterPageChoice.Load:
                        Gone = true;
                        break;

                    default:
                        ListServer.Disconnect();
                        NextState = IntroState.Multiplayer;
                        break;
                }
            }
        }

        if (LoadNow)
        {
            LoadNow = false;
            Gone = false;
            if (!Loading)
            {
                LoadingScreen.SetClear(true);
                LoadingScreen.Show();
                uint row = 0;
                if (Controls.Table.GetSelection(ref row))
                {
                    PageCharacterSelect.CharacterRowData? data = RowData(row);
                    if (data != null)
                    {
                        Loading = true;
                        Selected = data.Id;
                        NextState = IntroState.StartingGame;
                        if (Selected != Character)
                        {
                            Chat.Reset();
                        }
                        Character = Selected;
                    }
                }
            }
        }
    }

    public void UpdateMotd()
    {
        int version = Chat.GetMessageOfTheDayVersion();
        if (version == MotdVersion)
        {
            return;
        }

        MotdVersion = version;
        Controls.Motd.Clear();
        Controls.Motd.Append(new JustifyNode(TextJustify.Center));
        Controls.Motd.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.Motd.Append(new RdlReferenceNode(MotdHeading));
        Controls.Motd.Append(new ParagraphNode());
        Controls.Motd.Append(new JustifyNode(TextJustify.Left));
        Controls.Motd.Append(new StyleNode(TextStyle.Body));
        Controls.Motd.Append(Chat.GetMessageOfTheDay());
    }

    public void Close()
    {
        Closing = true;
        Time = 0.0;
        Controls.LoadCharacter.Enabled = false;
        Controls.NewCharacter.Enabled = false;
        Controls.DeleteCharacter.Enabled = false;
        Controls.Back.Enabled = false;
        Controls.MainMenu.Enabled = false;
        Controls.LoadCharacter.SetFrozen(true);
        Controls.NewCharacter.SetFrozen(true);
        Controls.DeleteCharacter.SetFrozen(true);
        Controls.Back.SetFrozen(true);
        Controls.MainMenu.SetFrozen(true);
        Controls.ServerDetails.Hide();
        Controls.Motd.Hide();
        Controls.Title.Hide();
        Controls.Table.Hide();
        Controls.Scroll.Hide();
        InterfaceSound.Play(InterfaceSoundId.MotionSwish);
        HideTips();
    }

    public CharacterId Character = new();

    public UIPage.PageLoader Loader = new();

    public IntroState NextState;

    public ControlSet Controls => _controls ?? throw new InvalidOperationException("The page is not set up.");

    private ControlSet? _controls;

    public sealed class ControlSet(PageCharacterSelect page)
    {
        public readonly UIFastTable Table = page.RequireWindow<UIFastTable>("CharacterTable");

        public readonly UIScroll Scroll = page.RequireWindow<UIScroll>("CharacterScroll");

        public readonly UITextMessageButton LoadCharacter = page.RequireWindow<UITextMessageButton>("LoadCharacter");

        public readonly UITextMessageButton NewCharacter = page.RequireWindow<UITextMessageButton>("NewCharacter");

        public readonly UITextMessageButton DeleteCharacter = page.RequireWindow<UITextMessageButton>("DeleteCharacter");

        public readonly UITextMessageButton Back = page.RequireWindow<UITextMessageButton>("Back");

        public readonly UITextMessageButton MainMenu = page.RequireWindow<UITextMessageButton>("MainMenu");

        public readonly Window3D CharacterBox = page.RequireWindow<Window3D>("CharacterBox");

        public readonly Window3D MotdBox = page.RequireWindow<Window3D>("MOTDBox");

        public readonly Window3D ServerDetailsBox = page.RequireWindow<Window3D>("ServerDetailsBox");

        public readonly RichTextWindow Title = page.RequireWindow<RichTextWindow>("Title");

        public readonly RichTextWindow ServerDetails = page.RequireWindow<RichTextWindow>("ServerDetails");

        public readonly RichTextWindow Motd = page.RequireWindow<RichTextWindow>("MOTD");
    }

    public int MotdVersion;

    public RenderDisplayList[] Headers = Arrays.New<RenderDisplayList>(5);

    public RenderDisplayList TitleText = new();

    public RenderDisplayList NameHeading = new();

    public RenderDisplayList DescriptionHeading = new();

    public RenderDisplayList PasswordText = new();

    public RenderDisplayList NoNewPlayersText = new();

    public RenderDisplayList NotesHeading = new();

    public RenderDisplayList MotdHeading = new();

    public TextRenderContext.Image? SortImage;

    public TextRenderContext.Image? SortImageAscending;

    public uint SortColumn;

    public bool[] Ascending = new bool[5];

    public CharacterId Selected = new();

    public bool Loading;

    public int First;

    public UITableState TableState = new();

    public Vector CharacterBoxPosition;

    public Vector MotdBoxPosition;

    public Vector ServerDetailsBoxPosition;

    public double Time;

    public bool Closing;

    public CharacterPageChoice Choice;

    public bool Gone;

    public bool LoadNow;

    protected override void Destruct()
    {
        MotdHeading.Delete();
        NotesHeading.Delete();
        NoNewPlayersText.Delete();
        PasswordText.Delete();
        DescriptionHeading.Delete();
        NameHeading.Delete();
        TitleText.Delete();
        for (int column = ColumnCount - 1; column >= 0; column--)
        {
            Headers[column].Delete();
        }
        Loader.Delete();
        base.Destruct();
    }

    internal static int CompareCharacterNames(CharacterSet.CharacterInfo left, CharacterSet.CharacterInfo right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name);
    }

    internal static int CompareCharacterShips(CharacterSet.CharacterInfo left, CharacterSet.CharacterInfo right)
    {
        RenderDisplayList second = Chat.GetShipName(right.ShipArchetype);
        RenderDisplayList first = Chat.GetShipName(left.ShipArchetype);
        return Game.Common.RichTextLayout.CompareText(first, second, false);
    }

    internal static int CompareCharacterSystems(CharacterSet.CharacterInfo left, CharacterSet.CharacterInfo right)
    {
        RenderDisplayList second = Chat.GetSystemName(right.System);
        RenderDisplayList first = Chat.GetSystemName(left.System);
        return Game.Common.RichTextLayout.CompareText(first, second, false);
    }

    internal static int CompareCharacterValues(uint left, uint right)
    {
        return (int)(left - right);
    }

    internal static readonly float[] s_characterColumns = new float[] { 0.0f, 0.22849f, 0.316979f, 0.413802f, 0.640625f };

    internal static readonly StringId[] s_characterHeadings = [(StringId)0xAF1, (StringId)0x6002F, (StringId)0xAF2, (StringId)0x6004A, (StringId)0x60049];

    internal static readonly StringId[] s_characterTips = [(StringId)0xAD2, (StringId)0x1B64, (StringId)0xAD3, (StringId)0x1B65, (StringId)0x1B66];

    internal static Liberty.Client.Interface.NewCharacter s_createCharacter = new();

    private const StringId IdsServerName = (StringId)1833;

    private const StringId IdsSelectCharacter = (StringId)0x6004E;

    private const StringId IdsServerNews = (StringId)0x60007;

    private const StringId IdsLoadCharacterTip = (StringId)2773;

    private const StringId IdsNewCharacterTip = (StringId)2774;

    private const StringId IdsDeleteCharacterTip = (StringId)2775;

    private const StringId IdsSelectServerTip = (StringId)2772;

    private const StringId IdsServerNewsTip = (StringId)2788;
}
