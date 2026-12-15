using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Common;
using Liberty.Game.Content.MissionScripts;

namespace Liberty.Client.Screens;

public class NeuroNetMissionMessage : WindowControl
{
    public bool MouseShownBeforePause;
    public ButtonControl? CloseButton;
    public TextControl? Title;
    public RichTextWindow? Text;
    public WireButtonControl? DropCargoButton;
    public WireButtonControl? CancelButton;
    public WireButtonControl? YesButton;
    public WireButtonControl? NoButton;
    public WireButtonControl? LaterButton;
    public WireButtonControl? OkButton;
    public MissionMessageMode Mode;
    public float TimeOpen;
    public bool PausedGame;

    public NeuroNetMissionMessage()
    {
        s_openWindow = this;
        TimeOpen = 0.0f;
        PausedGame = false;
    }

    protected override void Destruct()
    {
        s_openWindow = null;
        if (PausedGame)
        {
            PausedGame = false;
            NeuroNetPause.Resume(MouseShownBeforePause);
        }
        base.Destruct();
    }

    public override bool Setup(Window3D? owner, IWindowSetup? setup)
    {
        Mode = s_nextWindowMode;
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);

        if (Mode == MissionMessageMode.Popup)
        {
            if (!Player.IsDocked())
            {
                MouseShownBeforePause = NeuroNetPause.Suspend();
                PausedGame = true;
            }
            WindowManager.NeuroNetDialogOpen = true;
            Mouse.SetEnabled(true);
            Mouse.SetCursor("Arrow", false);
        }

        Layer = GeneralDialogs.DialogLayer;
        ZOrder = 1;

        if (Mode != MissionMessageMode.Popup)
        {
            CloseButton = CreateButtonControl("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false,
                false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
        }

        Title = CreateText("MissionMessageTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null, 0.837f, 0.06f,
            Mode == MissionMessageMode.Scan ? StringId.None : MissionBase.IdsMissionFailed, TextAlignment.Center, StringId.None, true);

        if (Mode == MissionMessageMode.Popup)
        {
            string formatted = "";
            s_missionTitle.Format(ref formatted, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formatted);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text().ToUpperInvariant());
            Title.ReplaceText(NeuroNet.Text());

            if (s_missionButtons.Yes)
            {
                YesButton = CreateButton("MMYesButton", "ui_select_item", new Vector(-0.23f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, IdsAcceptTip, UserCommand.None);
                CreateText("MMYesText", "ButtonText", new Vector(-0.33f, -0.187f, 0.0f), null, 0.198f, 0.03f, ResourceStrings.IdsYes, TextAlignment.Center, StringId.None, true);
            }
            if (s_missionButtons.No)
            {
                NoButton = CreateButton("MMNoButton", "ui_select_item", new Vector(0.0f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, IdsDeclineTip, UserCommand.None);
                CreateText("MMNoText", "ButtonText", new Vector(-0.098f, -0.187f, 0.0f), null, 0.198f, 0.03f, ResourceStrings.IdsNo, TextAlignment.Center, StringId.None, true);
            }
            if (s_missionButtons.Later)
            {
                LaterButton = CreateButton("MMLaterButton", "ui_select_item", new Vector(0.23f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, IdsPostponeTip, UserCommand.None);
                CreateText("MMLaterText", "ButtonText", new Vector(0.132f, -0.187f, 0.0f), null, 0.198f, 0.03f, IdsLater, TextAlignment.Center, StringId.None, true);
            }
            if (s_missionButtons.Close)
            {
                CloseButton = CreateButtonControl("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
                    null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
                    false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
                OkButton = CreateButton("MMOkButton", "ui_select_item", new Vector(-0.012f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, StringId.None, UserCommand.None);
                CreateText("MMOkText", "ButtonText", new Vector(-0.109f, -0.187f, 0.0f), null, 0.195f, 0.03f, ResourceStrings.IdsOk, TextAlignment.Center, StringId.None, true);
            }
        }

        if (Mode == MissionMessageMode.Scan)
        {
            DropCargoButton = CreateButton("DropCargoButton", "ui_select_item", new Vector(-0.184f, -0.209f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsDropCargoTip, UserCommand.None);
            CreateText("DropCargoText", "ButtonText", new Vector(-0.313f, -0.187f, 0.0f), null, 0.26f,
                0.03f, IdsDropCargo, TextAlignment.Center, StringId.None, true);
            CancelButton = CreateButton("DCCancelButton", "ui_select_item", new Vector(0.18f, -0.209f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsKeepCargoTip, UserCommand.None);
            CreateText("DCCancelText", "ButtonText", new Vector(0.05f, -0.187f, 0.0f), null, 0.26f, 0.03f,
                IdsCancel, TextAlignment.Center, StringId.None, true);

            ClientGameObject? scanner = ObjectDatabase.FindById(s_scannerId, ObjectKind.Any);
            if (scanner != null)
            {
                SimpleObject? simple = SimpleObject.Cast(scanner);
                if (simple != null)
                {
                    WString name = new();
                    ObjectNames.GetPilotName(simple, name);
                    if (!name.Empty())
                    {
                        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, name.Value);
                        Title.ReplaceText(NeuroNet.Text());
                    }
                    name.Delete();
                }
            }
        }

        Text = CreateRichText("MissionMessageText", 0.77f, 0.37f, new Vector(-0.39f, 0.276f, -1.288f), true);
        string formattedText = "";
        s_missionText.Format(ref formattedText, NeuroNet.BufferSize);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formattedText);
        string chars = NeuroNet.Text();
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.Read(chars, (uint)chars.Length, list, false);
        Text.SetScroll(0, 0);
        Text.Clear();
        Text.Append(list);

        SetOffset(new Vector(0.0f, 0.076f, -1.288f));
        MoveTo(Transform.Translation);
        NeuroNet.CloseWindow();
        NavBar.ResumePendingEntry(true);
        bool result = base.Setup(owner, setup);
        list.Delete();
        return result;
    }

    public override void Update()
    {
        base.Update();

        if (!PausedGame && (NeuroNet.IsWindowOpen() || NavBar.IsVendorOpen()))
        {
            if (Mode == MissionMessageMode.Popup)
            {
                ClientMain.Server.PopUpDialog(Player.ClientId, DialogButton.Later);
            }
            WindowManager.Destroy(this);
            return;
        }

        if (Mode == MissionMessageMode.Scan)
        {
            ClientGameObject? player = Space.GetPlayer();
            ClientGameObject? scanner = ObjectDatabase.FindById(s_scannerId, ObjectKind.Any);
            if (scanner == null || player == null || SimpleObject.Cast(scanner) == null ||
                NeuroNet.GetStanding(player, scanner) == Standing.Hostile)
            {
                TimeOpen = ScanMessageTime;
            }
            TimeOpen = (float)(TimeOpen + FrameTiming.GetDelta());
            if (TimeOpen > ScanMessageTime)
            {
                WindowManager.Destroy(this);
            }
        }
    }

    public override void Draw()
    {
        if (Mouse.IsEnabled())
        {
            base.Draw();
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message != ControlNotification.Clicked)
        {
            return false;
        }

        if (sender == DropCargoButton)
        {
            ArchetypeId cargoArchetypeId = GoodList.GetArchetypeId(s_scanGood);
            if (cargoArchetypeId != ArchetypeId.None)
            {
                EquipmentItem? item = Player.FindCargo(cargoArchetypeId);
                ClientGameObject? player = Space.GetPlayer();
                if (item != null && !item.IsEquipped() && player != null)
                {
                    player.JettisonCargo(item.GetId(), (uint)item.GetCount(), Player.ClientId);
                }
            }
            WindowManager.Destroy(this);
            return true;
        }
        if (sender == CancelButton)
        {
            WindowManager.Destroy(this);
            return true;
        }

        DialogButton answer = DialogButton.None;
        if (sender == YesButton)
        {
            answer = DialogButton.Yes;
        }
        else if (sender == NoButton)
        {
            answer = DialogButton.No;
        }
        else if (sender == LaterButton)
        {
            answer = DialogButton.Later;
        }
        else if (sender == CloseButton || sender == OkButton)
        {
            answer = s_nextWindowMode == MissionMessageMode.Popup ? DialogButton.Close : DialogButton.None;
        }
        else
        {
            return false;
        }

        if (answer != DialogButton.None)
        {
            ClientMain.Server.PopUpDialog(Player.ClientId, answer);
        }
        WindowManager.NeuroNetDialogOpen = false;
        WindowManager.Destroy(this);
        return true;
    }

    public static void ScanNotify(ObjectId scannerId, GoodId good)
    {
        s_scannerId = scannerId;
        s_scanGood = good;

        int count = 0;
        foreach (EquipmentItem item in Player.GetEquipment().Equip)
        {
            if (GoodList.GetGoodId(item.GetArchetypeId()) == good)
            {
                count = item.GetCount();
                break;
            }
        }

        FormattedText message = new();
        message.BeginMadLib(IdsCargoDemand);
        message.AppendGood(s_scanGood);
        message.AppendString(IdsOpenParenthesis);
        message.AppendInt((uint)count);
        message.AppendString(IdsCloseParenthesis);

        s_missionText.CopyFrom(message);
        OpenWindow(MissionMessageMode.Scan);
    }

    public static void ShowPopUp(FormattedText title, FormattedText text, DialogButtons buttons)
    {
        s_missionTitle.CopyFrom(title);
        s_missionButtons = buttons;
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.Close();
        }
        s_missionText.CopyFrom(text);
        OpenWindow(MissionMessageMode.Popup);
    }

    public static void CloseWindow()
    {
        if (s_openWindow != null)
        {
            WindowManager.NeuroNetDialogOpen = false;
            WindowManager.Destroy(s_openWindow);
        }
    }

    internal static ObjectId s_scannerId;
    internal const float ScanMessageTime = 20.0f;
    internal static FormattedText s_missionText = new();
    internal static FormattedText s_missionTitle = new();
    internal static DialogButtons s_missionButtons;
    internal static GoodId s_scanGood;
    internal static NeuroNetMissionMessage? s_openWindow;
    internal static MissionMessageMode s_nextWindowMode = MissionMessageMode.None;

    internal static void OpenWindow(MissionMessageMode mode)
    {
        CloseWindow();
        s_nextWindowMode = mode;
        WindowManager.CreateWindow("NeuroNetMissionMessage", "NeuroNetMissionMessage", null, null);
    }

    internal const StringId IdsAcceptTip = (StringId)0x335;
    internal const StringId IdsDeclineTip = (StringId)0x336;
    internal const StringId IdsPostponeTip = (StringId)0x337;
    internal const StringId IdsLater = (StringId)0x622;
    internal const StringId IdsDropCargoTip = (StringId)0x338;
    internal const StringId IdsDropCargo = (StringId)0x51F;
    internal const StringId IdsKeepCargoTip = (StringId)0x63E;
    internal const StringId IdsCancel = (StringId)0x63D;
    internal const StringId IdsCargoDemand = (StringId)0x51E;
    internal const StringId IdsOpenParenthesis = (StringId)0x3CA;
    internal const StringId IdsCloseParenthesis = (StringId)0x3CB;
}
