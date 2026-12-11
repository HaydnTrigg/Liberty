
using System.Globalization;

namespace Liberty.Client;
using static Liberty.Client.ServerFilter_cpp;

public partial class ServerFilter
{
    public ServerFilter()
    {
        filterPing = false;
        filterLogin = false;
        filterVersion = false;
        filterPassword = false;
        filterLan = false;
        maxPing = 1000;
    }

    public override bool matches(ServerInfo? server)
    {
        if (filterPing && server!.ping > maxPing)
        {
            return false;
        }
        if (filterLogin && !loginMgr.HasLogin(server))
        {
            return false;
        }
        if (filterVersion && server!.version != clientVersion)
        {
            return false;
        }
        if (filterPassword && server!.password)
        {
            return false;
        }
        if (filterLan && !server!.lan)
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
            filter);
        bool result = true;

        if (dialog != null)
        {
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
    internal const string DIALOG_TYPE = "ServerFilterDialog";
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

    public partial class FilterItem
    {
        internal void init(WinControl? parent, FilterDesc? desc)
        {
            check = parent!.create_toggle_button($"FilterCheck{itemCount}",
                "Interface\\NeuroNet\\Inventory\\check.3db", "Interface\\NeuroNet\\Inventory\\repairblackbox.3db",
                "ui_shipview_select", null, new Vector(desc!.checkX, desc.y, desc.z), null, new Vector(0.012f, 0.012f, 0.0f),
                false, false, desc.toolTip, desc.toolTip);
            check!.set_draw_wire(true);

            label = (RichTextWin?)Win3D_CreateWindow($"FilterLabel{itemCount}", "RichTextWin", parent, null);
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
                data = (RichTextEditWin?)Win3D_CreateWindow($"FilterData{itemCount}", "RichTextEditWin",
                    parent, null);
                data!.set_position(new Vector(desc.dataX, ROW_HEIGHT * 0.5f + desc.y, desc.z) + parent.offset);
                data.set_size(DATA_WIDTH, ROW_HEIGHT);
                data.set_use_style(true);
                data.set_ime(false);
                data.get_style().nodes.Add(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
                data.get_prefix().nodes.Add(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                data.get_prefix().nodes.Add(new RDLNodePtr(new TextNode(" ", -1)));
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
                filter.filterPing = !items[0].check!.state;
                filter.filterLogin = !items[1].check!.state;
                filter.filterVersion = !items[2].check!.state;
                filter.filterPassword = !items[3].check!.state;
                filter.filterLan = !items[4].check!.state;

                string text = "";
                items[0].data!.get_text(ref text, 16);
                filter.maxPing = (uint)LeadingNumber.Integer(text);
            }
        }

        public void write()
        {
            if (filter != null)
            {
                items[0].check!.set_state(!filter.filterPing);
                items[1].check!.set_state(!filter.filterLogin);
                items[2].check!.set_state(!filter.filterVersion);
                items[3].check!.set_state(!filter.filterPassword);
                items[4].check!.set_state(!filter.filterLan);

                string text = filter.maxPing.ToString(CultureInfo.InvariantCulture);
                items[0].data!.set_text(text);
            }
        }

        public override bool setup(Win3D? parent, object? param)
        {
            if (!base.setup(parent, 0))
            {
                return false;
            }

            offset.Z = -1.0f;
            set_model("Interface\\NeuroNet\\MISC_bigblackplane.3db", null);
            create_static("Filter_BG", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp",
                offset + new Vector(0.0f, 0.0f, 0.01f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false,
                0);

            filter = (ServerFilter?)param;
            saved.CopyFrom(filter!);

            title = (RichTextWin?)Win3D_CreateWindow("FilterTitle", "RichTextWin", this, null);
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
                "ui_select_item", null, new Vector(0.225f, 0.175f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, (int)IDS_CLOSE, 0, 0);
            okButton = create_rich_text_button("FilterOk", "ui_select_item", new Vector(0.0f, -0.17f, -1.0f),
                new Vector(0.05f, 0.017f, 0.0f), false, IDS_ACCEPT, IDS_OK, 0, 0);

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

        public override bool handle_command(int command, WinControl? sender, int value)
        {
            if (command == RICHTEXTEDIT_ENTER)
            {
                if (items[0].data == sender)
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
            return base.handle_command(command, sender, value);
        }

        public override bool handle_message(uint message, WinControl? sender, int value)
        {
            if (message == WIN_CLICKED)
            {
                if (sender == okButton)
                {
                    read();
                    close();
                    return false;
                }
                if (sender == cancelButton)
                {
                    restore();
                    close();
                    return false;
                }
            }
            else if (message == TOGGLE_CHANGED)
            {
                read();
                return false;
            }
            return base.handle_message(message, sender, value);
        }
    }
}
