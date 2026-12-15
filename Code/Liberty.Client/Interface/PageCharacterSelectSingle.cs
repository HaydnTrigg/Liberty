using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class PageCharacterSelectSingle : UIPage.MasterWindow
{
    public const int Lines = 20;

    public PageCharacterSelectSingle() : base(null)
    {
        Description = Loader.GetPage();
        Gone = false;
        LoadNow = false;
        NextState = IntroState.None;
        Time = 1.0;
        Closing = false;
        Choice = SavedGamePageChoice.None;
    }

    public override void OnClose()
    {
        Active = false;
        Visible = false;
        Intro.CloseChildren(this);
        base.OnClose();
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        _controls = null;
    }

    public Window3D[] PageWindows()
    {
        return [Controls.Money, Controls.Rank, Controls.Location, Controls.Ship, Controls.LoadCharacter, Controls.DeleteCharacterButton, Controls.MainMenu,
            Controls.Scroll, Controls.Descriptions, Controls.Times, Controls.MoneyLabel, Controls.RankLabel, Controls.LocationLabel, Controls.ShipLabel,
            Controls.Title];
    }

    public void ShowNone()
    {
        RenderDisplayList none = new();
        RichText.Read("-", 1, none, false);
        foreach (RichTextWindow window in new RichTextWindow[] { Controls.Ship, Controls.Money, Controls.Rank, Controls.Location })
        {
            window.Clear();
            window.Append(new StyleNode(TextStyle.Label));
            window.Append(none);
        }
    }

    public static void SetLabel(RichTextWindow label, RenderDisplayList text, StringId ids)
    {
        text.Nodes.Clear();
        RichText.ReadInfocard(ids, text);
        label.Clear();
        label.Append(new StyleNode(TextStyle.Label));
        label.Append(new RdlReferenceNode(text));
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, null);
        NextState = IntroState.None;
        _controls = new ControlSet(this);
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        Controls.Scroll.SetColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetHotColors(InterfaceColors.LightBlueAlpha, InterfaceColors.LightBlueAlpha);
        Controls.Scroll.SetPage(Lines);
        Controls.Scroll.SetStep(1.0f);
        Controls.LoadCharacter.SetOutline(false);
        Controls.DeleteCharacterButton.SetOutline(false);
        Controls.MainMenu.SetOutline(false);
        Asking = false;
        Loading = false;
        Time = -2.0;
        LoginManager.Instance.LoadNewCharacters();
        if (LoginManager.Instance.RequestCharacters() == WaitResult.Received)
        {
            Fill();
        }

        Controls.Ship.Clear();
        Controls.LoadCharacter.Show();
        Controls.DeleteCharacterButton.Show();
        Controls.MainMenu.Show();
        Controls.Descriptions.Frame = false;
        Controls.Descriptions.Grid = true;
        Controls.Times.Frame = false;
        Controls.Times.Grid = true;
        Show(null);
        foreach (Window3D window in PageWindows())
        {
            window.Hide();
        }

        SetLabel(Controls.MoneyLabel, MoneyText, ResourceStrings.IdsCreditsLabel);
        SetLabel(Controls.RankLabel, RankText, ResourceStrings.IdsLevelLabel);
        SetLabel(Controls.LocationLabel, LocationText, ResourceStrings.IdsLocationLabel);
        SetLabel(Controls.ShipLabel, ShipText, ResourceStrings.IdsShipLabel);
        TitleText.Nodes.Clear();
        RichText.ReadInfocard(ResourceStrings.IdsLoadGame, TitleText);
        Controls.Title.Clear();
        Controls.Title.Append(new StyleNode(TextStyle.Title));
        Controls.Title.Append(new RdlReferenceNode(TitleText));

        ShowNone();
        Controls.Descriptions.Lines = Lines;
        Controls.Times.Lines = Lines;
        return true;
    }

    public void UpdateScroll()
    {
        if (Controls.Descriptions.Count - Lines < 1)
        {
            Controls.Scroll.Hide();
        }
        else
        {
            Controls.Scroll.Show();
        }
    }

    public static void SetValue(RichTextWindow window, string text)
    {
        RenderDisplayList list = new();
        RichText.ReadText(text, (uint)text.Length, list, false);
        window.Append(new StyleNode(TextStyle.Label));
        window.Append(list);
    }

    public void Show(CharacterSet.CharacterInfo? character)
    {
        if (character == null)
        {
            ShowNone();
            Controls.LoadCharacter.Active = false;
            Controls.DeleteCharacterButton.Active = false;
            Controls.LoadCharacter.Enabled = false;
            Controls.DeleteCharacterButton.Enabled = false;
            return;
        }

        Controls.Money.Clear();
        SetValue(Controls.Money, ((int)character.Money).ToString(CultureInfo.InvariantCulture));

        Controls.Rank.Clear();
        SetValue(Controls.Rank, ((int)character.Rank).ToString(CultureInfo.InvariantCulture));

        Controls.Ship.Clear();
        if (character.ShipArchetype != ArchetypeId.None)
        {
            Archetype.Ship? shipArchetype = Archetype.GetShip(character.ShipArchetype);
            if (shipArchetype != null)
            {
                string name = "";
                if (ResourceStrings.Load(shipArchetype.IdsName, ref name, 128) == 0)
                {
                    name = "";
                }
                SetValue(Controls.Ship, name);
            }
        }

        Universe.StarSystem? system = Universe.GetSystem(character.System);
        Controls.Location.Clear();
        if (system != null)
        {
            WString name = new();
            WString.AssignResource(name, system.GetName());
            string nameText = name.RequiredText;
            RichTextWindow window = Controls.Location;
            SetValue(window, nameText);
        }

        Controls.LoadCharacter.Active = true;
        Controls.DeleteCharacterButton.Active = true;
        Controls.LoadCharacter.Enabled = true;
        Controls.DeleteCharacterButton.Enabled = true;
    }

    public void Close(SavedGamePageChoice choice)
    {
        foreach (Window3D window in PageWindows())
        {
            window.Hide();
        }
        foreach (StaticControl frame in Frames)
        {
            frame.Show();
        }
        Controls.Descriptions.Selectable = false;
        Controls.Times.Selectable = false;
        Controls.LoadCharacter.Enabled = false;
        Controls.DeleteCharacterButton.Enabled = false;
        Controls.MainMenu.Enabled = false;
        this.Choice = choice;
        Closing = true;
        Time = 0.0;
        InterfaceSound.Play(InterfaceSoundId.MotionSwish);
    }

    public void SetAsking(bool value)
    {
        Asking = value;
        foreach (Window3D window in new Window3D[] { Controls.Scroll, Controls.Descriptions, Controls.Times, Controls.MainMenu,
            Controls.LoadCharacter, Controls.DeleteCharacterButton })
        {
            window.Active = !value;
        }
        Controls.MainMenu.Enabled = !value;
        Controls.LoadCharacter.Enabled = !value;
        Controls.DeleteCharacterButton.Enabled = !value;
    }

    public CharacterSet.CharacterInfo? SelectedCharacter()
    {
        return Controls.Descriptions.GetValue(Controls.Descriptions.Selected);
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            switch ((SavedGamePageButton)value)
            {
                case SavedGamePageButton.Load:
                    if (!Closing)
                    {
                        Close(SavedGamePageChoice.Load);
                    }
                    return true;

                case SavedGamePageButton.Delete:
                    if (Asking)
                    {
                        SetAsking(false);
                        if (Controls.Descriptions.Selected != -1)
                        {
                            CharacterId id = Require(SelectedCharacter()).Id;
                            DeleteCharacter(id);
                        }
                    }
                    else
                    {
                        SetAsking(true);
                        if (Controls.Descriptions.Selected != -1)
                        {
                            NeuroNetLoadSave.ConfirmDelete(this, NeuroNetLoadSave.GetDescription(Require(SelectedCharacter())), null);
                        }
                    }
                    return true;

                case SavedGamePageButton.MainMenu:
                    if (!Closing)
                    {
                        Close(SavedGamePageChoice.MainMenu);
                    }
                    return true;

                case SavedGamePageButton.Cancelled:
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
            case WindowCommand.ItemClicked:
                Controls.Descriptions.SetSelected(value);
                Controls.Times.SetSelected(value);
                Show(Controls.Descriptions.GetValue(value));
                return false;

            case WindowCommand.ConfirmDeclined:
                HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)SavedGamePageButton.Cancelled);
                return true;

            case WindowCommand.ConfirmAccepted:
                HandleCommand(WindowCommand.TextMessageButtonClicked, null, (int)SavedGamePageButton.Delete);
                return true;

            case WindowCommand.ItemDoubleClicked:
                if (Controls.Descriptions.Selected != -1 && !Closing)
                {
                    Close(SavedGamePageChoice.Load);
                }
                return true;

            case WindowCommand.ScrollMoved:
                Controls.Descriptions.Top = FloatToInt(Controls.Scroll.GetScrollValue());
                Controls.Times.Top = FloatToInt(Controls.Scroll.GetScrollValue());
                return true;
        }
        return false;
    }

    public void DeleteCharacter(in CharacterId id)
    {
        Controls.Descriptions.Count = 0;
        Controls.Times.Count = 0;
        Controls.Scroll.SetRange(0.0f, 0.0f);
        WaitResult result = LoginManager.Instance.DestroyCharacter(id);
        if (result == WaitResult.Received)
        {
            Controls.Descriptions.SetSelected(-1);
            Controls.Times.SetSelected(-1);
            float first = 0;
            float last = 0;
            Controls.Scroll.GetRange(ref first, ref last);
            Controls.Scroll.SetRange(first, last - 1.0f);
            Show(null);
        }
        else if (result == WaitResult.Cancelled)
        {
            NextState = IntroState.Servers;
        }
        else
        {
            GeneralDialogs.ShowError(ResourceStrings.IdsCharacterDestroyFailed, false);
            Time = -2.0;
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
    }

    public void Fill()
    {
        Controls.Descriptions.Count = 0;
        Controls.Times.Count = 0;
        Controls.Scroll.SetPage(Lines);
        Controls.Scroll.SetStep(1.0f);
        Controls.Scroll.Show();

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
            Controls.Descriptions.Add(description, character);
            Controls.Times.Add(time, character);
            shown++;
        }

        Controls.Scroll.SetRange(0.0f, (float)shown);
        Controls.Scroll.SetPage(Lines);
        Controls.Scroll.SetStep(1.0f);
        Controls.Scroll.SetScrollValue(0.0f);
        UpdateScroll();
        Controls.Descriptions.Top = FloatToInt(Controls.Scroll.GetScrollValue());
        Controls.Times.Top = FloatToInt(Controls.Scroll.GetScrollValue());
    }

    public void ShowWindows()
    {
        foreach (Window3D window in PageWindows())
        {
            if (window != _controls?.Scroll)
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
        if (Controls.Descriptions.MouseOver != -1)
        {
            over = Controls.Descriptions.MouseOver;
        }
        if (Controls.Times.MouseOver != -1)
        {
            over = Controls.Times.MouseOver;
        }
        Controls.Descriptions.SetBlinkLine(over);
        Controls.Times.SetBlinkLine(over);

        if (Time < 1.0 && !Closing)
        {
            Intro.SlideIn(ref Time, 1.3);
            Slide();
            if (Time > 0.0)
            {
                BigBox.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                SmallBox.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                ShowWindows();
                foreach (StaticControl frame in Frames)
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
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
        }
        else if (Closing)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Slide();
            if (Time < -0.5)
            {
                foreach (StaticControl frame in Frames)
                {
                    frame.Hide();
                }
                Closing = false;
                if (Choice == SavedGamePageChoice.Load)
                {
                    Gone = true;
                }
                else
                {
                    NextState = IntroState.Menu;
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
                    NextState = IntroState.StartingGame;
                }
            }
        }
    }

    public override bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.Cancel && !Closing)
        {
            NextState = IntroState.Menu;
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

    public IntroState NextState;

    public ControlSet Controls => _controls ?? throw new InvalidOperationException("The page is not set up.");

    private ControlSet? _controls;

    public sealed class ControlSet(PageCharacterSelectSingle page)
    {
        public readonly RichTextWindow Ship = page.RequireWindow<RichTextWindow>("CharacterShip");

        public readonly UITextMessageButton LoadCharacter = page.RequireWindow<UITextMessageButton>("LoadCharacter");

        public readonly UITextMessageButton DeleteCharacterButton = page.RequireWindow<UITextMessageButton>("DeleteCharacter");

        public readonly UITextMessageButton MainMenu = page.RequireWindow<UITextMessageButton>("MainMenu");

        public readonly RichTextWindow Money = page.RequireWindow<RichTextWindow>("CharacterMoney");

        public readonly RichTextWindow Rank = page.RequireWindow<RichTextWindow>("CharacterRank");

        public readonly RichTextWindow Location = page.RequireWindow<RichTextWindow>("CharacterLocation");

        public readonly UIScroll Scroll = page.RequireWindow<UIScroll>("CharScroll");

        public readonly UIListBox Descriptions = page.RequireWindow<UIListBox>("CharSelDesc");

        public readonly UIListBox Times = page.RequireWindow<UIListBox>("CharSelTime");

        public readonly RichTextWindow MoneyLabel = page.RequireWindow<RichTextWindow>("MoneyLabel");

        public readonly RichTextWindow RankLabel = page.RequireWindow<RichTextWindow>("RankLabel");

        public readonly RichTextWindow LocationLabel = page.RequireWindow<RichTextWindow>("LocationLabel");

        public readonly RichTextWindow ShipLabel = page.RequireWindow<RichTextWindow>("ShipLabel");

        public readonly RichTextWindow Title = page.RequireWindow<RichTextWindow>("ScreenTitle");
    }

    public StaticControl[] Frames = new StaticControl[3];

    public StaticControl BigBox { get => field ?? throw new InvalidOperationException("The page is not loaded."); private set; }

    public StaticControl SmallBox { get => field ?? throw new InvalidOperationException("The page is not loaded."); private set; }

    public double Time;

    public bool Closing;

    public SavedGamePageChoice Choice;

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

    internal static StaticControl CreateFrame(Window3D parent, string name, string model, in Vector position)
    {
        StaticControl frame = WindowManager.RequireNewWindow<StaticControl>(name, "StaticControl", parent);
        frame.Initialize(model, position, null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, 0);
        return frame;
    }
}
