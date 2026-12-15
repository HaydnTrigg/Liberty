using System;
using System.Globalization;
using Liberty.Client.Common;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class ServerFilter : ServerFilterBase, IWindowSetup
{
    public bool FilterPing;

    public bool FilterLogin;

    public bool FilterVersion;

    public bool FilterPassword;

    public bool FilterLan;

    public uint MaxPing;

    public void CopyFrom(ServerFilter other)
    {
        FilterPing = other.FilterPing;
        FilterLogin = other.FilterLogin;
        FilterVersion = other.FilterVersion;
        FilterPassword = other.FilterPassword;
        FilterLan = other.FilterLan;
        MaxPing = other.MaxPing;
    }

    public ServerFilter()
    {
        FilterPing = false;
        FilterLogin = false;
        FilterVersion = false;
        FilterPassword = false;
        FilterLan = false;
        MaxPing = 1000;
    }

    public override bool Matches(ServerInfo server)
    {
        if (FilterPing && server.Ping > MaxPing)
        {
            return false;
        }
        if (FilterLogin && !LoginManager.Instance.HasLogin(server))
        {
            return false;
        }
        if (FilterVersion && server.Version != ClientMain.ClientVersion)
        {
            return false;
        }
        if (FilterPassword && server.RequiresPassword)
        {
            return false;
        }
        if (FilterLan && !server.Lan)
        {
            return false;
        }
        return true;
    }

    public static bool RunDialog(Window3D? parent, ServerFilter? filter)
    {
        WindowControl? dialog = (WindowControl?)WindowManager.CreateWindow(DialogType, DialogType, parent,
            filter);
        bool result = true;

        if (dialog != null)
        {
            dialog.CaptureMouse();

            int exitCode = 0;
            while (result && WindowManager.FindByType(DialogType) != null)
            {
                if (!ClientMain.PumpMessages(ref exitCode))
                {
                    result = false;
                }
                else
                {
                    double elapsed = FrameTiming.GetDelta();
                    WindowManager.Update(elapsed);
                    if (ClientMain.CurrentEnvironment != null)
                    {
                        ClientMain.CurrentEnvironment.Update((float)elapsed);
                    }
                }
            }
        }
        return result;
    }

    internal const string DialogType = "ServerFilterDialog";

    internal const float RowHeight = 0.03f;

    internal const float LabelWidthShort = 0.28f;

    internal const float LabelWidth = 0.38f;

    internal const float TitleX = -0.15f;

    internal const float TitleY = 0.19f;

    internal const float TitleWidth = 0.3f;

    internal const float TitleHeight = 0.04f;

    internal const float CheckX = -0.2f;

    internal const float RowZ = 0.0f;

    internal const float EditBoxWidth = 0.1f;

    internal const float LabelX = -0.17000000178813934f;

    internal const float EditBoxX = 0.14000000059604645f;

    internal const StringId IdsTitle = (StringId)0x60079;

    internal const StringId IdsAccept = (StringId)0xBDB;

    internal const int PingLength = 4;

    public class FilterDescription
    {
        public float Y;

        public float Z;

        public float CheckX;

        public float LabelX;

        public float EditBoxX;

        public bool HasEditBox;

        public StringId Label;

        public StringId ToolTip;
    }

    internal static readonly FilterDescription[] s_filters =
    {
        new FilterDescription { Y = 0.12f, Z = RowZ, CheckX = CheckX, LabelX = LabelX, EditBoxX = 0.12f, HasEditBox = true, Label = (StringId)0x60078, ToolTip = (StringId)7000 },
        new FilterDescription { Y = 0.06f, Z = RowZ, CheckX = CheckX, LabelX = LabelX, EditBoxX = EditBoxX, HasEditBox = false, Label = (StringId)0x60074, ToolTip = (StringId)7001 },
        new FilterDescription { Y = 0.0f, Z = RowZ, CheckX = CheckX, LabelX = LabelX, EditBoxX = EditBoxX, HasEditBox = false, Label = (StringId)0x60073, ToolTip = (StringId)7002 },
        new FilterDescription { Y = -0.06f, Z = RowZ, CheckX = CheckX, LabelX = LabelX, EditBoxX = EditBoxX, HasEditBox = false, Label = (StringId)0x60077, ToolTip = (StringId)7004 },
        new FilterDescription { Y = -0.12f, Z = RowZ, CheckX = CheckX, LabelX = LabelX, EditBoxX = EditBoxX, HasEditBox = false, Label = (StringId)0x60075, ToolTip = (StringId)7005 },
    };

    internal const int FilterCount = 5;

    internal static int s_itemCount = 1;

    public class FilterItem
    {
        public void Focus()
        {
            if (EditBox != null)
            {
                EditBox.Focus();
            }
        }

        public void Unfocus()
        {
            if (EditBox != null)
            {
                EditBox.Unfocus(false);
            }
        }

        public bool Click()
        {
            if (EditBox != null)
            {
                EditBox.Unfocus(false);
                if (EditBox.HitTest(WindowManager.GetMousePosition()) || Label.HitTest(WindowManager.GetMousePosition()))
                {
                    EditBox.Focus();
                    return true;
                }
            }
            return false;
        }

        public ToggleButtonControl Check { get => field ?? throw new InvalidOperationException("The row is not initialized."); private set; }


        public RichTextWindow Label { get => field ?? throw new InvalidOperationException("The row is not initialized."); private set; }


        public RichTextEditWindow? EditBox;

        internal void Initialize(WindowControl parent, FilterDescription description)
        {
            Check = parent.CreateToggleButton($"FilterCheck{s_itemCount}",
                "Interface\\NeuroNet\\Inventory\\check.3db", "Interface\\NeuroNet\\Inventory\\repairblackbox.3db",
                "ui_shipview_select", null, new Vector(description.CheckX, description.Y, description.Z), null, new Vector(0.012f, 0.012f, 0.0f),
                false, false, description.ToolTip, description.ToolTip);
            Check.SetDrawWire(true);

            Label = WindowManager.RequireNewWindow<RichTextWindow>($"FilterLabel{s_itemCount}", "RichTextWin", parent);
            {
                RenderDisplayList text = new RenderDisplayList();
                RichText.ReadInfocard(description.Label, text);
                Label.Clear();
                Label.Append(new StyleNode(TextStyle.Label));
                Label.Append(text);
            }
            Label.SetPosition(new Vector(description.LabelX, RowHeight * 0.5f + description.Y, description.Z) + parent.Offset);
            Label.SetSize(description.HasEditBox ? LabelWidthShort : LabelWidth, RowHeight);
            Label.Tip.TextId = description.ToolTip;
            Label.SetHasTip(true);
            Label.SetVerticalAlign(RichTextAlignment.Center);

            if (description.HasEditBox)
            {
                EditBox = WindowManager.RequireNewWindow<RichTextEditWindow>($"FilterData{s_itemCount}", "RichTextEditWin",
                    parent);
                EditBox.SetPosition(new Vector(description.EditBoxX, RowHeight * 0.5f + description.Y, description.Z) + parent.Offset);
                EditBox.SetSize(EditBoxWidth, RowHeight);
                EditBox.SetUseStyle(true);
                EditBox.SetIme(false);
                EditBox.GetStyle().Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
                EditBox.GetPrefix().Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
                EditBox.GetPrefix().Nodes.Add(new RdlEntry(new TextNode(" ", -1)));
                EditBox.SetMaxLength(PingLength);
                EditBox.SetOutline(true);
                EditBox.SetOutlineColor(InterfaceColors.LightBlueAlpha);
                EditBox.SetVerticalAlign(RichTextAlignment.Center);
            }
            else
            {
                EditBox = null;
            }
            s_itemCount++;
        }
    }

    public class ServerFilterDialog : WindowControl
    {
        public void Close()
        {
            ReleaseMouse();
            WindowManager.Destroy(this);
        }

        public void Restore()
        {
            Require(Filter).CopyFrom(Saved);
        }

        public RichTextWireButtonControl? AcceptButton;

        public ButtonControl? CancelButton;

        public RichTextWindow? Title;

        internal FilterItem[] _items = Arrays.New<FilterItem>(FilterCount);

        public ServerFilter? Filter;

        public ServerFilter Saved = new();

        public void Read()
        {
            if (Filter != null)
            {
                Filter.FilterPing = !_items[0].Check.State;
                Filter.FilterLogin = !_items[1].Check.State;
                Filter.FilterVersion = !_items[2].Check.State;
                Filter.FilterPassword = !_items[3].Check.State;
                Filter.FilterLan = !_items[4].Check.State;

                string text = "";
                Require(_items[0].EditBox).GetText(ref text, 16);
                Filter.MaxPing = (uint)LeadingNumber.Integer(text);
            }
        }

        public void Write()
        {
            if (Filter != null)
            {
                _items[0].Check.SetState(!Filter.FilterPing);
                _items[1].Check.SetState(!Filter.FilterLogin);
                _items[2].Check.SetState(!Filter.FilterVersion);
                _items[3].Check.SetState(!Filter.FilterPassword);
                _items[4].Check.SetState(!Filter.FilterLan);

                string text = Filter.MaxPing.ToString(CultureInfo.InvariantCulture);
                Require(_items[0].EditBox).SetText(text);
            }
        }

        public override bool Setup(Window3D? parent, IWindowSetup? setup)
        {
            if (!base.Setup(parent, null))
            {
                return false;
            }

            Offset.Z = -1.0f;
            SetModel("Interface\\NeuroNet\\MISC_bigblackplane.3db", null);
            CreateStatic("Filter_BG", "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp",
                Offset + new Vector(0.0f, 0.0f, 0.01f), null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false,
                0);

            ServerFilter filter = RequireSetup<ServerFilter>(setup);
            Filter = filter;
            Saved.CopyFrom(filter);

            Title = WindowManager.RequireNewWindow<RichTextWindow>("FilterTitle", "RichTextWin", this);
            Title.SetPosition(new Vector(TitleX, TitleY, 0.0f) + Offset);
            Title.SetSize(TitleWidth, TitleHeight);
            {
                RenderDisplayList text = new RenderDisplayList();
                RichText.ReadInfocard(IdsTitle, text);
                Title.Clear();
                Title.Append(new StyleNode(TextStyle.Text));
                Title.Append(new StyleNode(TextStyle.Title));
                Title.Append(text);
            }

            CancelButton = CreateButtonControl("FilterCancel", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.225f, 0.175f, -1.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            AcceptButton = CreateRichTextButton("FilterOk", "ui_select_item", new Vector(0.0f, -0.17f, -1.0f),
                new Vector(0.05f, 0.017f, 0.0f), false, IdsAccept, ResourceStrings.IdsOk, UserCommand.None);

            for (int filterIndex = 0; filterIndex < FilterCount; filterIndex++)
            {
                _items[filterIndex].Initialize(this, s_filters[filterIndex]);
            }

            Write();
            CaptureMouse();
            _items[0].Focus();
            return true;
        }

        public override bool OnKey(int key, in WindowKey state)
        {
            if (!state.Down && key == VirtualKeys.Escape)
            {
                Restore();
                Close();
                return true;
            }
            return false;
        }

        public override bool OnMouseButton(WindowEvent mouseEvent)
        {
            if (mouseEvent.Type == WindowEventType.Pressed)
            {
                for (int filterIndex = 0; filterIndex < FilterCount; filterIndex++)
                {
                    if (_items[filterIndex].Click())
                    {
                        break;
                    }
                }
            }
            return true;
        }

        public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
        {
            if (command == WindowCommand.EditEntered)
            {
                if (_items[0].EditBox == sender)
                {
                    _items[0].Unfocus();
                    Read();
                    return true;
                }
            }
            else if (command == WindowCommand.EditCancelled)
            {
                Restore();
                Close();
                return true;
            }
            return base.HandleCommand(command, sender, value);
        }

        public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
        {
            if (message == ControlNotification.Clicked)
            {
                if (sender == AcceptButton)
                {
                    Read();
                    Close();
                    return false;
                }
                if (sender == CancelButton)
                {
                    Restore();
                    Close();
                    return false;
                }
            }
            else if (message == ControlNotification.ToggleChanged)
            {
                Read();
                return false;
            }
            return base.HandleMessage(message, sender, value);
        }
    }
}
