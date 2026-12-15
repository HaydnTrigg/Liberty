using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class WindowControl : Window3D, IDataViewOwner
{
    public override WindowControl? AsControl()
    {
        return this;
    }

    public Vector GetPosition()
    {
        return Transform.Translation + Offset;
    }

    public void GetParentHardpoint(string? name, ref Transform hardpoint)
    {
        hardpoint = Transform.Identity;
        if (Parent != null)
        {
            WindowControl? control = Parent.AsControl();
            if (control != null)
            {
                control.GetHardpointTransform(name, ref hardpoint);
            }
        }
    }

    public void NotifyParent(ControlNotification message, int value)
    {
        if (Parent != null)
        {
            WindowControl? control = Parent.AsControl();
            if (control != null)
            {
                control.HandleMessage(message, AsControl(), value);
            }
        }
    }

    public Object3D Object = new();

    public Vector Offset;

    public WindowSize Size = new();

    public Vector MouseAreaOffset;

    public StringId ToolTip;

    public string ModelFile = "";

    public string Hardpoint = "";

    public bool HasCapture;

    public bool ZEnable;

    public Vector HomePosition;

    public IControlOwner? UserObject;

    public Transform HardpointTransform = Transform.Identity;

    public bool HardpointFound;

    public const int ToolTipIdStride = 4096;

    private const int ObjectToolTipIdFlag = 0x40000000;

    private static readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<object, global::System.Runtime.CompilerServices.StrongBox<long>> s_toolTipNumbers = new();

    private static long s_toolTipObjects;

    public static int ToolTipObjectId(object item, int offset = 0)
    {
        global::System.Diagnostics.Debug.Assert(offset >= 0 && offset < ToolTipIdStride);
        long number = s_toolTipNumbers.GetValue(item, static _ => new(++s_toolTipObjects)).Value;
        return (int)(ObjectToolTipIdFlag | ((number * ToolTipIdStride + offset) & (ObjectToolTipIdFlag - 1)));
    }

    public WindowControl()
    {
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        Size = new WindowSize(0.0f, 0.0f, 0.0f);
        HasCapture = false;
        ZEnable = false;
        ToolTip = StringId.None;
        UserObject = null;
        MouseAreaOffset = new Vector(0.0f, 0.0f, 0.0f);
        HardpointFound = false;
        ModelFile = "";
        Hardpoint = "";
    }

    protected override void Destruct()
    {
        if (HasCapture)
        {
            HasCapture = false;
            WindowManager.ReleaseCapture(this);
        }

        Object.Release();
        while (Child != null)
        {
            Window3D window = Child;
            window.OnClose();
            window.Delete();
        }
        base.OnClose();
        Object.Delete();
        base.Destruct();
    }

    public override void OnClose()
    {
        Object.Release();
        while (Child != null)
        {
            Window3D window = Child;
            window.OnClose();
            window.Delete();
        }
        base.OnClose();
    }

    public virtual void SetModel(string file, string? materials)
    {
        if (Object.Instance != -1 && string.Equals(ModelFile, file, global::System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ModelFile = file;
        Object.Release();
        if (file.Length != 0)
        {
            Object.Load(file, materials, false);
        }
        if (Object.Instance != -1)
        {
            EngineHost.Engine.SetTransform(Object.Instance, new Transform(Offset + Transform.Translation));
            EngineHost.Engine.UpdateInstance(Object.Instance, 0);
        }
        UpdateHardpoint();
    }

    public virtual void ReadIni(string file)
    {
        IniFileReader ini = new();
        if (!ini.Open(file) || !ini.FindHeader("BaseFrame") || !ini.IsHeader("BaseFrame"))
        {
            return;
        }

        while (ini.ReadValue())
        {
            if (ini.IsValue("mesh"))
            {
                SetModel(ini.GetValueString(), null);
            }
            else if (ini.IsValue("offset"))
            {
                Offset = ini.GetVector();
                if (Object.IsValid())
                {
                    EngineHost.Engine.SetPosition(Object.GetInstance(), Offset + Transform.Translation);
                    EngineHost.Engine.UpdateInstance(Object.GetInstance(), 0);
                }
            }
            else if (ini.IsValue("mouse_size"))
            {
                Size = ini.GetVector();
            }
            else if (ini.IsValue("no_z_enable"))
            {
                ZEnable = ini.GetValueNumber(0) != 0;
            }
            else if (ini.IsValue("z_order"))
            {
                ZOrder = (uint)DoubleToInt(ini.GetValueNumber(0));
            }
            else if (ini.IsValue("tooltip"))
            {
                ToolTip = (StringId)DoubleToInt(ini.GetValueNumber(0));
            }
        }

        while (ini.ReadHeader())
        {
            string name = ini.GetHeader();
            while (ini.ReadValue())
            {
                if (ini.IsValue("class_name"))
                {
                    WindowManager.CreateWindow(name, ini.GetValueString(), this, new IniWindowSetup(ini));
                    break;
                }
            }
        }
    }

    public virtual void SetOffset(in Vector offset)
    {
        Vector delta = offset - this.Offset;
        this.Offset = offset;
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            WindowControl? control = window.AsControl();
            if (control != null)
            {
                control.MoveHardpoint(delta);
            }
        }

        MoveTo(Parent != null ? Parent.Transform.Translation : Transform.Translation);
    }

    public virtual void CaptureMouse()
    {
        if (!HasCapture)
        {
            HasCapture = true;
            WindowManager.SetCapture(this);
        }
    }

    public virtual void ReleaseMouse()
    {
        if (HasCapture)
        {
            HasCapture = false;
            WindowManager.ReleaseCapture(this);
        }
    }

    public Transform MouseAreaTransform()
    {
        Transform mouseArea = Transform.Identity;
        if (Object.IsValid())
        {
            mouseArea = EngineHost.Engine.GetTransform(Object.Instance);
        }
        else
        {
            mouseArea.Translation = Transform.Translation + Offset;
        }
        mouseArea.Translation += MouseAreaOffset;
        mouseArea.Orientation = Matrix3.Identity;
        return mouseArea;
    }

    public override bool HitTest(in Vector mouse)
    {
        return HitTestOwn(mouse);
    }

    public bool HitTestOwn(in Vector mouse)
    {
        Transform mouseArea = MouseAreaTransform();
        bool hit = Size.Hit(mouseArea, mouse);
        if (hit)
        {
            if (Parent != null)
            {
                WindowControl? control = Parent.AsControl();
                if (control != null)
                {
                    control.HandleMessage(ControlNotification.MouseOver, AsControl(), 0);
                    if (ToolTip == StringId.None ||
                        control.HandleMessage(ControlNotification.HandlesToolTip, AsControl(), 0))
                    {
                        return hit;
                    }
                }
            }
            if (ToolTip != StringId.None && Active && Visible)
            {
                ShowToolTip();
            }
        }
        return hit;
    }

    public virtual void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.Id = ToolTipObjectId(this);
        tip.TextId = ToolTip;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        return OnMouseButtonOwn(mouseEvent);
    }

    public bool OnMouseButtonOwn(WindowEvent mouseEvent)
    {
        if (HasCapture && mouseEvent.Key == KeyMap.KeyButton0)
        {
            return true;
        }
        return HitTest(WindowManager.GetMousePosition());
    }

    public void DrawModel()
    {
        if (ClientConfig.IsOptionOn(ConfigOption.DrawStaticControls) && Object.IsValid())
        {
            OpenGl.Disable(GlCapability.DepthTest);
            Object.SetColor(InterfaceColors.LightBlueAlpha);
            Object.Draw(WindowManager.Camera, false, 1.0f);
            OpenGl.Disable(GlCapability.DepthTest);
        }
    }

    public override void Draw()
    {
        DrawModel();
        base.Draw();
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Show)
        {
            if (Parent != null)
            {
                MoveTo(Parent.Transform.Translation);
            }
            Show();
            return true;
        }
        if (command == WindowCommand.Hide)
        {
            Hide();
            return true;
        }
        return false;
    }

    public override void MoveTo(in Vector position)
    {
        Transform.Translation = position;
        if (Object.Instance != -1)
        {
            Vector modelPosition = Transform.Translation + Offset;
            EngineHost.Engine.SetPosition(Object.Instance, modelPosition);
            EngineHost.Engine.UpdateInstance(Object.Instance, 0);
        }
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.MoveTo(Transform.Translation);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
        if (Object.IsValid())
        {
            EngineHost.Engine.SetOrientation(Object.Instance, orientation);
            EngineHost.Engine.UpdateInstance(Object.Instance, 0);
        }
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.TurnTo(orientation);
        }
    }

    public virtual void UpdateHardpoint()
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            WindowControl? control = window.AsControl();
            if (control != null)
            {
                control.UpdateHardpoint();
            }
        }

        if (Parent != null)
        {
            HardpointTransform = Transform.Identity;
            WindowControl? control = Parent.AsControl();
            if (control != null)
            {
                HardpointFound = control.GetHardpointTransform(Hardpoint, ref HardpointTransform);
            }
            Parent.MoveTo(Parent.Transform.Translation);
        }
    }

    public virtual bool GetHardpointTransform(string? hardpoint, ref Transform hardpointTransform)
    {
        if (Object.IsValid())
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(Object.Instance);
            EngineHost.Engine.ReleaseArchetype(archetype);
            if (EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.FromName(hardpoint), out global::Liberty.Engine.Scene.HardpointInfo foundHardpoint))
            {
                hardpointTransform = new Transform(foundHardpoint.Orientation, foundHardpoint.Point);
                hardpointTransform.Translation += Offset;
                return true;
            }
        }
        hardpointTransform = Transform.Identity;
        hardpointTransform.Translation += Offset;
        return false;
    }

    public virtual WindowControl? FindChild(string? name)
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (string.CompareOrdinal(window.Name, name) == 0)
            {
                return window.AsControl();
            }
        }
        return null;
    }

    public void SetHidden(bool hidden)
    {
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            WindowControl? control = window.AsControl();
            if (control != null)
            {
                control.SetShown(!hidden);
            }
        }

        if (hidden)
        {
            Hide();
        }
        else
        {
            Show();
        }
    }

    public T MakeChild<T>(string? name, string type, IWindowSetup? setup = null)
        where T : Window3D
    {
        return WindowManager.RequireNewWindow<T>(name, type, this, setup);
    }

    public ButtonControl CreateButtonControl(string? name, string? model, string? secondMesh, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, StringId toolTip, StringId secondToolTip, UserCommand @event)
    {
        ButtonControl control = MakeChild<ButtonControl>(name, "ButtonControl");
        control.Initialize(model, secondMesh, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, secondToolTip, @event);
        return control;
    }

    public WireButtonControl CreateButton(string? name, string? sound, in Vector position, in Vector size, bool white, StringId toolTip, UserCommand command, FrameSides? sides = null)
    {
        WireButtonControl control = MakeChild<WireButtonControl>(name, "WireButtonControl");
        control.Initialize(sound, position, size, white, toolTip, command, sides);
        return control;
    }

    public WireStaticControl CreateWireStatic(string? name, in Vector position, in Vector size, bool white, StringId toolTip, FrameSides? sides = null)
    {
        WireStaticControl control = MakeChild<WireStaticControl>(name, "WireStaticControl");
        control.Initialize(position, size, white, toolTip, sides);
        return control;
    }

    public StaticControl CreateStatic(string? name, string? model, in Vector position, string? hardpoint, in Vector size, bool zEnable, bool zClear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, int forceRadius)
    {
        StaticControl control = MakeChild<StaticControl>(name, "StaticControl");
        control.Initialize(model, position, hardpoint, size, zEnable, zClear, noMeshRender, noWireRender, noColoring,
            renderToWindow, forceRadius);
        return control;
    }

    public TextControl CreateText(string? name, string? font, in Vector position, string? hardpoint, float width, float height, StringId ids, TextAlignment justification, StringId toolTip, bool topLeft)
    {
        TextControl control = MakeChild<TextControl>(name, "TextControl");
        control.Initialize(font, position, hardpoint, width, height, ids, justification, toolTip, topLeft);
        return control;
    }

    public EditControl CreateEdit(string? name, string? font, in Vector position, string? hardpoint, float width, float height, StringId ids, TextAlignment justification, StringId toolTip)
    {
        EditControl control = MakeChild<EditControl>(name, "EditControl");
        control.Initialize(font, position, hardpoint, width, height, ids, justification, toolTip, false);
        return control;
    }

    public ScrollControl CreateScrollControl(string? name, string? backMesh, in Vector backOffset, string? backHardpoint, in Vector backMouse, bool backNoMeshRender, string? nextButtonMesh, in Vector nextButtonOffset, string? nextButtonHardpoint, in Vector nextButtonMouse, bool nextButtonNoMeshRender, string? previousButtonMesh, in Vector previousButtonOffset, string? previousButtonHardpoint, in Vector previousButtonMouse, bool previousButtonNoMeshRender, string? thumbMesh, in Vector thumbFirstOffset, in Vector thumbLastOffset, string? thumbFirstHardpoint, string? thumbLastHardpoint, in Vector thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize, bool sliderBehavior)
    {
        ScrollControl control = MakeChild<ScrollControl>(name, "ScrollControl");
        control.Initialize(backMesh, backOffset, backHardpoint, backMouse, backNoMeshRender, nextButtonMesh, nextButtonOffset, nextButtonHardpoint,
            nextButtonMouse, nextButtonNoMeshRender, previousButtonMesh, previousButtonOffset, previousButtonHardpoint, previousButtonMouse, previousButtonNoMeshRender,
            thumbMesh, thumbFirstOffset, thumbLastOffset, thumbFirstHardpoint, thumbLastHardpoint, thumbMouse, thumbNoMeshRender, minRange,
            maxRange, pageSize, sliderBehavior);
        return control;
    }

    public ToggleButtonControl CreateToggleButton(string? name, string? model, string? secondMesh, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, StringId toolTip, StringId secondToolTip)
    {
        ToggleButtonControl control = MakeChild<ToggleButtonControl>(name, "ToggleButtonControl");
        control.Initialize(model, secondMesh, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, secondToolTip);
        return control;
    }

    public ShipViewControl CreateShipView(string? name, in Vector rotationSpeed, in Vector offset, in Vector ypr, in Vector viewSize, string? hardpoint, in Rgba rectangleColor, in Rgba wireColor)
    {
        ShipViewControl control = MakeChild<ShipViewControl>(name, "ShipViewControl");
        control.Initialize(rotationSpeed, offset, ypr, viewSize, hardpoint, rectangleColor, wireColor);
        return control;
    }

    public CargoBarControl CreateCargobar(string? name, string model, in Vector offset, string? hardpointName, in Vector mouseSize, StringId labelIds, Rgba color)
    {
        CargoBarControl control = MakeChild<CargoBarControl>(name, "CargoBarControl");
        control.Initialize(model, offset, hardpointName, mouseSize, labelIds, color);
        return control;
    }

    public RichTextWindow CreateRichText(string? name, float width, float height, in Vector position, bool autoScrollBar)
    {
        RichTextWindow window = MakeChild<RichTextWindow>(name, "RichTextWin");
        window.SetSize(width, height);
        window.SetPosition(position);
        window.SetAutoScrollBar(autoScrollBar);
        return window;
    }

    public virtual void SetModelOffset(Vector offset)
    {
        this.Offset = offset;
        if (Object.Instance != -1)
        {
            Vector modelPosition = offset + Transform.Translation;
            EngineHost.Engine.SetPosition(Object.Instance, modelPosition);
            EngineHost.Engine.UpdateInstance(Object.Instance, 0);
        }
    }

    public virtual void OnEditChanged(string? text)
    {
    }

    public virtual void ShowAt(Vector offset)
    {
    }

    public virtual void CloseVendorWindow()
    {
    }

    public virtual void SetScrollRange(int first, int last)
    {
    }

    public virtual void SetScrollPosition(int position)
    {
    }

    public virtual int GetScrollPosition()
    {
        return 0;
    }

    public virtual void ReplaceText(string? text)
    {
    }

    public virtual void ReplaceTextIds(StringId ids)
    {
    }

    public virtual void SetClickable(bool clickable)
    {
    }

    public virtual void SetDrawDisabled(bool drawDisabled)
    {
    }

    public virtual void SetRotate(bool rotate)
    {
    }

    public virtual void SetDrawWire(bool drawWire)
    {
    }

    public virtual void SetCustomColor(Rgba color, bool use)
    {
    }

    public virtual void SetSelected(bool selected)
    {
    }

    public virtual void SetToolTip(StringId ids)
    {
        ToolTip = ids;
    }

    public virtual void MoveHardpoint(in Vector delta)
    {
        HardpointTransform.Translation += delta;
    }

    public virtual bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        return false;
    }

    public virtual Matrix3 GetHardpointOrientation()
    {
        if (Parent != null && HardpointFound && Parent.AsControl() != null)
        {
            return HardpointTransform.Orientation;
        }
        Matrix3 identity = Matrix3.Identity;
        return identity;
    }

    public virtual Vector GetHardpointPosition()
    {
        if (Parent != null && HardpointFound && Parent.AsControl() != null)
        {
            return HardpointTransform.Translation;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public UIScroll CreateScroll(string? name, in Vector position, float width, float height, int first, int last, int page, bool horizontal)
    {
        UIPage.ScrollParameters description = new();
        description.Height = height;
        description.Width = width;
        description.First = (float)first;
        description.Last = (float)last;
        description.Page = (float)page;
        description.Step = 1.0f;
        description.Horizontal = horizontal;
        UIScroll scroll = MakeChild<UIScroll>(name, "UIScroll", description);
        scroll.SetOrigin(position);
        scroll.SetScrollValue(0.0f);
        scroll.SetHorizontal(horizontal);
        return scroll;
    }

    public UICycle CreateCycle(string? name, in Vector position, float width, float height, int first, int last, int page, bool horizontal)
    {
        UIPage.ScrollParameters description = new();
        description.Height = height;
        description.Width = width;
        description.First = (float)first;
        description.Last = (float)last;
        description.Page = (float)page;
        description.Step = 1.0f;
        description.Horizontal = horizontal;
        UICycle cycle = MakeChild<UICycle>(name, "UICycle", description);
        cycle.SetOrigin(position);
        cycle.SetScrollValue(0.0f);
        cycle.SetHorizontal(horizontal);
        return cycle;
    }

    public UITextEdit CreateTextEdit(string? name, in Vector position, float width, float height, string text)
    {
        UIPage.TextParameters description = new();
        description.Height = height;
        description.Width = width;
        description.Text = text;
        UITextEdit edit = MakeChild<UITextEdit>(name, "UITextEdit", description);
        edit.SetPosition(position);
        return edit;
    }

    public RichTextWireButtonControl CreateRichTextButton(string? name, string? sound, in Vector position, in Vector size, bool white, StringId toolTip, StringId infocard, UserCommand command, FrameSides? sides = null)
    {
        RichTextWireButtonControl control = MakeChild<RichTextWireButtonControl>(name, "RichTextWireButtonControl");
        control.Initialize(sound, position, size, white, toolTip, infocard, command, sides);
        return control;
    }
}
