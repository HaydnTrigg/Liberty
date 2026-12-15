using System;
using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class PagePilotSelect : UIPage.MasterWindow
{
    public UIPage.PageLoader Loader = new();

    public IntroState NextState;

    public NewCharacter Character;

    public ref NewCharacterRequest Request => ref Character.Request;

    public RenderDisplayList BackText = new();

    public double Time;

    public bool Closing;

    public PilotPageChoice Choice;

    public Vector FramePosition;

    public ControlSet Controls => _controls ?? throw new InvalidOperationException("The page is not set up.");

    private ControlSet? _controls;

    public sealed class ControlSet(PagePilotSelect page)
    {
        public readonly Window3D DataFrame = page.RequireWindow<Window3D>("DataFrame");

        public readonly UIWindowDeform BaseCostume = page.RequireWindow<UIWindowDeform>("BaseCostume");

        public readonly UITextMessageButton Back = page.RequireWindow<UITextMessageButton>("Back");

        public readonly UITextMessageButton SelectShip = page.RequireWindow<UITextMessageButton>("SelectShip");

        public readonly UITextEdit CharacterName = page.RequireWindow<UITextEdit>("CharacterName");

        public readonly UIRichTextWindow StartingDescription = page.RequireWindow<UIRichTextWindow>("StartingDesc");

        public readonly UIRichTextWindow Title = page.RequireWindow<UIRichTextWindow>("Title");

        public readonly UIRichTextWindow NameLabel = page.RequireWindow<UIRichTextWindow>("NameLabel");
    }

    public RenderDisplayList NameLabelText = new();

    public RenderDisplayList BaseHeading = new();

    public RenderDisplayList ShipHeading = new();

    public RenderDisplayList MoneyHeading = new();

    public RenderDisplayList PackageText = new();

    public RenderDisplayList TitleText = new();

    public PagePilotSelect(NewCharacter character) : base(null)
    {
        this.Character = character;
        Description = Loader.GetPage();
        NextState = IntroState.None;
    }

    protected override void Destruct()
    {
        TitleText.Delete();
        PackageText.Delete();
        MoneyHeading.Delete();
        ShipHeading.Delete();
        BaseHeading.Delete();
        NameLabelText.Delete();
        BackText.Delete();
        Loader.Delete();
        base.Destruct();
    }

    public IntroState GetNext()
    {
        return NextState;
    }

    public bool Load(string? filename)
    {
        if (Loader.Load(filename))
        {
            Setup(null, null);
            return true;
        }
        return false;
    }

    public bool IsDone()
    {
        return NextState != IntroState.None;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        base.OnClose();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        base.Setup(parent, null);
        NextState = IntroState.None;

        _controls = new ControlSet(this);
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        Controls.CharacterName.Tip.TextId = IdsNameTip;
        Controls.Back.Tip.TextId = IdsBackTip;
        Controls.SelectShip.Tip.TextId = IdsSelectTip;

        ReadText(IdsBack, BackText);
        ReadText(IdsNameLabel, NameLabelText);
        ReadText(IdsBaseHeading, BaseHeading);
        ReadText(IdsShipHeading, ShipHeading);
        ReadText(IdsMoneyHeading, MoneyHeading);
        ReadText(IdsTitle, TitleText);

        Controls.NameLabel.Append(new JustifyNode(TextJustify.Center));
        Controls.NameLabel.Append(new StyleNode(TextStyle.Text));
        Controls.NameLabel.Append(new RdlReferenceNode(NameLabelText));

        Controls.Title.Clear();
        Controls.Title.Append(new StyleNode(TextStyle.Title));
        Controls.Title.Append(new RdlReferenceNode(TitleText));

        Controls.BaseCostume.Distance = -6.0f;
        Controls.BaseCostume.FloorHeight = -0.9f;
        int width = WindowManager.Camera.Pane.Right - WindowManager.Camera.Pane.Left;
        EngineCamera camera = Controls.BaseCostume.Camera;
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        camera.SetFovX((pane.Right - pane.Left) * WindowManager.Camera.FovX / width);
        camera.SetClip(1.0f, 100.0f);

        Controls.Back.Text.Nodes.Clear();
        Controls.Back.Text.Nodes.Add(new RdlEntry(new RdlReferenceNode(BackText)));
        Controls.Back.Rebuild();

        Controls.StartingDescription.SetAutoScrollBar(true);
        UpdateText();

        Controls.CharacterName.Focus();
        Controls.CharacterName.SetMaxLength(NewCharacterRequest.MaxNameLength);
        Controls.CharacterName.AddFilterCharacters(NameInvalidCharacters, NameInvalidCharacters.Length + 1);
        Controls.CharacterName.SetUseStyle(true);
        Controls.CharacterName.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        Controls.CharacterName.GetPrefix().Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        Controls.CharacterName.GetPrefix().Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
        Controls.CharacterName.SetOutline(true);
        Controls.CharacterName.SetOutlineColor(InterfaceColors.LightBlueAlpha);
        Controls.CharacterName.SetVerticalAlign(RichTextAlignment.Center);
        Controls.CharacterName.SetWrap(false);

        Time = -1.0;
        Choice = PilotPageChoice.None;
        Closing = false;
        FramePosition = Controls.DataFrame.Transform.Translation;

        Controls.CharacterName.Hide();
        Controls.BaseCostume.Hide();
        Controls.NameLabel.Hide();
        Controls.StartingDescription.Hide();
        Controls.Title.Hide();
        Controls.Back.SetFrozen(true);
        Controls.SelectShip.SetFrozen(true);
        return true;
    }

    public void UpdateText()
    {
        Controls.CharacterName.ResetText(Request.Name);

        Controls.StartingDescription.Clear();
        Controls.StartingDescription.Append(new StyleNode(TextStyle.CenteredHeading));
        Controls.StartingDescription.Append(new RdlReferenceNode(BaseHeading));
        Controls.StartingDescription.Append(new ParagraphNode());
        Controls.StartingDescription.Append(new StyleNode(TextStyle.Text));
        Controls.StartingDescription.Append(new JustifyNode(TextJustify.Center));
        Controls.StartingDescription.Append(new RdlReferenceNode(Chat.GetBaseName(Request.Base)));
        Controls.StartingDescription.Append(new ParagraphNode());
        Controls.StartingDescription.Append(new ParagraphNode());

        NewCharacterOptions.Package? package = NewCharacterOptions.TheDatabase.FindPackage(Request.Package);
        if (package != null)
        {
            Controls.StartingDescription.Append(new StyleNode(TextStyle.CenteredHeading));
            Controls.StartingDescription.Append(new RdlReferenceNode(MoneyHeading));
            Controls.StartingDescription.Append(new ParagraphNode());
            Controls.StartingDescription.Append(new StyleNode(TextStyle.Text));
            Controls.StartingDescription.Append(new JustifyNode(TextJustify.Center));
            string money = package.Money.ToString(CultureInfo.InvariantCulture);
            Controls.StartingDescription.Append(new TextNode(money, -1));
            Controls.StartingDescription.Append(new ParagraphNode());
            Controls.StartingDescription.Append(new ParagraphNode());

            Controls.StartingDescription.Append(new StyleNode(TextStyle.CenteredHeading));
            Controls.StartingDescription.Append(new RdlReferenceNode(ShipHeading));
            Controls.StartingDescription.Append(new ParagraphNode());
            Controls.StartingDescription.Append(new StyleNode(TextStyle.Text));
            Controls.StartingDescription.Append(new JustifyNode(TextJustify.Center));
            Controls.StartingDescription.Append(new RdlReferenceNode(Chat.GetShipName(Archetype.GetShipId(new IdString(package.Ship)))));
            Controls.StartingDescription.Append(new ParagraphNode());
            Controls.StartingDescription.Append(new ParagraphNode());

            PackageText.Nodes.Clear();
            if (RichText.ReadInfocard(package.DescriptionStringId, PackageText))
            {
                Controls.StartingDescription.Append(new StyleNode(TextStyle.Text));
                Controls.StartingDescription.Append(new JustifyNode(TextJustify.Left));
                Controls.StartingDescription.Append(new RdlReferenceNode(PackageText));
            }
        }

        NewCharacterOptions.Pilot? pilot = NewCharacterOptions.TheDatabase.FindPilot(Request.Pilot);
        if (pilot != null)
        {
            Controls.BaseCostume.SetCostume(pilot.BaseCostume);
            RestartAnimations(Controls.BaseCostume.Character, pilot.BodyAnims);
        }
        else
        {
            GameLog.Warning("Failed to retrieve pilot information.");
        }
    }

    public void Create()
    {
        ReadName(Controls.CharacterName, Request);
        if (Request.Name.Length == 0)
        {
            return;
        }

        switch (LoginManager.Instance.CreateNewCharacter(Request))
        {
            case WaitResult.Received:
                Choice = PilotPageChoice.Created;
                Closing = true;
                SlideOut();
                break;

            case WaitResult.NameTaken:
                GeneralDialogs.ShowError(IdsNameInUse, false);
                break;

            default:
                Choice = PilotPageChoice.Failed;
                Closing = true;
                SlideOut();
                break;
        }
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.SelectItem);
            ReadName(Controls.CharacterName, Request);
            switch ((PilotPageButton)value)
            {
                case PilotPageButton.Back:
                    Choice = PilotPageChoice.Back;
                    SlideOut();
                    return true;

                case PilotPageButton.Next:
                    Create();
                    return true;
            }
            return false;
        }

        switch (command)
        {
            case WindowCommand.EditCancelled:
                Choice = PilotPageChoice.Back;
                SlideOut();
                return true;

            case WindowCommand.EditEntered:
                Create();
                return true;
        }
        return false;
    }

    public override bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.Cancel)
        {
            Choice = PilotPageChoice.Back;
            SlideOut();
            return true;
        }
        return base.Handle(@event);
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (mouseEvent.Type == WindowEventType.Pressed)
        {
            Controls.CharacterName.Unfocus(false);
            if (Controls.CharacterName.HitTest(WindowManager.GetMousePosition()))
            {
                Controls.CharacterName.Focus();
            }
        }
        return false;
    }

    public override void Update()
    {
        Controls.SelectShip.Active = Controls.CharacterName.HasText();
        Controls.SelectShip.Enabled = Controls.SelectShip.Active;

        if (Time <= 1.0 && !Closing)
        {
            float elapsed = (float)FrameTiming.GetDelta();
            if (elapsed < 0.5)
            {
                Time += elapsed * 1.5;
            }
            if (Time < 0.0)
            {
                Vector left = new Vector((float)Time, 0.0f, 0.0f);
                Vector right = new Vector((float)(-Time), 0.0f, 0.0f);
                Vector down = new Vector(0.0f, (float)Time, 0.0f);
                Controls.Back.SetModelOffset(left);
                Controls.SelectShip.SetModelOffset(right);
                Controls.DataFrame.MoveTo(FramePosition + down);
            }
            else
            {
                Vector none = new Vector(0.0f, 0.0f, 0.0f);
                Controls.Back.SetModelOffset(none);
                Controls.SelectShip.SetModelOffset(none);
                Controls.DataFrame.MoveTo(FramePosition);
                Controls.CharacterName.Show();
                Controls.BaseCostume.Show();
                Controls.NameLabel.Show();
                Controls.StartingDescription.Show();
                Controls.Title.Show();
                Controls.Back.SetFrozen(false);
                Controls.SelectShip.SetFrozen(false);
                Controls.CharacterName.SetHasTip(true);
                Controls.Back.SetHasTip(true);
                Controls.SelectShip.SetHasTip(true);
                Time = 2.0;
            }
            if (Time > -0.8 && Time < -0.1)
            {
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
        }

        if (Closing && Choice != PilotPageChoice.None)
        {
            Time -= FrameTiming.GetDelta() * 1.5;
            Vector left = new Vector((float)Time, 0.0f, 0.0f);
            Vector right = new Vector((float)(-Time), 0.0f, 0.0f);
            Vector down = new Vector(0.0f, (float)Time, 0.0f);
            Controls.Back.SetModelOffset(left);
            Controls.SelectShip.SetModelOffset(right);
            Controls.DataFrame.MoveTo(FramePosition + down);
            if (Time <= -0.9)
            {
                switch (Choice)
                {
                    case PilotPageChoice.Failed:
                        NextState = IntroState.Servers;
                        break;

                    case PilotPageChoice.Back:
                    case PilotPageChoice.Created:
                        NextState = IntroState.CharacterMade;
                        break;
                }
                Closing = false;
            }
        }

        base.Update();
    }

    public void SlideOut()
    {
        Closing = true;
        Time = 0.0;
        Controls.CharacterName.Hide();
        Controls.BaseCostume.Hide();
        Controls.NameLabel.Hide();
        Controls.StartingDescription.Hide();
        Controls.Title.Hide();
        Controls.Back.Enabled = false;
        Controls.SelectShip.Enabled = false;
        Controls.Back.SetFrozen(true);
        Controls.SelectShip.SetFrozen(true);
        Controls.CharacterName.SetHasTip(false);
        Controls.Back.SetHasTip(false);
        Controls.SelectShip.SetHasTip(false);
        InterfaceSound.Play(InterfaceSoundId.MotionSwish);
    }

    internal const StringId IdsNameTip = (StringId)0xAD8;

    internal const StringId IdsBackTip = (StringId)0xADC;

    internal const StringId IdsSelectTip = (StringId)0xADD;

    internal const StringId IdsNameInUse = (StringId)0x738;

    internal const StringId IdsBack = (StringId)0x60029;

    internal const StringId IdsNameLabel = (StringId)0x6006C;

    internal const StringId IdsBaseHeading = (StringId)0x6006B;

    internal const StringId IdsShipHeading = (StringId)0x6006E;

    internal const StringId IdsMoneyHeading = (StringId)0x60063;

    internal const StringId IdsTitle = (StringId)0x60034;

    internal const string NameInvalidCharacters = " \t\r\n";

    internal const string Higeneko = "\x3072\x3052\x306D\x3053";

    internal static void ReadName(UITextEdit edit, NewCharacterRequest request)
    {
        string name = request.Name;
        edit.GetText(ref name, NewCharacterRequest.MaxNameLength + 1);
        request.Name = FixedField.Text(name, NewCharacterRequest.MaxNameLength);
        if (string.CompareOrdinal(name, "higeneko") == 0)
        {
            name = Higeneko;
            request.Name = name;
            edit.ResetText(name);
        }
    }

    internal static void ReadText(StringId ids, RenderDisplayList list)
    {
        list.Nodes.Clear();
        RichText.ReadInfocard(ids, list);
        RichText.RemoveLastParagraph(list);
    }

    internal static void PlayAnimations(EngineCharacter character, IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            character.Play(name, 0.0f, 0.0f, 1.0f, new() { Loop = true });
        }
    }

    internal static void RestartAnimations(EngineCharacter character, IEnumerable<string> names)
    {
        PlayAnimations(character, names);
        character.Advance(0.1f);
        character.Stop();
        PlayAnimations(character, names);
    }
}
