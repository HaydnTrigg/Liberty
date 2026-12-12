using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class PageCharacterSelectSingle : UIPage.MasterWindow
{
    public const int Lines = 20;

    public PageCharacterSelectSingle() : base(null)
    {
        Description = Loader.GetPage();
        Gone = false;
        LoadNow = false;
        NextState = Intro.None;
        Time = 1.0;
        Closing = false;
        Choice = -1;
    }

    public override void OnClose()
    {
        Active = false;
        Visible = false;
        Intro.CloseChildren(this);
        base.OnClose();
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        Ship.CopyFrom(null);
        LoadCharacter.CopyFrom(null);
        DeleteCharacterButton.CopyFrom(null);
        MainMenu.CopyFrom(null);
        Money.CopyFrom(null);
        Rank.CopyFrom(null);
        Location.CopyFrom(null);
        Scroll.CopyFrom(null);
        Descriptions.CopyFrom(null);
        Times.CopyFrom(null);
        MoneyLabel.CopyFrom(null);
        RankLabel.CopyFrom(null);
        LocationLabel.CopyFrom(null);
        ShipLabel.CopyFrom(null);
        Title.CopyFrom(null);
    }

    public Window3D?[] PageWindows()
    {
        return [Money.Window, Rank.Window, Location.Window, Ship.Window, LoadCharacter.Window, DeleteCharacterButton.Window, MainMenu.Window,
            Scroll.Window, Descriptions.Window, Times.Window, MoneyLabel.Window, RankLabel.Window, LocationLabel.Window, ShipLabel.Window,
            Title.Window];
    }

    public void ShowNone()
    {
        RenderDisplayList none = new();
        RichText.Read("-", 1, none, false);
        foreach (RichTextWindow? window in new RichTextWindow?[] { Ship.Window, Money.Window, Rank.Window, Location.Window })
        {
            window.Clear();
            window.Append(new StyleNode(RichTextStyle.Label));
            window.Append(none);
        }
    }

    public static void SetLabel(RichTextWindow? label, RenderDisplayList text, uint ids)
    {
        text.Nodes.Clear();
        RichText.ReadInfocard(ids, text);
        label.Clear();
        label.Append(new StyleNode(RichTextStyle.Label));
        label.Append(new RdlReferenceNode(text));
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        base.Setup(parent, 0);
        NextState = Intro.None;
        Ship.CopyFrom(Find("CharacterShip"));
        LoadCharacter.CopyFrom(Find("LoadCharacter"));
        DeleteCharacterButton.CopyFrom(Find("DeleteCharacter"));
        MainMenu.CopyFrom(Find("MainMenu"));
        Money.CopyFrom(Find("CharacterMoney"));
        Rank.CopyFrom(Find("CharacterRank"));
        Location.CopyFrom(Find("CharacterLocation"));
        Scroll.CopyFrom(Find("CharScroll"));
        Descriptions.CopyFrom(Find("CharSelDesc"));
        Times.CopyFrom(Find("CharSelTime"));
        MoneyLabel.CopyFrom(Find("MoneyLabel"));
        RankLabel.CopyFrom(Find("RankLabel"));
        LocationLabel.CopyFrom(Find("LocationLabel"));
        ShipLabel.CopyFrom(Find("ShipLabel"));
        Title.CopyFrom(Find("ScreenTitle"));
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        Scroll.Window.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Scroll.Window.SetPage(Lines);
        Scroll.Window.SetStep(1.0f);
        LoadCharacter.Window.SetOutline(false);
        DeleteCharacterButton.Window.SetOutline(false);
        MainMenu.Window.SetOutline(false);
        Asking = false;
        Loading = false;
        Time = -2.0;
        LoginManager.Instance.LoadNewCharacters();
        if (LoginManager.Instance.RequestCharacters() == WaitResult.Received)
        {
            Fill();
        }

        Ship.Window.Clear();
        LoadCharacter.Window.Show();
        DeleteCharacterButton.Window.Show();
        MainMenu.Window.Show();
        Descriptions.Window.Frame = false;
        Descriptions.Window.Grid = true;
        Times.Window.Frame = false;
        Times.Window.Grid = true;
        Show(null);
        foreach (Window3D? window in PageWindows())
        {
            window.Hide();
        }

        SetLabel(MoneyLabel.Window, MoneyText, 1428);
        SetLabel(RankLabel.Window, RankText, 1516);
        SetLabel(LocationLabel.Window, LocationText, 1427);
        SetLabel(ShipLabel.Window, ShipText, 1425);
        TitleText.Nodes.Clear();
        RichText.ReadInfocard(1269, TitleText);
        Title.Window.Clear();
        Title.Window.Append(new StyleNode(RichTextStyle.Title));
        Title.Window.Append(new RdlReferenceNode(TitleText));

        ShowNone();
        Descriptions.Window.Lines = Lines;
        Times.Window.Lines = Lines;
        return true;
    }

    public void UpdateScroll()
    {
        if (Descriptions.Window.Count - Lines < 1)
        {
            Scroll.Window.Hide();
        }
        else
        {
            Scroll.Window.Show();
        }
    }

    public static void SetValue(RichTextWindow? window, string? text)
    {
        RenderDisplayList list = new();
        RichText.ReadText(text, (uint)text.Length, list, false);
        window.Append(new StyleNode(RichTextStyle.Label));
        window.Append(list);
    }

    public void Show(CharacterSet.CharacterInfo? character)
    {
        if (character == null)
        {
            ShowNone();
            LoadCharacter.Window.Active = false;
            DeleteCharacterButton.Window.Active = false;
            LoadCharacter.Window.Enabled = false;
            DeleteCharacterButton.Window.Enabled = false;
            return;
        }

        Money.Window.Clear();
        SetValue(Money.Window, ((int)character.Money).ToString(CultureInfo.InvariantCulture));

        Rank.Window.Clear();
        SetValue(Rank.Window, ((int)character.Rank).ToString(CultureInfo.InvariantCulture));

        Ship.Window.Clear();
        if (character.ShipArchetype != 0)
        {
            Archetype.Ship? shipArchetype = Archetype.GetShip(character.ShipArchetype);
            if (shipArchetype != null)
            {
                string name = "";
                if (ResourceStrings.Load(shipArchetype.IdsName, ref name, 128) == 0)
                {
                    name = "";
                }
                SetValue(Ship.Window, name);
            }
        }

        Universe.StarSystem? system = Universe.GetSystem(character.System);
        Location.Window.Clear();
        if (system != null)
        {
            WString name = new();
            WString.AssignResource(name, system.GetName());
            string? nameText = name.ToString();
            RichTextWindow? window = Location.Window;
            SetValue(window, nameText);
        }

        LoadCharacter.Window.Active = true;
        DeleteCharacterButton.Window.Active = true;
        LoadCharacter.Window.Enabled = true;
        DeleteCharacterButton.Window.Enabled = true;
    }

    public void Close(int choice)
    {
        foreach (Window3D? window in PageWindows())
        {
            window.Hide();
        }
        foreach (StaticControl? frame in Frames)
        {
            frame.Show();
        }
        Descriptions.Window.Selectable = false;
        Times.Window.Selectable = false;
        LoadCharacter.Window.Enabled = false;
        DeleteCharacterButton.Window.Enabled = false;
        MainMenu.Window.Enabled = false;
        this.Choice = choice;
        Closing = true;
        Time = 0.0;
        InterfaceSound.Play(InterfaceSound.MotionSwish);
    }

    public void SetAsking(bool value)
    {
        Asking = value;
        foreach (Window3D? window in new Window3D?[] { Scroll.Window, Descriptions.Window, Times.Window, MainMenu.Window,
            LoadCharacter.Window, DeleteCharacterButton.Window })
        {
            window.Active = !value;
        }
        MainMenu.Window.Enabled = !value;
        LoadCharacter.Window.Enabled = !value;
        DeleteCharacterButton.Window.Enabled = !value;
    }

    public CharacterSet.CharacterInfo? SelectedCharacter()
    {
        return (CharacterSet.CharacterInfo?)Descriptions.Window.GetValue(Descriptions.Window.Selected);
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            switch (value)
            {
                case Intro.PageButtonLoad:
                    if (!Closing)
                    {
                        Close(1);
                    }
                    return true;

                case Intro.PageButtonDelete:
                    if (Asking)
                    {
                        SetAsking(false);
                        if (Descriptions.Window.Selected != -1)
                        {
                            CharacterId id = SelectedCharacter().Id;
                            DeleteCharacter(id);
                        }
                    }
                    else
                    {
                        SetAsking(true);
                        if (Descriptions.Window.Selected != -1)
                        {
                            NeuroNetLoadSave.ConfirmDelete(this, NeuroNetLoadSave.GetDescription(SelectedCharacter()), null);
                        }
                    }
                    return true;

                case ControlNotification.TextMessageButtonBack:
                    if (!Closing)
                    {
                        Close(0);
                    }
                    return true;

                case Intro.PageButtonCancelled:
                    if (Asking)
                    {
                        SetAsking(false);
                    }
                    return false;
            }
            return false;
        }

        switch (command)
        {
            case ControlNotification.ListBoxClicked:
                Descriptions.Window.SetSelected(value);
                Times.Window.SetSelected(value);
                Show((CharacterSet.CharacterInfo?)Descriptions.Window.GetValue(value));
                return false;

            case ControlNotification.ConfirmAnswered:
                if (value == 0)
                {
                    HandleCommand(ControlNotification.TextMessageButtonClicked, null, Intro.PageButtonCancelled);
                }
                else if (value == 1)
                {
                    HandleCommand(ControlNotification.TextMessageButtonClicked, null, Intro.PageButtonDelete);
                }
                return true;

            case ControlNotification.ListBoxDoubleClicked:
                if (Descriptions.Window.Selected != -1 && !Closing)
                {
                    Close(1);
                }
                return true;

            case ControlNotification.ScrollMoved:
                Descriptions.Window.Top = FloatToInt(Scroll.Window.GetScrollValue());
                Times.Window.Top = FloatToInt(Scroll.Window.GetScrollValue());
                return true;
        }
        return false;
    }

    public void DeleteCharacter(in CharacterId id)
    {
        Descriptions.Window.Count = 0;
        Times.Window.Count = 0;
        Scroll.Window.SetRange(0.0f, 0.0f);
        int result = LoginManager.Instance.DestroyCharacter(id);
        if (result == WaitResult.Received)
        {
            Descriptions.Window.SetSelected(-1);
            Times.Window.SetSelected(-1);
            float first = 0;
            float last = 0;
            Scroll.Window.GetRange(ref first, ref last);
            Scroll.Window.SetRange(first, last - 1.0f);
            Show(null);
        }
        else if (result == WaitResult.Cancelled)
        {
            NextState = Intro.Servers;
        }
        else
        {
            GeneralDialogs.ShowError(1851, false);
            Time = -2.0;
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
    }

    public void Fill()
    {
        Descriptions.Window.Count = 0;
        Times.Window.Count = 0;
        Scroll.Window.SetPage(Lines);
        Scroll.Window.SetStep(1.0f);
        Scroll.Window.Show();

        int shown = 0;
        uint count = (uint)LoginManager.Instance.GetCharacterCount();
        for (uint characterIndex = 0; characterIndex < count; characterIndex++)
        {
            CharacterSet.CharacterInfo? character = LoginManager.Instance.GetCharacter((int)characterIndex);
            if (character == null || character.IsRestart)
            {
                continue;
            }

            string description = NeuroNetLoadSave.GetDescription(character);
            string time = TextConversions.FileTimeToText((long)((ulong)character.FileTimeHigh << 32 | character.FileTimeLow));
            Descriptions.Window.Add(description, character);
            Times.Window.Add(time, character);
            shown++;
        }

        Scroll.Window.SetRange(0.0f, (float)shown);
        Scroll.Window.SetPage(Lines);
        Scroll.Window.SetStep(1.0f);
        Scroll.Window.SetScrollValue(0.0f);
        UpdateScroll();
        Descriptions.Window.Top = FloatToInt(Scroll.Window.GetScrollValue());
        Times.Window.Top = FloatToInt(Scroll.Window.GetScrollValue());
    }

    public void ShowWindows()
    {
        foreach (Window3D? window in PageWindows())
        {
            if (window != Scroll.Window)
            {
                window.Show();
            }
        }
        UpdateScroll();
    }

    public void Slide()
    {
        for (int frameIndex = 0; frameIndex < 3; frameIndex++)
        {
            double frameX = (2 - frameIndex) * 0.1 + Time;
            Frames[frameIndex].MoveTo(new Vector(frameX > 0.0 ? 0.0f : (float)frameX, 0.0f, 0.0f));
        }
    }

    public void SlideBoxes()
    {
        BigBox.MoveTo(new Vector((float)(Time * -1.5), 0.0f, 0.0f));
        SmallBox.MoveTo(new Vector(0.0f, (float)Time, 0.0f));
    }

    public override void Update()
    {
        UpdateOwn();

        int over = -1;
        if (Descriptions.Window.MouseOver != -1)
        {
            over = Descriptions.Window.MouseOver;
        }
        if (Times.Window.MouseOver != -1)
        {
            over = Times.Window.MouseOver;
        }
        Descriptions.Window.SetBlinkLine(over);
        Times.Window.SetBlinkLine(over);

        if (Time < 1.0 && !Closing)
        {
            Intro.SlideIn(ref Time, 1.3);
            Slide();
            if (Time > 0.0)
            {
                BigBox.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                SmallBox.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                ShowWindows();
                foreach (StaticControl? frame in Frames)
                {
                    frame.Hide();
                }
                Time = 2.0;
            }
            else
            {
                SlideBoxes();
            }
            if (Time > -0.5 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
        }
        else if (Closing)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time < -0.5)
            {
                foreach (StaticControl? frame in Frames)
                {
                    frame.Hide();
                }
                Closing = false;
                if (Choice == 1)
                {
                    Gone = true;
                }
                else
                {
                    NextState = Intro.Menu;
                }
                Time = -2.0;
            }
            else
            {
                SlideBoxes();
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
                CharacterSet.CharacterInfo? character = SelectedCharacter();
                if (character != null)
                {
                    Loading = true;
                    Character = character.Id;
                    NextState = Intro.StartingGame;
                }
            }
        }
    }

    public override bool Handle(int @event)
    {
        if (@event == UserCommand.Cancel && !Closing)
        {
            NextState = Intro.Menu;
            return true;
        }
        return base.Handle(@event);
    }

    private const string LoadFrameModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";

    public bool Load(string? file)
    {
        Frames[0] = CreateFrame(this, "bImg", LoadFrameModel, new Vector(-0.348f, 0.195f, -1.0f));
        Frames[1] = CreateFrame(this, "bImg", LoadFrameModel, new Vector(-0.349f, 0.1105f, -1.0f));
        Frames[2] = CreateFrame(this, "bImg", LoadFrameModel, new Vector(-0.349f, 0.03f, -1.0f));
        BigBox = CreateFrame(this, "bigBox", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box.cmp",
            new Vector(0.02f, -0.02f, -0.98f));
        SmallBox = CreateFrame(this, "smallBox", "Interface\\LoadSave\\FRONT_infowindow.cmp",
            new Vector(-0.35f, -0.197f, -1.0f));
        return Loader.Load(file);
    }

    public UIPage.PageLoader Loader = new();

    public int NextState;

    public UIPage.WindowReference<RichTextWindow> Money = new();

    public UIPage.WindowReference<RichTextWindow> Rank = new();

    public UIPage.WindowReference<RichTextWindow> Location = new();

    public UIPage.WindowReference<RichTextWindow> Ship = new();

    public UIPage.WindowReference<UITextMessageButton> LoadCharacter = new();

    public UIPage.WindowReference<UITextMessageButton> DeleteCharacterButton = new();

    public UIPage.WindowReference<UITextMessageButton> MainMenu = new();

    public UIPage.WindowReference<UIScroll> Scroll = new();

    public UIPage.WindowReference<UIListBox> Descriptions = new();

    public UIPage.WindowReference<UIListBox> Times = new();

    public UIPage.WindowReference<RichTextWindow> MoneyLabel = new();

    public UIPage.WindowReference<RichTextWindow> RankLabel = new();

    public UIPage.WindowReference<RichTextWindow> LocationLabel = new();

    public UIPage.WindowReference<RichTextWindow> ShipLabel = new();

    public UIPage.WindowReference<RichTextWindow> Title = new();

    public StaticControl?[] Frames = new StaticControl?[3];

    public StaticControl? BigBox;

    public StaticControl? SmallBox;

    public double Time;

    public bool Closing;

    public int Choice;

    public CharacterId Character = new();

    public bool Asking;

    public bool Loading;

    public RenderDisplayList MoneyText = new();

    public RenderDisplayList RankText = new();

    public RenderDisplayList LocationText = new();

    public RenderDisplayList ShipText = new();

    public RenderDisplayList TitleText = new();

    public bool Gone;

    public bool LoadNow;

    protected override void Destruct()
    {
        TitleText.Delete();
        ShipText.Delete();
        LocationText.Delete();
        RankText.Delete();
        MoneyText.Delete();
        Loader.Delete();
        base.Destruct();
    }

    internal static StaticControl? CreateFrame(Window3D? parent, string? name, string? model, in Vector position)
    {
        StaticControl? frame = (StaticControl?)WindowManager.CreateWindow(name, "StaticControl", parent, null);
        if (frame != null)
        {
            frame.Initialize(model, position, null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, 0);
        }
        return frame;
    }
}
