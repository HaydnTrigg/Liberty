
namespace Liberty.Client;
using static Liberty.Client.NN_MissionMessage_cpp;

public static partial class Globals
{
    public static void MissionMessage_Close()
    {
        if (missionMessageWindow != null)
        {
            neuroNetDialogOpen = false;
            Win3D_Destroy(missionMessageWindow);
        }
    }

    public static void MissionMessage_ScanNotify(uint @object, uint good)
    {
        scanObjectID = @object;
        scanGood = good;

        int count = 0;
        foreach (EquipDesc item in Player_GetEquipment()!.equip)
        {
            if (Arch2Good(item.get_arch_id()) == good)
            {
                count = item.get_count();
                break;
            }
        }

        FmtStr message = new();
        message.begin_mad_lib(0x51E);
        message.append_good(scanGood);
        message.append_string(0x3CA);
        message.append_int((uint)count);
        message.append_string(0x3CB);
        message.end_mad_lib();

        missionText.CopyFrom(message);
        OpenWindow(MESSAGE_SCAN);
    }

    public static void MissionMessage_ShowPopUp(FmtStr title, FmtStr text, uint buttons)
    {
        missionTitle.CopyFrom(title);
        missionButtons = buttons;
        if (openMainButton != null)
        {
            openMainButton.close();
        }
        missionText.CopyFrom(text);
        OpenWindow(MESSAGE_POPUP);
    }
}

internal static partial class NN_MissionMessage_cpp
{
    public const int MESSAGE_SCAN = 4;
    public const int MESSAGE_POPUP = 6;
    public const int POPUP_YES = 1;
    public const int POPUP_NO = 2;
    public const int POPUP_LATER = 4;
    public const int POPUP_OK = 8;
    internal const float SCAN_MESSAGE_TIME = 20.0f;

    public partial class NeuroNetMissionMessage : WinControl
    {
        public bool mouseShown;
        public ButtonControl? closeButton;
        public TextControl? title;
        public RichTextWin? text;
        public WireButtonControl? dropCargoButton;
        public TextControl? dropCargoText;
        public WireButtonControl? cancelButton;
        public TextControl? cancelText;
        public WireButtonControl? yesButton;
        public WireButtonControl? noButton;
        public WireButtonControl? laterButton;
        public WireButtonControl? okButton;
        public int mode;
        public float timer;
        public bool suspended;
    }

    internal static WINFACTORY<NeuroNetMissionMessage> factory;
    internal static FmtStr missionText = new();
    internal static FmtStr missionTitle = new();
    internal static uint missionButtons;
    internal static uint scanObjectID;
    internal static uint scanGood;
    internal static NeuroNetMissionMessage? missionMessageWindow;
    internal static int missionMessageMode = 0;

    internal static void OpenWindow(int mode)
    {
        MissionMessage_Close();
        missionMessageMode = mode;
        Win3D_CreateWindow("NeuroNetMissionMessage", "NeuroNetMissionMessage", null, 0);
    }

    public partial class NeuroNetMissionMessage
    {
        public NeuroNetMissionMessage()
        {
            missionMessageWindow = this;
            timer = 0.0f;
            suspended = false;
        }

        protected override void Destruct()
        {
            missionMessageWindow = null;
            if (suspended)
            {
                suspended = false;
                Pause_Resume(mouseShown);
            }
            base.Destruct();
        }

        public override bool setup(Win3D? owner, MsgArg param)
        {
            mode = missionMessageMode;
            set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
            size.set(@object);

            if (mode == MESSAGE_POPUP)
            {
                if (!Player_InBase())
                {
                    mouseShown = Pause_Suspend();
                    suspended = true;
                }
                neuroNetDialogOpen = true;
                Mouse_SetEnabled(true);
                Mouse_SetCursor("Arrow", false);
            }

            layer = 6;
            zOrder = 1;

            if (mode != MESSAGE_POPUP)
            {
                closeButton = create_button_control("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                    "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false,
                    false, false, false, (int)IDS_CLOSE, 0, 0);
            }

            title = create_text("MissionMessageTitle", "PageHeader", new Vector(-0.417f, 0.258f, 0.0f), null, 0.837f, 0.06f,
                1.5f, mode == MESSAGE_SCAN ? 0 : 0x412, 1, 0, true);

            if (mode == MESSAGE_POPUP)
            {
                string formatted = "";
                missionTitle.sprintf(ref formatted, neuroNetBufferSize);
                NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, formatted);
                NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, NeuroNet_Text()!.ToUpperInvariant());
                title!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);

                if ((missionButtons & POPUP_YES) != 0)
                {
                    yesButton = create_button("MMYesButton", "ui_select_item", new Vector(-0.23f, -0.209f, 0.0f),
                        new Vector(0.1f, 0.026f, 0.0f), false, false, 0x335, 0, 0);
                    create_text("MMYesText", "ButtonText", new Vector(-0.33f, -0.187f, 0.0f), null, 0.198f, 0.03f, 1.9f,
                        (int)IDS_YES, 1, 0, true);
                }
                if ((missionButtons & POPUP_NO) != 0)
                {
                    noButton = create_button("MMNoButton", "ui_select_item", new Vector(0.0f, -0.209f, 0.0f),
                        new Vector(0.1f, 0.026f, 0.0f), false, false, 0x336, 0, 0);
                    create_text("MMNoText", "ButtonText", new Vector(-0.098f, -0.187f, 0.0f), null, 0.198f, 0.03f, 1.9f,
                        (int)IDS_NO, 1, 0, true);
                }
                if ((missionButtons & POPUP_LATER) != 0)
                {
                    laterButton = create_button("MMLaterButton", "ui_select_item", new Vector(0.23f, -0.209f, 0.0f),
                        new Vector(0.1f, 0.026f, 0.0f), false, false, 0x337, 0, 0);
                    create_text("MMLaterText", "ButtonText", new Vector(0.132f, -0.187f, 0.0f), null, 0.198f, 0.03f, 1.9f,
                        0x622, 1, 0, true);
                }
                if ((missionButtons & POPUP_OK) != 0)
                {
                    closeButton = create_button_control("MissionCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db",
                        null, "ui_select_item", null, new Vector(0.401f, 0.237f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f),
                        false, false, false, false, (int)IDS_CLOSE, 0, 0);
                    okButton = create_button("MMOkButton", "ui_select_item", new Vector(-0.012f, -0.209f, 0.0f),
                        new Vector(0.1f, 0.026f, 0.0f), false, false, 0, 0, 0);
                    create_text("MMOkText", "ButtonText", new Vector(-0.109f, -0.187f, 0.0f), null, 0.195f, 0.03f, 1.9f,
                        (int)IDS_OK, 1, 0, true);
                }
            }

            if (mode == MESSAGE_SCAN)
            {
                dropCargoButton = create_button("DropCargoButton", "ui_select_item", new Vector(-0.184f, -0.209f, 0.0f),
                    new Vector(0.133f, 0.026f, 0.0f), false, false, 0x338, 0, 0);
                dropCargoText = create_text("DropCargoText", "ButtonText", new Vector(-0.313f, -0.187f, 0.0f), null, 0.26f,
                    0.03f, 1.9f, 0x51F, 1, 0, true);
                cancelButton = create_button("DCCancelButton", "ui_select_item", new Vector(0.18f, -0.209f, 0.0f),
                    new Vector(0.133f, 0.026f, 0.0f), false, false, 0x63E, 0, 0);
                cancelText = create_text("DCCancelText", "ButtonText", new Vector(0.05f, -0.187f, 0.0f), null, 0.26f, 0.03f,
                    1.9f, 0x63D, 1, 0, true);

                GameObject? scanner = ObjDB_FindByID(scanObjectID, (int)OBJDB_ANY);
                if (scanner != null)
                {
                    CSimple? simple = CSimple.cast(scanner);
                    if (simple != null)
                    {
                        WString name = new();
                        Ship_GetPilotName(simple, name);
                        if (!name.empty())
                        {
                            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, name.str);
                            title!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);
                        }
                        name.Delete();
                    }
                }
            }

            text = create_rich_text("MissionMessageText", 0.77f, 0.37f, new Vector(-0.39f, 0.276f, -1.288f), true);
            string formattedText = "";
            missionText.sprintf(ref formattedText, neuroNetBufferSize);
            NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, formattedText);
            string chars = NeuroNet_Text()!;
            RenderDisplayList list = new();
            list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
            RichText_Read(chars, (uint)chars.Length, list, false);
            text!.set_scroll(0, 0);
            text.clear();
            text.append(list);

            set_offset(new Vector(0.0f, 0.076f, -1.288f));
            move_to(transform.Translation);
            NeuroNet_CloseWindow();
            NavBar_ResumePendingEntry(true);
            bool result = base.setup(owner, param);
            list.Delete();
            return result;
        }

        public override void update()
        {
            base.update();

            if (!suspended && (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen()))
            {
                if (mode == MESSAGE_POPUP)
                {
                    Globals.g_pServer!.PopUpDialog(clientID, POPUP_LATER);
                }
                Win3D_Destroy(this);
                return;
            }

            if (mode == MESSAGE_SCAN)
            {
                GameObject? player = Space_GetPlayer();
                GameObject? scanner = ObjDB_FindByID(scanObjectID, (int)OBJDB_ANY);
                if (scanner == null || player == null || CSimple.cast(scanner) == null ||
                    NeuroNet_GetAttitude(player, scanner) == -1)
                {
                    timer = SCAN_MESSAGE_TIME;
                }
                timer = (float)(timer + Timing_GetDelta());
                if (timer > SCAN_MESSAGE_TIME)
                {
                    Win3D_Destroy(this);
                }
            }
        }

        public override void draw()
        {
            if (Mouse_IsEnabled())
            {
                base.draw();
            }
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message != WIN_CLICKED)
            {
                return 0;
            }

            if (arg1 == MsgArg.Of(dropCargoButton))
            {
                uint arch = Good2Arch(scanGood);
                if (arch != 0)
                {
                    EquipDesc? item = Player_FindCargo(arch);
                    GameObject? player = Space_GetPlayer();
                    if (item != null && !item.is_equipped() && player != null)
                    {
                        player.jettison_cargo(item.get_id(), (uint)item.get_count(), clientID);
                    }
                }
                Win3D_Destroy(this);
                return 1;
            }
            if (arg1 == MsgArg.Of(cancelButton))
            {
                Win3D_Destroy(this);
                return 1;
            }

            uint answer = 0;
            if (arg1 == MsgArg.Of(yesButton))
            {
                answer = POPUP_YES;
            }
            else if (arg1 == MsgArg.Of(noButton))
            {
                answer = POPUP_NO;
            }
            else if (arg1 == MsgArg.Of(laterButton))
            {
                answer = POPUP_LATER;
            }
            else if (arg1 == MsgArg.Of(closeButton) || arg1 == MsgArg.Of(okButton))
            {
                answer = (uint)(missionMessageMode == MESSAGE_POPUP ? POPUP_OK : 0);
            }
            else
            {
                return 0;
            }

            if (answer != 0)
            {
                Globals.g_pServer!.PopUpDialog(clientID, answer);
            }
            neuroNetDialogOpen = false;
            Win3D_Destroy(this);
            return 1;
        }
    }
}
