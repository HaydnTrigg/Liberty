using System.Collections.Generic;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class PagePilotSelect : UIPage.MasterWindow
{
    public UIPage.PageLoader Loader = new();

    public int NextState;

    public NewCharacter Character;

    public ref NewCharacterRequest Request => ref Character.Request;

    public RenderDisplayList BackText = new();

    public double Time;

    public bool Closing;

    public int Choice;

    public Vector FramePosition;

    public UIPage.WindowReference<Window3D> DataFrame = new();

    public UIPage.WindowReference<UIWindowDeform> BaseCostume = new();

    public UIPage.WindowReference<UITextMessageButton> Back = new();

    public UIPage.WindowReference<UITextMessageButton> SelectShip = new();

    public UIPage.WindowReference<UITextEdit> CharacterName = new();

    public UIPage.WindowReference<UIRichTextWindow> StartingDescription = new();

    public UIPage.WindowReference<UIRichTextWindow> Title = new();

    public UIPage.WindowReference<UIRichTextWindow> NameLabel = new();

    public RenderDisplayList NameLabelText = new();

    public RenderDisplayList BaseHeading = new();

    public RenderDisplayList ShipHeading = new();

    public RenderDisplayList MoneyHeading = new();

    public RenderDisplayList PackageText = new();

    public RenderDisplayList TitleText = new();

    public PagePilotSelect(NewCharacter? character) : base(null)
    {
        this.Character = character!;
        Description = Loader.GetPage();
        NextState = 0;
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

    public int GetNext()
    {
        return NextState;
    }

    public bool Load(string? filename)
    {
        if (Loader.Load(filename))
        {
            Setup(null, 0);
            return true;
        }
        return false;
    }

    public bool IsDone()
    {
        return NextState != 0;
    }

    public override void OnClose()
    {
        ((Event.IHandler)this).Remove(UserCommand.Cancel);
        base.OnClose();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        base.Setup(parent, 0);
        NextState = 0;

        DataFrame.CopyFrom(Find("DataFrame"));
        BaseCostume.CopyFrom(Find("BaseCostume"));
        Back.CopyFrom(Find("Back"));
        SelectShip.CopyFrom(Find("SelectShip"));
        CharacterName.CopyFrom(Find("CharacterName"));
        StartingDescription.CopyFrom(Find("StartingDesc"));
        Title.CopyFrom(Find("Title"));
        NameLabel.CopyFrom(Find("NameLabel"));
        ((Event.IHandler)this).Add(UserCommand.Cancel);

        CharacterName.Window!.GetToolTip()!.TextId = IdsNameTip;
        Back.Window!.GetToolTip()!.TextId = IdsBackTip;
        SelectShip.Window!.GetToolTip()!.TextId = IdsSelectTip;

        ReadText(IdsBack, BackText);
        ReadText(IdsNameLabel, NameLabelText);
        ReadText(IdsBaseHeading, BaseHeading);
        ReadText(IdsShipHeading, ShipHeading);
        ReadText(IdsMoneyHeading, MoneyHeading);
        ReadText(IdsTitle, TitleText);

        NameLabel.Window!.Append(new JustifyNode(TextJustify.Center));
        NameLabel.Window!.Append(new StyleNode(RichTextStyle.Text));
        NameLabel.Window!.Append(new RdlReferenceNode(NameLabelText));

        Title.Window!.Clear();
        Title.Window!.Append(new StyleNode(RichTextStyle.Title));
        Title.Window!.Append(new RdlReferenceNode(TitleText));

        BaseCostume.Window!.Distance = -6.0f;
        BaseCostume.Window!.FloorHeight = -0.9f;
        int width = WindowManager.Camera.Pane.Right - WindowManager.Camera.Pane.Left;
        EngineCamera camera = BaseCostume.Window!.Camera;
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        camera.SetFovX((pane.Right - pane.Left) * WindowManager.Camera.FovX / width);
        camera.SetClip(1.0f, 100.0f);

        Back.Window!.Text.Nodes.Clear();
        Back.Window!.Text.Nodes.Add(new RdlEntry(new RdlReferenceNode(BackText)));
        Back.Window!.Rebuild();

        StartingDescription.Window!.SetAutoScrollBar(true);
        UpdateText();

        CharacterName.Window!.Focus();
        CharacterName.Window!.SetMaxLength(24 - 1);
        CharacterName.Window!.AddFilterCharacters(NameInvalidCharacters, NameInvalidCharacters.Length + 1);
        CharacterName.Window!.SetUseStyle(true);
        CharacterName.Window!.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        CharacterName.Window!.GetPrefix().Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
        CharacterName.Window!.GetPrefix().Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
        CharacterName.Window!.SetOutline(true);
        CharacterName.Window!.SetOutlineColor(InterfaceColors.LightBlueAlpha);
        CharacterName.Window!.SetVerticalAlign(BaseRichTextWindow.AlignCenter);
        CharacterName.Window!.SetWrap(false);

        Time = -1.0;
        Choice = 0;
        Closing = false;
        FramePosition = DataFrame.Window!.Transform.Translation;

        CharacterName.Window!.Hide();
        BaseCostume.Window!.Hide();
        NameLabel.Window!.Hide();
        StartingDescription.Window!.Hide();
        Title.Window!.Hide();
        Back.Window!.SetFrozen(true);
        SelectShip.Window!.SetFrozen(true);
        return true;
    }

    public void UpdateText()
    {
        CharacterName.Window!.ResetText(Request.Name);

        StartingDescription.Window!.Clear();
        StartingDescription.Window!.Append(new StyleNode(RichTextStyle.CenteredHeading));
        StartingDescription.Window!.Append(new RdlReferenceNode(BaseHeading));
        StartingDescription.Window!.Append(new ParagraphNode());
        StartingDescription.Window!.Append(new StyleNode(RichTextStyle.Text));
        StartingDescription.Window!.Append(new JustifyNode(TextJustify.Center));
        StartingDescription.Window!.Append(new RdlReferenceNode(Chat.GetBaseName(Request.Base)));
        StartingDescription.Window!.Append(new ParagraphNode());
        StartingDescription.Window!.Append(new ParagraphNode());

        NewCharacterOptions.Package? package = NewCharacterOptions.TheDatabase!.FindPackage(Request.Package);
        if (package != null)
        {
            StartingDescription.Window!.Append(new StyleNode(RichTextStyle.CenteredHeading));
            StartingDescription.Window!.Append(new RdlReferenceNode(MoneyHeading));
            StartingDescription.Window!.Append(new ParagraphNode());
            StartingDescription.Window!.Append(new StyleNode(RichTextStyle.Text));
            StartingDescription.Window!.Append(new JustifyNode(TextJustify.Center));
            string money = package.Money.ToString(CultureInfo.InvariantCulture);
            StartingDescription.Window!.Append(new TextNode(money, -1));
            StartingDescription.Window!.Append(new ParagraphNode());
            StartingDescription.Window!.Append(new ParagraphNode());

            StartingDescription.Window!.Append(new StyleNode(RichTextStyle.CenteredHeading));
            StartingDescription.Window!.Append(new RdlReferenceNode(ShipHeading));
            StartingDescription.Window!.Append(new ParagraphNode());
            StartingDescription.Window!.Append(new StyleNode(RichTextStyle.Text));
            StartingDescription.Window!.Append(new JustifyNode(TextJustify.Center));
            StartingDescription.Window!.Append(new RdlReferenceNode(Chat.GetShipName(Archetype.GetShipId(new IdString(package.Ship)))));
            StartingDescription.Window!.Append(new ParagraphNode());
            StartingDescription.Window!.Append(new ParagraphNode());

            PackageText.Nodes.Clear();
            if (RichText.ReadInfocard((uint)package.DescriptionStringId, PackageText))
            {
                StartingDescription.Window!.Append(new StyleNode(RichTextStyle.Text));
                StartingDescription.Window!.Append(new JustifyNode(TextJustify.Left));
                StartingDescription.Window!.Append(new RdlReferenceNode(PackageText));
            }
        }

        NewCharacterOptions.Pilot? pilot = NewCharacterOptions.TheDatabase!.FindPilot(Request.Pilot);
        if (pilot != null)
        {
            BaseCostume.Window!.SetCostume(pilot.BaseCostume);
            RestartAnimations(BaseCostume.Window!.Character, pilot.BodyAnims);
        }
        else
        {
            GameLog.Warning("Failed to retrieve pilot information.");
        }
    }

    public void Create()
    {
        ReadName(CharacterName.Window, Request);
        if (Request.Name.Length == 0)
        {
            return;
        }

        switch (LoginManager.Instance.CreateNewCharacter(Request))
        {
            case WaitResult.Received:
                Choice = 1;
                Closing = true;
                SlideOut();
                break;

            case LoginManager.CreateNameTaken:
                GeneralDialogs.ShowError(IdsNameInUse, false);
                break;

            default:
                Choice = 2;
                Closing = true;
                SlideOut();
                break;
        }
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == ControlNotification.TextMessageButtonClicked)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.SelectItem);
            ReadName(CharacterName.Window, Request);
            switch (value)
            {
                case ControlNotification.TextMessageButtonBack:
                    Choice = -1;
                    SlideOut();
                    return true;

                case ControlNotification.TextMessageButtonNext:
                    Create();
                    return true;
            }
            return false;
        }

        switch (command)
        {
            case ControlNotification.EditCancelled:
                Choice = -1;
                SlideOut();
                return true;

            case ControlNotification.EditEntered:
                Create();
                return true;
        }
        return false;
    }

    public override bool Handle(int @event)
    {
        if (@event == UserCommand.Cancel)
        {
            Choice = -1;
            SlideOut();
            return true;
        }
        return base.Handle(@event);
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (mouseEvent!.Type == WindowEvent.Pressed)
        {
            CharacterName.Window!.Unfocus(false);
            if (CharacterName.Window!.HitTest(WindowManager.GetMousePosition()))
            {
                CharacterName.Window!.Focus();
            }
        }
        return false;
    }

    public override void Update()
    {
        SelectShip.Window!.Active = CharacterName.Window!.HasText();
        SelectShip.Window!.Enabled = SelectShip.Window!.Active;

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
                Back.Window!.SetModelOffset(left);
                SelectShip.Window!.SetModelOffset(right);
                DataFrame.Window!.MoveTo(FramePosition + down);
            }
            else
            {
                Vector none = new Vector(0.0f, 0.0f, 0.0f);
                Back.Window!.SetModelOffset(none);
                SelectShip.Window!.SetModelOffset(none);
                DataFrame.Window!.MoveTo(FramePosition);
                CharacterName.Window!.Show();
                BaseCostume.Window!.Show();
                NameLabel.Window!.Show();
                StartingDescription.Window!.Show();
                Title.Window!.Show();
                Back.Window!.SetFrozen(false);
                SelectShip.Window!.SetFrozen(false);
                CharacterName.Window!.SetHasTip(true);
                Back.Window!.SetHasTip(true);
                SelectShip.Window!.SetHasTip(true);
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
            Vector left = new Vector((float)Time, 0.0f, 0.0f);
            Vector right = new Vector((float)(-Time), 0.0f, 0.0f);
            Vector down = new Vector(0.0f, (float)Time, 0.0f);
            Back.Window!.SetModelOffset(left);
            SelectShip.Window!.SetModelOffset(right);
            DataFrame.Window!.MoveTo(FramePosition + down);
            if (Time <= -0.9)
            {
                switch (Choice)
                {
                    case 2:
                        NextState = Intro.Servers;
                        break;

                    case -1:
                    case 1:
                        NextState = Intro.CharacterMade;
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
        CharacterName.Window!.Hide();
        BaseCostume.Window!.Hide();
        NameLabel.Window!.Hide();
        StartingDescription.Window!.Hide();
        Title.Window!.Hide();
        Back.Window!.Enabled = false;
        SelectShip.Window!.Enabled = false;
        Back.Window!.SetFrozen(true);
        SelectShip.Window!.SetFrozen(true);
        CharacterName.Window!.SetHasTip(false);
        Back.Window!.SetHasTip(false);
        SelectShip.Window!.SetHasTip(false);
        InterfaceSound.Play(InterfaceSound.MotionSwish);
    }

    internal const uint IdsNameTip = 0xAD8;

    internal const uint IdsBackTip = 0xADC;

    internal const uint IdsSelectTip = 0xADD;

    internal const uint IdsNameInUse = 0x738;

    internal const uint IdsBack = 0x60029;

    internal const uint IdsNameLabel = 0x6006C;

    internal const uint IdsBaseHeading = 0x6006B;

    internal const uint IdsShipHeading = 0x6006E;

    internal const uint IdsMoneyHeading = 0x60063;

    internal const uint IdsTitle = 0x60034;

    internal const string NameInvalidCharacters = " \t\r\n";

    internal const string Higeneko = "\x3072\x3052\x306D\x3053";

    internal static void ReadName(UITextEdit? edit, NewCharacterRequest request)
    {
        string name = request.Name;
        edit!.GetText(ref name, NewCharacterRequest.MaxNameLength + 1);
        request.Name = FixedField.Text(name, NewCharacterRequest.MaxNameLength);
        if (string.CompareOrdinal(name, "higeneko") == 0)
        {
            name = Higeneko;
            request.Name = name;
            edit.ResetText(name);
        }
    }

    internal static void ReadText(uint ids, RenderDisplayList list)
    {
        list.Nodes.Clear();
        RichText.ReadInfocard(ids, list);
        RichText.RemoveLastParagraph(list);
    }

    internal static void PlayAnimations(EngineCharacter character, IEnumerable<string> names)
    {
        foreach (string name in names)
        {
            character.Play(name, 0.0f, 0.0f, 1.0f, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop);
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
