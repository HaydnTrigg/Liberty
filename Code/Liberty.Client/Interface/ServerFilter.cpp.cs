
namespace Liberty.Client;
using static Liberty.Client.ServerFilter_cpp;

public partial class ServerFilter
{
    public ServerFilter()
    {
        filterPing = false;
        filterLogin = false;
        filterVersion = false;
        filterNewPlayers = false;
        filterPassword = false;
        filterLan = false;
        minPing = 0;
        maxPing = 1000;
        hasLogin = true;
        minVersion = clientVersion;
        maxVersion = clientVersion;
        allowNewPlayers = true;
        password = false;
        lan = true;
    }

    public override bool matches(ServerInfo? server)
    {
        if (filterPing && (server!.ping > maxPing || server.ping < minPing))
        {
            return false;
        }
        if (filterLogin && loginMgr.HasLogin(server) != hasLogin)
        {
            return false;
        }
        if (filterVersion && (server!.version > maxVersion || server.version < minVersion))
        {
            return false;
        }
        if (filterNewPlayers && server!.allowNewPlayers != allowNewPlayers)
        {
            return false;
        }
        if (filterPassword && server!.password != password)
        {
            return false;
        }
        if (filterLan && server!.lan != lan)
        {
            return false;
        }
        return true;
    }
}

public static partial class Globals
{
    public static bool ServerFilterDialog_Run(Win3D? parent, ServerFilter? filter)
    {
        WinControl? dialog = (WinControl?)Win3D_CreateWindow(DIALOG_TYPE, DIALOG_TYPE, parent,
            MsgArg.Of(filter));
        bool result = true;

        if (dialog != null)
        {
            Vector position = new Vector(0.0f, 0.0f, 0.0f);
            dialog.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
            dialog.capture_mouse();

            int exitCode = 0;
            while (result && Win3D_FindByType(DIALOG_TYPE) != null)
            {
                if (!Main_PumpMessages(ref exitCode))
                {
                    result = false;
                }
                else
                {
                    double dt = Timing_GetDelta();
                    Win3D_Update(dt);
                    if (currentEnvironment != null)
                    {
                        currentEnvironment.update((float)dt);
                    }
                }
            }
        }
        return result;
    }
}

internal static partial class ServerFilter_cpp
{
    internal static string DIALOG_TYPE { get; set => field = Text.Fit(value, 18); } = "ServerFilterDialog";
    internal const float ROW_HEIGHT = 0.03f;
    internal const float LABEL_WIDTH_SHORT = 0.28f;
    internal const float LABEL_WIDTH = 0.38f;
    internal const float TITLE_X = -0.15f;
    internal const float TITLE_Y = 0.19f;
    internal const float TITLE_WIDTH = 0.3f;
    internal const float TITLE_HEIGHT = 0.04f;
    internal const float CHECK_X = -0.2f;
    internal const float ROW_Z = 0.0f;
    internal const float DATA_WIDTH = 0.1f;
    internal const float LABEL_X = -0.17000000178813934f;
    internal const float DATA_X = 0.14000000059604645f;
    internal const uint IDS_TITLE = 0x60079;
    internal const int IDS_ACCEPT = 0xBDB;
    internal const int PING_LENGTH = 4;

    public partial class FilterDesc
    {
        public float y;
        public float z;
        public float checkX;
        public float labelX;
        public float dataX;
        public bool hasData;
        public uint label;
        public int toolTip;
    }

    internal static readonly FilterDesc[] filters =
    {
        new FilterDesc { y = 0.12f, z = ROW_Z, checkX = CHECK_X, labelX = LABEL_X, dataX = 0.12f, hasData = true, label = 0x60078, toolTip = 7000 },
        new FilterDesc { y = 0.06f, z = ROW_Z, checkX = CHECK_X, labelX = LABEL_X, dataX = DATA_X, hasData = false, label = 0x60074, toolTip = 7001 },
        new FilterDesc { y = 0.0f, z = ROW_Z, checkX = CHECK_X, labelX = LABEL_X, dataX = DATA_X, hasData = false, label = 0x60073, toolTip = 7002 },
        new FilterDesc { y = -0.06f, z = ROW_Z, checkX = CHECK_X, labelX = LABEL_X, dataX = DATA_X, hasData = false, label = 0x60077, toolTip = 7004 },
        new FilterDesc { y = -0.12f, z = ROW_Z, checkX = CHECK_X, labelX = LABEL_X, dataX = DATA_X, hasData = false, label = 0x60075, toolTip = 7005 },
    };
    internal const int FILTER_COUNT = 5;
    internal static int itemCount = 1;

    public partial class FilterItem
    {
        public void focus()
        {
            if (data != null)
            {
                data.focus();
            }
        }

        public void unfocus()
        {
            if (data != null)
            {
                data.unfocus(false);
            }
        }

        public bool click()
        {
            if (data != null)
            {
                data.unfocus(false);
                if (data.hit_test(Win3D_GetMousePosition()) || label!.hit_test(Win3D_GetMousePosition()))
                {
                    data.focus();
                    return true;
                }
            }
            return false;
        }

        public ToggleButtonControl? check;
        public RichTextWin? label;
        public RichTextEditWin? data;
    }

    public partial class ServerFilterDialog : WinControl
    {
        public void close()
        {
            release_mouse();
            Win3D_Destroy(this);
        }

        public void restore()
        {
            filter!.CopyFrom(saved);
        }

        public RichTextWireButtonControl? okButton;
        public ButtonControl? cancelButton;
        public RichTextWin? title;
        internal FilterItem[] items = Arrays.New<FilterItem>(5);
        public ServerFilter? filter;
        public ServerFilter saved = new();
    }

    internal static WINFACTORY<ServerFilterDialog> factory;

    public partial class FilterItem
    {
        internal void init(WinControl? parent, FilterDesc? desc)
        {
            check = parent!.create_toggle_button(CFormat.Sprintf("FilterCheck%d", itemCount),
                "Interface\\NeuroNet\\Inventory\\check.3db", "Interface\\NeuroNet\\Inventory\\repairblackbox.3db",
                "ui_shipview_select", null, new Vector(desc!.checkX, desc.y, desc.z), null, new Vector(0.012f, 0.012f, 0.0f),
                false, false, false, false, desc.toolTip, desc.toolTip);
            check!.handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);

            label = (RichTextWin?)Win3D_CreateWindow(CFormat.Sprintf("FilterLabel%d", itemCount), "RichTextWin", parent, 0);
            {
                RenderDisplayList text = new RenderDisplayList();
                RichText_ReadInfocard(desc.label, text);
                label!.clear();
                label.append(new StyleNode(RICHTEXT_LABEL_STYLE));
                label.append(text);
            }
            label.set_position(new Vector(desc.labelX, ROW_HEIGHT * 0.5f + desc.y, desc.z) + parent.offset);
            label.set_size(desc.hasData ? LABEL_WIDTH_SHORT : LABEL_WIDTH, ROW_HEIGHT);
            label.get_tool_tip()!.ids = (uint)desc.toolTip;
            label.set_has_tip(true);
            label.set_vertical_align(RICHTEXT_ALIGN_CENTER);

            if (desc.hasData)
            {
                data = (RichTextEditWin?)Win3D_CreateWindow(CFormat.Sprintf("FilterData%d", itemCount), "RichTextEditWin",
                    parent, 0);
                data!.set_position(new Vector(desc.dataX, ROW_HEIGHT * 0.5f + desc.y, desc.z) + parent.offset);
                data.set_size(DATA_WIDTH, ROW_HEIGHT);
                data.set_use_style(true);
                data.set_ime(false);
                data.get_style().nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
                data.get_prefix().nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                data.get_prefix().nodes.push_back(new RDLNodePtr(new TextNode(" ", -1)));
                data.set_max_length(PING_LENGTH);
                data.set_outline(true);
                data.set_outline_color(colorLightBlueAlpha);
                data.set_vertical_align(RICHTEXT_ALIGN_CENTER);
            }
            else
            {
                data = null;
            }
            itemCount++;
        }
    }

    public partial class ServerFilterDialog
    {
        public void read()
        {
            if (filter != null)
            {
                global::System.Runtime.CompilerServices.StrongBox<int> state = new global::System.Runtime.CompilerServices.StrongBox<int>();
                items[0].check!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                filter.filterPing = state.Value == 0;
                items[1].check!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                filter.filterLogin = state.Value == 0;
                items[2].check!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                filter.filterVersion = state.Value == 0;
                items[3].check!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                filter.filterPassword = state.Value == 0;
                items[4].check!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
                filter.filterLan = state.Value == 0;

                string text = "";
                items[0].data!.get_text(ref text, 16);
                filter.maxPing = (uint)CRuntime._wtoi(text);
                filter.minPing = 0;
            }
        }

        public void write()
        {
            if (filter != null)
            {
                items[0].check!.handle_message(TOGGLE_SET_STATE, filter.filterPing, 0);
                items[1].check!.handle_message(TOGGLE_SET_STATE, filter.filterLogin, 0);
                items[2].check!.handle_message(TOGGLE_SET_STATE, filter.filterVersion, 0);
                items[3].check!.handle_message(TOGGLE_SET_STATE, filter.filterPassword, 0);
                items[4].check!.handle_message(TOGGLE_SET_STATE, filter.filterLan, 0);

                string text = CRuntime._ultoa(filter.maxPing, 10);
                items[0].data!.set_text(text, in global::System.Runtime.CompilerServices.Unsafe.NullRef<RGBA>());
            }
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            if (!base.setup(parent, 0))
            {
                return false;
            }

            offset.Z = -1.0f;
            set_model("Interface\\NeuroNet\\MISC_bigblackplane.3db", null);
            create_static("Filter_BG", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp",
                offset + new Vector(0.0f, 0.0f, 0.01f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false,
                true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));

            filter = param.AsObject<ServerFilter>();
            saved.CopyFrom(filter!);

            title = (RichTextWin?)Win3D_CreateWindow("FilterTitle", "RichTextWin", this, 0);
            title!.set_position(new Vector(TITLE_X, TITLE_Y, 0.0f) + offset);
            title.set_size(TITLE_WIDTH, TITLE_HEIGHT);
            {
                RenderDisplayList text = new RenderDisplayList();
                RichText_ReadInfocard(IDS_TITLE, text);
                title.clear();
                title.append(new StyleNode(RICHTEXT_TEXT_STYLE));
                title.append(new StyleNode(RICHTEXT_TITLE_STYLE));
                title.append(text);
            }

            cancelButton = create_button_control("FilterCancel", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.225f, 0.175f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                false, false, (int)IDS_CLOSE, 0, 0);
            okButton = create_rich_text_button("FilterOk", "ui_select_item", new Vector(0.0f, -0.17f, -1.0f),
                new Vector(0.05f, 0.017f, 0.0f), false, false, IDS_ACCEPT, IDS_OK, 0, 0);

            for (int i = 0; i < FILTER_COUNT; i++)
            {
                items[i].init(this, filters[i]);
            }

            write();
            capture_mouse();
            items[0].focus();
            return true;
        }

        public override bool on_key(int key, in WinKey state)
        {
            if (!state.down && key == VK_ESCAPE)
            {
                restore();
                close();
                return true;
            }
            return false;
        }

        public override bool on_mouse_button(WinEvent? @event)
        {
            if (@event!.type == WINEVENT_PRESSED)
            {
                for (int i = 0; i < FILTER_COUNT; i++)
                {
                    if (items[i].click())
                    {
                        break;
                    }
                }
            }
            return true;
        }

        public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
        {
            if (command == RICHTEXTEDIT_ENTER)
            {
                if (MsgArg.Of(items[0].data) == arg1)
                {
                    items[0].unfocus();
                    read();
                    return true;
                }
            }
            else if (command == RICHTEXTEDIT_CANCEL)
            {
                restore();
                close();
                return true;
            }
            return base.handle_command(command, arg1, arg2);
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            if (message == WIN_CLICKED)
            {
                if (arg1 == MsgArg.Of(okButton))
                {
                    read();
                    close();
                    return 0;
                }
                if (arg1 == MsgArg.Of(cancelButton))
                {
                    restore();
                    close();
                    return 0;
                }
            }
            else if (message == TOGGLE_CHANGED)
            {
                read();
                return 0;
            }
            return base.handle_message(message, arg1, arg2);
        }
    }
}
