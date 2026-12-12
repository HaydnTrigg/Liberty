using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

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
    public int Mode;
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

    public override bool Setup(Window3D? owner, object? argument)
    {
        Mode = s_nextWindowMode;
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);

        if (Mode == MessagePopup)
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

        Layer = 6;
        ZOrder = 1;

        if (Mode != MessagePopup)
        {
            CloseButton = CreateButtonControl("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false,
                false, (int)ResourceStrings.IdsClose, 0, 0);
        }

        Title = CreateText("MissionMessageTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null, 0.837f, 0.06f,
            Mode == MessageScan ? 0 : 0x412, 1, 0, true);

        if (Mode == MessagePopup)
        {
            string formatted = "";
            s_missionTitle.Format(ref formatted, NeuroNet.BufferSize);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formatted);
            NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, NeuroNet.Text()!.ToUpperInvariant());
            Title!.ReplaceText(NeuroNet.Text());

            if ((s_missionButtons & PopupYes) != 0)
            {
                YesButton = CreateButton("MMYesButton", "ui_select_item", new Vector(-0.23f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, 0x335, 0, 0);
                CreateText("MMYesText", "ButtonText", new Vector(-0.33f, -0.187f, 0.0f), null, 0.198f, 0.03f, (int)ResourceStrings.IdsYes, 1, 0, true);
            }
            if ((s_missionButtons & PopupNo) != 0)
            {
                NoButton = CreateButton("MMNoButton", "ui_select_item", new Vector(0.0f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, 0x336, 0, 0);
                CreateText("MMNoText", "ButtonText", new Vector(-0.098f, -0.187f, 0.0f), null, 0.198f, 0.03f, (int)ResourceStrings.IdsNo, 1, 0, true);
            }
            if ((s_missionButtons & PopupLater) != 0)
            {
                LaterButton = CreateButton("MMLaterButton", "ui_select_item", new Vector(0.23f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, 0x337, 0, 0);
                CreateText("MMLaterText", "ButtonText", new Vector(0.132f, -0.187f, 0.0f), null, 0.198f, 0.03f, 0x622, 1, 0, true);
            }
            if ((s_missionButtons & PopupOk) != 0)
            {
                CloseButton = CreateButtonControl("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
                    null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
                    false, false, (int)ResourceStrings.IdsClose, 0, 0);
                OkButton = CreateButton("MMOkButton", "ui_select_item", new Vector(-0.012f, -0.209f, 0.0f),
                    new Vector(0.1f, 0.026f, 0.0f), false, 0, 0, 0);
                CreateText("MMOkText", "ButtonText", new Vector(-0.109f, -0.187f, 0.0f), null, 0.195f, 0.03f, (int)ResourceStrings.IdsOk, 1, 0, true);
            }
        }

        if (Mode == MessageScan)
        {
            DropCargoButton = CreateButton("DropCargoButton", "ui_select_item", new Vector(-0.184f, -0.209f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, 0x338, 0, 0);
            CreateText("DropCargoText", "ButtonText", new Vector(-0.313f, -0.187f, 0.0f), null, 0.26f,
                0.03f, 0x51F, 1, 0, true);
            CancelButton = CreateButton("DCCancelButton", "ui_select_item", new Vector(0.18f, -0.209f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, 0x63E, 0, 0);
            CreateText("DCCancelText", "ButtonText", new Vector(0.05f, -0.187f, 0.0f), null, 0.26f, 0.03f,
                0x63D, 1, 0, true);

            ClientGameObject? scanner = ObjectDatabase.FindById(s_scannerId, (int)ObjectKind.Any);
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
                        Title!.ReplaceText(NeuroNet.Text());
                    }
                    name.Delete();
                }
            }
        }

        Text = CreateRichText("MissionMessageText", 0.77f, 0.37f, new Vector(-0.39f, 0.276f, -1.288f), true);
        string formattedText = "";
        s_missionText.Format(ref formattedText, NeuroNet.BufferSize);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, formattedText);
        string chars = NeuroNet.Text()!;
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.Read(chars, (uint)chars.Length, list, false);
        Text!.SetScroll(0, 0);
        Text.Clear();
        Text.Append(list);

        SetOffset(new Vector(0.0f, 0.076f, -1.288f));
        MoveTo(Transform.Translation);
        NeuroNet.CloseWindow();
        NavBar.ResumePendingEntry(true);
        bool result = base.Setup(owner, argument);
        list.Delete();
        return result;
    }

    public override void Update()
    {
        base.Update();

        if (!PausedGame && (NeuroNet.IsWindowOpen() || NavBar.IsVendorOpen()))
        {
            if (Mode == MessagePopup)
            {
                ClientMain.Server!.PopUpDialog(Player.ClientId, PopupLater);
            }
            WindowManager.Destroy(this);
            return;
        }

        if (Mode == MessageScan)
        {
            ClientGameObject? player = Space.GetPlayer();
            ClientGameObject? scanner = ObjectDatabase.FindById(s_scannerId, (int)ObjectKind.Any);
            if (scanner == null || player == null || SimpleObject.Cast(scanner) == null ||
                NeuroNet.GetAttitude(player, scanner) == -1)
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

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message != ControlNotification.Clicked)
        {
            return false;
        }

        if (sender == DropCargoButton)
        {
            uint cargoArchetypeId = GoodList.GetArchetypeId(s_scanGood);
            if (cargoArchetypeId != 0)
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

        uint answer = 0;
        if (sender == YesButton)
        {
            answer = PopupYes;
        }
        else if (sender == NoButton)
        {
            answer = PopupNo;
        }
        else if (sender == LaterButton)
        {
            answer = PopupLater;
        }
        else if (sender == CloseButton || sender == OkButton)
        {
            answer = (uint)(s_nextWindowMode == MessagePopup ? PopupOk : 0);
        }
        else
        {
            return false;
        }

        if (answer != 0)
        {
            ClientMain.Server!.PopUpDialog(Player.ClientId, answer);
        }
        WindowManager.NeuroNetDialogOpen = false;
        WindowManager.Destroy(this);
        return true;
    }

    public static void ScanNotify(uint scannerId, uint good)
    {
        s_scannerId = scannerId;
        s_scanGood = good;

        int count = 0;
        foreach (EquipmentItem item in Player.GetEquipment()!.Equip)
        {
            if (GoodList.GetGoodId(item.GetArchetypeId()) == good)
            {
                count = item.GetCount();
                break;
            }
        }

        FormattedText message = new();
        message.BeginMadLib(0x51E);
        message.AppendGood(s_scanGood);
        message.AppendString(0x3CA);
        message.AppendInt((uint)count);
        message.AppendString(0x3CB);

        s_missionText.CopyFrom(message);
        OpenWindow(MessageScan);
    }

    public static void ShowPopUp(FormattedText title, FormattedText text, uint buttons)
    {
        s_missionTitle.CopyFrom(title);
        s_missionButtons = buttons;
        if (NeuroNetMainButton.Opened != null)
        {
            NeuroNetMainButton.Opened.Close();
        }
        s_missionText.CopyFrom(text);
        OpenWindow(MessagePopup);
    }

    public static void CloseWindow()
    {
        if (s_openWindow != null)
        {
            WindowManager.NeuroNetDialogOpen = false;
            WindowManager.Destroy(s_openWindow);
        }
    }

    internal static uint s_scannerId;
    public const int MessageScan = 4;
    public const int MessagePopup = 6;
    public const int PopupYes = 1;
    public const int PopupNo = 2;
    public const int PopupLater = 4;
    public const int PopupOk = 8;
    internal const float ScanMessageTime = 20.0f;
    internal static FormattedText s_missionText = new();
    internal static FormattedText s_missionTitle = new();
    internal static uint s_missionButtons;
    internal static uint s_scanGood;
    internal static NeuroNetMissionMessage? s_openWindow;
    internal static int s_nextWindowMode = 0;

    internal static void OpenWindow(int mode)
    {
        CloseWindow();
        s_nextWindowMode = mode;
        WindowManager.CreateWindow("NeuroNetMissionMessage", "NeuroNetMissionMessage", null, null);
    }
}
