using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Files.Text;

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
        NextState = Intro.None;
        SortColumn = 0;
        global::System.Array.Clear(Ascending);
        First = 0;
        MotdVersion = 0;
        Character = Intro.s_noCharacter;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        if (Table.Window != null)
        {
            Table.Window.GetState(TableState);
            Intro.SaveTableState(TableState, "CharacterTable");
            Table.Window.GetContext().DestroyImage(SortImage);
            Table.Window.GetContext().DestroyImage(SortImageAscending);
        }
        base.OnClose();
        Table.CopyFrom(null);
        Scroll.CopyFrom(null);
        LoadCharacter.CopyFrom(null);
        NewCharacter.CopyFrom(null);
        DeleteCharacter.CopyFrom(null);
        Back.CopyFrom(null);
        MainMenu.CopyFrom(null);
        CharacterBox.CopyFrom(null);
        MotdBox.CopyFrom(null);
        ServerDetailsBox.CopyFrom(null);
        Title.CopyFrom(null);
        ServerDetails.CopyFrom(null);
        Motd.CopyFrom(null);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        base.Setup(parent, 0);
        NextState = Intro.None;
        Table.CopyFrom(Find("CharacterTable"));
        Scroll.CopyFrom(Find("CharacterScroll"));
        LoadCharacter.CopyFrom(Find("LoadCharacter"));
        NewCharacter.CopyFrom(Find("NewCharacter"));
        DeleteCharacter.CopyFrom(Find("DeleteCharacter"));
        Back.CopyFrom(Find("Back"));
        MainMenu.CopyFrom(Find("MainMenu"));
        CharacterBox.CopyFrom(Find("CharacterBox"));
        MotdBox.CopyFrom(Find("MOTDBox"));
        ServerDetailsBox.CopyFrom(Find("ServerDetailsBox"));
        Title.CopyFrom(Find("Title"));
        ServerDetails.CopyFrom(Find("ServerDetails"));
        Motd.CopyFrom(Find("MOTD"));
        Loading = false;
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        Table.Window.SetTipMode(UIFastTable.TipCell);
        Table.Window.SetHasTip(true);
        SortImage = Table.Window.GetContext().CreateImage("interface\\intro\\images\\uppip.bmp");
        SortImageAscending = Table.Window.GetContext().CreateImage("interface\\intro\\images\\DownPip.bmp");
        for (int column = 0; column < ColumnCount; column++)
        {
            Headers[column].Nodes.Clear();
            Intro.ReadInfocard(s_characterHeadings[column], Headers[column]);
            Ascending[column] = true;
            ToolTipInfo? tip = Table.Window.GetCellTip(0, (uint)column);
            if (tip != null)
            {
                tip.TextId = s_characterTips[column];
            }
        }
        NameHeading.Nodes.Clear();
        RichText.ReadInfocard(1833, NameHeading);
        DescriptionHeading.Nodes.Clear();
        RichText.ReadInfocard(1860, DescriptionHeading);
        PasswordText.Nodes.Clear();
        RichText.ReadInfocard(1872, PasswordText);
        NoNewPlayersText.Nodes.Clear();
        RichText.ReadInfocard(1871, NoNewPlayersText);
        TitleText.Nodes.Clear();
        Intro.ReadInfocard(0x6004E, TitleText);
        MotdHeading.Nodes.Clear();
        Intro.ReadInfocard(0x60007, MotdHeading);
        NotesHeading.Nodes.Clear();
        Intro.ReadInfocard(0x6007C, NotesHeading);

        Table.Window.SetLineColor(InterfaceColors.LightBlueAlpha);
        Table.Window.SetResizable(true);
        Table.Window.SetSingleLine(true);
        Table.Window.SetHeaderRows(1);
        Table.Window.SetBorder(false, false, false, true);
        Table.Window.SetSelectionBar(false);
        Scroll.Window.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetRange(0.0f, (float)(Table.Window.GetRowCount() - 1));
        Scroll.Window.SetPage((float)(Table.Window.GetRowCount() - 1));
        Scroll.Window.SetStep(1.0f);
        Scroll.Window.SetScrollValue(0.0f);
        ServerDetails.Window.SetAutoScrollBar(true);
        Motd.Window.SetAutoScrollBar(true);
        MotdVersion = 0;
        UpdateMotd();

        if (!Intro.LoadTableState(TableState, "CharacterTable"))
        {
            Table.Window.GetState(TableState);
            for (int column = 0; column < ColumnCount; column++)
            {
                TableState.Columns[column] = s_characterColumns[column];
            }
        }
        Table.Window.SetState(TableState);

        Title.Window.Clear();
        Title.Window.Append(new StyleNode(RichTextStyle.Title));
        Title.Window.Append(new RdlReferenceNode(TitleText));

        Selected = Intro.s_noCharacter;
        ShowHeadings();

        ShowServer(LoginManager.Instance.GetServer());

        LoginManager.Instance.LoadNewCharacters();
        if (LoginManager.Instance.RequestCharacters() == WaitResult.Received)
        {
            Fill();
        }
        NewCharacter.Window.Show();
        LoadCharacter.Window.Show();
        DeleteCharacter.Window.Show();
        UpdateButtons();

        Time = -1.0;
        Closing = false;
        Choice = unchecked((uint)-1);
        LoadCharacter.Window.SetFrozen(true);
        NewCharacter.Window.SetFrozen(true);
        DeleteCharacter.Window.SetFrozen(true);
        Back.Window.SetFrozen(true);
        MainMenu.Window.SetFrozen(true);
        ServerDetails.Window.Hide();
        Motd.Window.Hide();
        Title.Window.Hide();
        Table.Window.Hide();
        Scroll.Window.Hide();
        CharacterBoxPosition = CharacterBox.Window.Transform.Translation;
        MotdBoxPosition = MotdBox.Window.Transform.Translation;
        ServerDetailsBoxPosition = ServerDetailsBox.Window.Transform.Translation;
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

    public void ShowServer(ServerInfo server)
    {
        ServerDetails.Window.Clear();
        ServerDetails.Window.Append(new JustifyNode(TextJustify.Center));
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
        ServerDetails.Window.Append(new RdlReferenceNode(NameHeading));
        ServerDetails.Window.Append(new ParagraphNode());
        ServerDetails.Window.Append(new JustifyNode(TextJustify.Left));
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.Body));
        ServerDetails.Window.Append(new TextNode(server.Name, -1));
        ServerDetails.Window.Append(new ParagraphNode());
        ServerDetails.Window.Append(new JustifyNode(TextJustify.Center));
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
        ServerDetails.Window.Append(new RdlReferenceNode(DescriptionHeading));
        ServerDetails.Window.Append(new ParagraphNode());
        ServerDetails.Window.Append(new JustifyNode(TextJustify.Left));
        ServerDetails.Window.Append(new StyleNode(RichTextStyle.Body));
        RenderDisplayList description = new();
        RichText.ReadText(server.Description, (uint)server.Description.Length, description, false);
        ServerDetails.Window.Append(description);
        ServerDetails.Window.Append(new ParagraphNode());
        if (!server.AllowNewPlayers || server.RequiresPassword)
        {
            ServerDetails.Window.Append(new JustifyNode(TextJustify.Center));
            ServerDetails.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
            ServerDetails.Window.Append(new RdlReferenceNode(NotesHeading));
            ServerDetails.Window.Append(new ParagraphNode());
            ServerDetails.Window.Append(new StyleNode(RichTextStyle.Body));
            ServerDetails.Window.Append(new JustifyNode(TextJustify.Left));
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

    public void Fill()
    {
        Table.Window.ClearSelection();
        int count = LoginManager.Instance.GetCharacterCount();
        int rows = (int)Table.Window.GetRowCount();
        Scroll.Window.SetRange(0.0f, (float)count);
        int page = rows - 1;
        Scroll.Window.SetPage((float)page);
        Scroll.Window.SetStep(1.0f);
        First = FloatToInt(Scroll.Window.GetScrollValue());
        if (count > page)
        {
            Scroll.Window.Show();
        }
        else
        {
            Scroll.Window.Hide();
        }

        CharacterSet.CharacterInfo?[] characters = new CharacterSet.CharacterInfo?[count];
        for (int characterIndex = 0; characterIndex < count; characterIndex++)
        {
            characters[characterIndex] = LoginManager.Instance.GetCharacter(characterIndex);
        }

        if (count != 0)
        {
            bool ascending = Ascending[SortColumn];
            characters = [.. characters.Order(Comparer<CharacterSet.CharacterInfo?>.Create((left, right) =>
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
            CharacterSet.CharacterInfo? character = characters[characterIndex];
            if (character != null)
            {
                SetRow((uint)row, character);
                if (character.Id == Selected && !character.InUse)
                {
                    Table.Window.Select((uint)row);
                }
            }
            row++;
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

    public void SetRow(uint row, CharacterSet.CharacterInfo? character)
    {
        bool active = !character.InUse;
        bool isSelected = active && character.Id == Selected;
        SetText(row, ColumnName, character.Name, active, isSelected);
        SetText(row, ColumnMoney, ((int)character.Money).ToString(CultureInfo.InvariantCulture), active, isSelected);
        SetText(row, ColumnRank, character.Rank.ToString(CultureInfo.InvariantCulture), active, isSelected);
        SetCell(row, ColumnShip, Chat.GetShipName(character.ShipArchetype), active, isSelected);
        SetCell(row, ColumnSystem, Chat.GetSystemName(character.System), active, isSelected);

        UIFastTable.Row tableRow = Table.Window.GetRow(row);
        tableRow.Selectable = active;
        tableRow.Highlight = active;
        PageCharacterSelect.CharacterRowData data = new(character.Id);
        tableRow.Data.CopyFrom(data);
        data.Release();
    }

    public PageCharacterSelect.CharacterRowData? RowData(uint row)
    {
        return (PageCharacterSelect.CharacterRowData?)Table.Window.GetRow(row).Data.Target;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            switch (value)
            {
                case PageButtonMainMenu:
                    Close();
                    Choice = unchecked((uint)-2);
                    return true;

                case PageButtonBack:
                    Close();
                    Choice = unchecked((uint)-1);
                    return true;

                case PageButtonNew:
                    Close();
                    Choice = 2;
                    return true;

                case Intro.PageButtonLoad:
                    Close();
                    Choice = 1;
                    return true;

                case Intro.PageButtonDelete:
                {
                    uint row = 0;
                    if (Table.Window.GetSelection(ref row))
                    {
                        PageCharacterSelect.CharacterRowData? data = RowData(row);
                        if (data != null)
                        {
                            NeuroNetLoadSave.ConfirmDelete(this, LoginManager.Instance.FindCharacter(data.Id).Name, null);
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case ControlNotification.TableSelected:
                if (sender != Table.Window)
                {
                    break;
                }
                SelectRow();
                return true;

            case ControlNotification.ConfirmAnswered:
                if (value == 0)
                {
                    HandleCommand(ControlNotification.TextMessageButtonClicked, null, Intro.PageButtonCancelled);
                }
                else if (value == 1)
                {
                    uint row = 0;
                    if (!Table.Window.GetSelection(ref row))
                    {
                        return true;
                    }
                    CharacterId id = RowData(row).Id;
                    int result = LoginManager.Instance.DestroyCharacter(id);
                    if (result == WaitResult.Received)
                    {
                        Table.Window.ClearSelection();
                        Selected = Intro.s_noCharacter;
                    }
                    else if (result == WaitResult.Cancelled)
                    {
                        NextState = Intro.Servers;
                    }
                    else
                    {
                        GeneralDialogs.ShowError(1851, false);
                        LoginManager.Instance.LoadNewCharacters();
                        result = LoginManager.Instance.RequestCharacters();
                        if (result != WaitResult.Received)
                        {
                            if (result != WaitResult.Cancelled)
                            {
                                GeneralDialogs.ShowError(1852, false);
                            }
                            NextState = Intro.Servers;
                        }
                    }
                    Fill();
                    UpdateButtons();
                }
                return true;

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

            case ControlNotification.ScrollMoved:
                Fill();
                return true;

            case ControlNotification.TableDoubleClicked:
                if (sender == Table.Window)
                {
                    Close();
                    Choice = 1;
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
        if (Table.Window.GetSelection(ref row))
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
                    CharacterSet.CharacterInfo? character = LoginManager.Instance.GetCharacter(characterIndex);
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
                    for (uint oldRow = 1; oldRow < Table.Window.GetRowCount(); oldRow++)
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
        LoadCharacter.Window.SetHasTip(false);
        NewCharacter.Window.SetHasTip(false);
        DeleteCharacter.Window.SetHasTip(false);
        Back.Window.SetHasTip(false);
        MainMenu.Window.SetHasTip(false);
        ServerDetails.Window.SetHasTip(false);
        Motd.Window.SetHasTip(false);
    }

    public void ShowTips()
    {
        LoadCharacter.Window.SetHasTip(true);
        LoadCharacter.Window.GetToolTip().TextId = 2773;
        NewCharacter.Window.SetHasTip(true);
        NewCharacter.Window.GetToolTip().TextId = 2774;
        DeleteCharacter.Window.SetHasTip(true);
        DeleteCharacter.Window.GetToolTip().TextId = 2775;
        Back.Window.SetHasTip(true);
        Back.Window.GetToolTip().TextId = 2772;
        MainMenu.Window.SetHasTip(true);
        MainMenu.Window.GetToolTip().TextId = 2758;
        ServerDetails.Window.SetHasTip(true);
        ServerDetails.Window.GetToolTip().TextId = 2760;
        Motd.Window.SetHasTip(true);
        Motd.Window.GetToolTip().TextId = 2788;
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

    public void UpdateButtons()
    {
        bool any = Selected != Intro.s_noCharacter;
        LoadCharacter.Window.Active = any;
        DeleteCharacter.Window.Active = any;
        LoadCharacter.Window.Enabled = any;
        DeleteCharacter.Window.Enabled = any;

        bool room = LoginManager.Instance.GetCharacterCount() < 5;
        NewCharacter.Window.Active = room;
        NewCharacter.Window.Enabled = room;
    }

    public override bool Handle(int @event)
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
                NextState = Intro.Multiplayer;
            }
            else
            {
                NextState = Intro.Servers;
            }
        }
        return true;
    }

    public void Slide()
    {
        Vector right = new((float)Time, 0.0f, 0.0f);
        Vector left = new((float)(-Time), 0.0f, 0.0f);
        Vector upward = new(0.0f, (float)Time, 0.0f);
        Intro.SetOffset(LoadCharacter.Window, right);
        Intro.SetOffset(NewCharacter.Window, right);
        Intro.SetOffset(DeleteCharacter.Window, right);
        Intro.SetOffset(Back.Window, right);
        Intro.SetOffset(MainMenu.Window, right);
        CharacterBox.Window.MoveTo(CharacterBoxPosition + left * 1.2f);
        MotdBox.Window.MoveTo(MotdBoxPosition + upward);
        ServerDetailsBox.Window.MoveTo(ServerDetailsBoxPosition + right * 1.2f);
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
                Intro.SetOffset(LoadCharacter.Window, none);
                Intro.SetOffset(NewCharacter.Window, none);
                Intro.SetOffset(DeleteCharacter.Window, none);
                Intro.SetOffset(Back.Window, none);
                Intro.SetOffset(MainMenu.Window, none);
                CharacterBox.Window.MoveTo(CharacterBoxPosition);
                MotdBox.Window.MoveTo(MotdBoxPosition);
                ServerDetailsBox.Window.MoveTo(ServerDetailsBoxPosition);
                LoadCharacter.Window.SetFrozen(false);
                NewCharacter.Window.SetFrozen(false);
                DeleteCharacter.Window.SetFrozen(false);
                Back.Window.SetFrozen(false);
                MainMenu.Window.SetFrozen(false);
                ServerDetails.Window.Show();
                Motd.Window.Show();
                Title.Window.Show();
                Table.Window.Show();
                if (LoginManager.Instance.GetCharacterCount() > (int)(Table.Window.GetRowCount() - 1))
                {
                    Scroll.Window.Show();
                }
                else
                {
                    Scroll.Window.Hide();
                }
                ShowTips();
                Time = 2.0;
            }
            if (Time > -0.5 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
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
                LoadCharacter.Window.Hide();
                NewCharacter.Window.Hide();
                DeleteCharacter.Window.Hide();
                Back.Window.Hide();
                MainMenu.Window.Hide();
                ServerDetails.Window.Hide();
                Motd.Window.Hide();
                Title.Window.Hide();
                CharacterBox.Window.Hide();
                MotdBox.Window.Hide();
                ServerDetailsBox.Window.Hide();
                Closing = false;
                switch (Choice)
                {
                    case unchecked((uint)-2):
                        ListServer.Disconnect();
                        NextState = Intro.Menu;
                        break;

                    case 2:
                    {
                        s_createCharacter.Request = new NewCharacterRequest();
                        NewCharacterOptions.Faction from = LoginManager.Instance.GetNewCharacters()[0];
                        s_createCharacter.Request.Nickname = from.Id;
                        s_createCharacter.Request.Base = from.Bases.Min;
                        s_createCharacter.Request.Package = from.Packages.Min;
                        s_createCharacter.Request.Pilot = from.Pilots.Min;
                        NextState = Intro.NewCharacter;
                        break;
                    }

                    case 1:
                        Gone = true;
                        break;

                    default:
                        ListServer.Disconnect();
                        NextState = Intro.Multiplayer;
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
                if (Table.Window.GetSelection(ref row))
                {
                    PageCharacterSelect.CharacterRowData? data = RowData(row);
                    if (data != null)
                    {
                        Loading = true;
                        Selected = data.Id;
                        NextState = Intro.StartingGame;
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
        Motd.Window.Clear();
        Motd.Window.Append(new JustifyNode(TextJustify.Center));
        Motd.Window.Append(new StyleNode(RichTextStyle.CenteredHeading));
        Motd.Window.Append(new RdlReferenceNode(MotdHeading));
        Motd.Window.Append(new ParagraphNode());
        Motd.Window.Append(new JustifyNode(TextJustify.Left));
        Motd.Window.Append(new StyleNode(RichTextStyle.Body));
        Motd.Window.Append(Chat.GetMessageOfTheDay());
    }

    public void Close()
    {
        Closing = true;
        Time = 0.0;
        LoadCharacter.Window.Enabled = false;
        NewCharacter.Window.Enabled = false;
        DeleteCharacter.Window.Enabled = false;
        Back.Window.Enabled = false;
        MainMenu.Window.Enabled = false;
        LoadCharacter.Window.SetFrozen(true);
        NewCharacter.Window.SetFrozen(true);
        DeleteCharacter.Window.SetFrozen(true);
        Back.Window.SetFrozen(true);
        MainMenu.Window.SetFrozen(true);
        ServerDetails.Window.Hide();
        Motd.Window.Hide();
        Title.Window.Hide();
        Table.Window.Hide();
        Scroll.Window.Hide();
        InterfaceSound.Play(InterfaceSound.MotionSwish);
        HideTips();
    }

    public CharacterId Character = new();

    public UIPage.PageLoader Loader = new();

    public int NextState;

    public UIPage.WindowReference<UIFastTable> Table = new();

    public UIPage.WindowReference<UIScroll> Scroll = new();

    public UIPage.WindowReference<UITextMessageButton> LoadCharacter = new();

    public UIPage.WindowReference<UITextMessageButton> NewCharacter = new();

    public UIPage.WindowReference<UITextMessageButton> DeleteCharacter = new();

    public UIPage.WindowReference<UITextMessageButton> Back = new();

    public UIPage.WindowReference<UITextMessageButton> MainMenu = new();

    public UIPage.WindowReference<Window3D> CharacterBox = new();

    public UIPage.WindowReference<Window3D> MotdBox = new();

    public UIPage.WindowReference<Window3D> ServerDetailsBox = new();

    public UIPage.WindowReference<RichTextWindow> Title = new();

    public UIPage.WindowReference<RichTextWindow> ServerDetails = new();

    public UIPage.WindowReference<RichTextWindow> Motd = new();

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

    public uint Choice;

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

    internal static int CompareCharacterNames(CharacterSet.CharacterInfo? left, CharacterSet.CharacterInfo? right)
    {
        return AsciiLowerCaseComparer.Instance.Compare(left.Name, right.Name);
    }

    internal static int CompareCharacterShips(CharacterSet.CharacterInfo? left, CharacterSet.CharacterInfo? right)
    {
        RenderDisplayList second = Chat.GetShipName(right.ShipArchetype);
        RenderDisplayList first = Chat.GetShipName(left.ShipArchetype);
        return Game.Common.RichTextLayout.CompareText(first, second, false);
    }

    internal static int CompareCharacterSystems(CharacterSet.CharacterInfo? left, CharacterSet.CharacterInfo? right)
    {
        RenderDisplayList second = Chat.GetSystemName(right.System);
        RenderDisplayList first = Chat.GetSystemName(left.System);
        return Game.Common.RichTextLayout.CompareText(first, second, false);
    }

    internal static int CompareCharacterValues(uint left, uint right)
    {
        return (int)(left - right);
    }

    public const int PageButtonBack = 1001;

    public const int PageButtonMainMenu = 1002;

    public const int PageButtonNew = 0x3001;

    internal static readonly float[] s_characterColumns = new float[] { 0.0f, 0.22849f, 0.316979f, 0.413802f, 0.640625f };

    internal static readonly uint[] s_characterHeadings = new uint[] { 0xAF1, 0x6002F, 0xAF2, 0x6004A, 0x60049 };

    internal static readonly uint[] s_characterTips = new uint[] { 0xAD2, 0x1B64, 0xAD3, 0x1B65, 0x1B66 };

    internal static Liberty.Client.Interface.NewCharacter s_createCharacter = new();
}
