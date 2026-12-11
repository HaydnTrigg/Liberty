
namespace Liberty.Client;
using static Liberty.Client.WinControl_cpp;

public partial class WinControl
{
    public WinControl()
    {
        offset = new Vector(0.0f, 0.0f, 0.0f);
        size = new WinSize(0.0f, 0.0f, 0.0f);
        hasCapture = false;
        zEnable = false;
        toolTip = 0;
        userValue = 0;
        userObject = null;
        mouseAreaOffset = new Vector(0.0f, 0.0f, 0.0f);
        hardpointFound = false;
        modelFile = "";
        hardpoint = "";
    }

    protected override void Destruct()
    {
        if (hasCapture)
        {
            hasCapture = false;
            Win3D_ReleaseCapture(this);
        }

        @object.release();
        while (child != null)
        {
            Win3D window = child;
            window.on_close();
            window.Delete();
        }
        base.on_close();
        @object.Delete();
        base.Destruct();
    }

    public override void on_close()
    {
        @object.release();
        while (child != null)
        {
            Win3D window = child;
            window.on_close();
            window.Delete();
        }
        base.on_close();
    }

    public virtual void set_model(string? file, string? materials)
    {
        if (@object.instance != -1 && string.Equals(modelFile, file ?? "", global::System.StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        modelFile = file!;
        @object.release();
        if (file!.Length != 0)
        {
            @object.load(file, materials, false);
        }
        if (@object.instance != -1)
        {
            EngineHost.Engine.SetTransform(@object.instance, new Transform(offset + transform.Translation));
            EngineHost.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        update_hardpoint();
    }

    public virtual void read_ini(string? file)
    {
        INI_Reader ini = new();
        if (!ini.open(file) || !ini.find_header("BaseFrame") || !ini.is_header("BaseFrame"))
        {
            return;
        }

        while (ini.read_value())
        {
            if (ini.is_value("mesh"))
            {
                set_model(ini.get_value_string(), null);
            }
            else if (ini.is_value("offset"))
            {
                offset = ini.get_vector();
                if (@object.is_valid())
                {
                    EngineHost.Engine.SetPosition(@object.get_instance(), offset + transform.Translation);
                    EngineHost.Engine.UpdateInstance(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
            }
            else if (ini.is_value("mouse_size"))
            {
                size = ini.get_vector();
            }
            else if (ini.is_value("no_z_enable"))
            {
                zEnable = ini.value_num(0) != 0;
            }
            else if (ini.is_value("z_order"))
            {
                zOrder = (uint)DoubleToInt(ini.value_num(0));
            }
            else if (ini.is_value("tooltip"))
            {
                toolTip = DoubleToInt(ini.value_num(0));
            }
        }

        while (ini.read_header())
        {
            string name = ini.get_header_ptr();
            while (ini.read_value())
            {
                if (ini.is_value("class_name"))
                {
                    Win3D_CreateWindow(name, ini.get_value_string(), this, ini);
                    break;
                }
            }
        }
    }

    public virtual void set_offset(in Vector offset)
    {
        Vector delta = offset - this.offset;
        this.offset = offset;
        for (Win3D? window = child; window != null; window = window.next)
        {
            WinControl? control = window.as_control();
            if (control != null)
            {
                control.move_hardpoint(delta);
            }
        }

        move_to(parent != null ? parent.transform.Translation : transform.Translation);
    }

    public virtual void capture_mouse()
    {
        if (!hasCapture)
        {
            hasCapture = true;
            Win3D_SetCapture(this);
        }
    }

    public virtual void release_mouse()
    {
        if (hasCapture)
        {
            hasCapture = false;
            Win3D_ReleaseCapture(this);
        }
    }

    public Transform mouse_area_transform()
    {
        Transform t = Transform.Identity;
        if (@object.is_valid())
        {
            t = EngineHost.Engine.GetTransform(@object.instance);
        }
        else
        {
            t.Translation = transform.Translation + offset;
        }
        t.Translation += mouseAreaOffset;
        t.Orientation = Matrix3.Identity;
        return t;
    }

    public override bool hit_test(in Vector mouse)
    {
        return hit_test_Own(mouse);
    }

    public bool hit_test_Own(in Vector mouse)
    {
        Transform t = mouse_area_transform();
        bool hit = size.hit(t, mouse);
        if (hit)
        {
            if (parent != null)
            {
                WinControl? control = parent.as_control();
                if (control != null)
                {
                    control.handle_message(WIN_MOUSE_OVER, as_control(), 0);
                    if (toolTip == 0 ||
                        control.handle_message(WIN_HANDLES_TOOLTIP, as_control(), 0))
                    {
                        return hit;
                    }
                }
            }
            if (toolTip != 0 && active && visible)
            {
                show_tool_tip();
            }
        }
        return hit;
    }

    public virtual void show_tool_tip()
    {
        using ToolTipInfo tip = new();
        tip.id = ToolTip_ObjectId(this);
        tip.ids = (uint)toolTip;
        ToolTip_Request(tip);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        return on_mouse_button_Own(@event);
    }

    public bool on_mouse_button_Own(WinEvent? @event)
    {
        if (hasCapture && @event!.key == KEY_BUTTON0)
        {
            return true;
        }
        return hit_test(Win3D_GetMousePosition());
    }

    public void draw_model()
    {
        if (ConfigOptionOn(CONFIG_DRAW_STATIC_CONTROLS) && @object.is_valid())
        {
            glDisable(GL_DEPTH_TEST);
            @object.set_color(colorLightBlueAlpha);
            @object.draw(interfaceCamera, false, 1.0f, 0);
            glDisable(GL_DEPTH_TEST);
        }
    }

    public override void draw()
    {
        draw_model();
        base.draw();
    }

    public override bool handle_command(int command, WinControl? sender, int value)
    {
        if (command == WIN_COMMAND_SHOW)
        {
            if (parent != null)
            {
                move_to(parent.transform.Translation);
            }
            show();
            return true;
        }
        if (command == WIN_COMMAND_HIDE)
        {
            hide();
            return true;
        }
        return false;
    }

    public override void move_to(in Vector position)
    {
        transform.Translation = position;
        if (@object.instance != -1)
        {
            Vector at = transform.Translation + offset;
            EngineHost.Engine.SetPosition(@object.instance, at);
            EngineHost.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        for (Win3D? window = child; window != null; window = window.next)
        {
            window.move_to(transform.Translation);
        }
    }

    public override void turn_to(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
        if (@object.is_valid())
        {
            EngineHost.Engine.SetOrientation(@object.instance, orientation);
            EngineHost.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        for (Win3D? window = child; window != null; window = window.next)
        {
            window.turn_to(orientation);
        }
    }

    public virtual void update_hardpoint()
    {
        for (Win3D? window = child; window != null; window = window.next)
        {
            WinControl? control = window.as_control();
            if (control != null)
            {
                control.update_hardpoint();
            }
        }

        if (parent != null)
        {
            hardpointTransform = Transform.Identity;
            WinControl? control = parent.as_control();
            if (control != null)
            {
                hardpointFound = control.get_hardpoint_transform(hardpoint, ref hardpointTransform);
            }
            parent.move_to(parent.transform.Translation);
        }
    }

    public virtual bool get_hardpoint_transform(string? hardpoint, ref Transform transform)
    {
        if (@object.is_valid())
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(@object.instance);
            EngineHost.Engine.ReleaseArchetype(archetype);
            if (EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(hardpoint), out global::Liberty.Engine.Scene.HardpointInfo info))
            {
                transform = new Transform(info.Orientation, info.Point);
                transform.Translation += offset;
                return true;
            }
        }
        transform = Transform.Identity;
        transform.Translation += offset;
        return false;
    }

    public virtual WinControl? find_child(string? name)
    {
        for (Win3D? window = child; window != null; window = window.next)
        {
            if (string.CompareOrdinal(window.name, name) == 0)
            {
                return window.as_control();
            }
        }
        return null;
    }

    public void set_hidden(bool hidden)
    {
        for (Win3D? window = child; window != null; window = window.next)
        {
            WinControl? control = window.as_control();
            if (control != null)
            {
                control.set_shown(!hidden);
            }
        }

        if (hidden)
        {
            hide();
        }
        else
        {
            show();
        }
    }

    public ButtonControl? create_button_control(string? name, string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, int toolTip, int toolTip2, int @event)
    {
        ButtonControl? control = (ButtonControl?)Win3D_CreateWindow(name, "ButtonControl", this, null);
        if (control != null)
        {
            control.init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, toolTip2, @event);
        }
        return control;
    }

    public WireButtonControl? create_button(string? name, string? sound, in Vector position, in Vector size, bool white, int toolTip, int command, int sides)
    {
        WireButtonControl? control =
            (WireButtonControl?)Win3D_CreateWindow(name, "WireButtonControl", this, null);
        if (control != null)
        {
            control.init(sound, position, size, white, toolTip, command, sides);
        }
        return control;
    }

    public WireStaticControl? create_wire_static(string? name, in Vector position, in Vector size, bool white, int toolTip, int sides)
    {
        WireStaticControl? control =
            (WireStaticControl?)Win3D_CreateWindow(name, "WireStaticControl", this, null);
        if (control != null)
        {
            control.init(position, size, white, toolTip, sides);
        }
        return control;
    }

    public StaticControl? create_static(string? name, string? model, in Vector position, string? hardpoint, in Vector size, bool zEnable, bool zclear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, int forceRadius)
    {
        StaticControl? control = (StaticControl?)Win3D_CreateWindow(name, "StaticControl", this, null);
        if (control != null)
        {
            control.init(model, position, hardpoint, size, zEnable, zclear, noMeshRender, noWireRender, noColoring,
                renderToWindow, forceRadius);
        }
        return control;
    }

    public TextControl? create_text(string? name, string? font, in Vector position, string? hardpoint, float width, float height, int ids, int justification, int toolTip, bool topLeft)
    {
        TextControl? control = (TextControl?)Win3D_CreateWindow(name, "TextControl", this, null);
        if (control != null)
        {
            control.init(font, position, hardpoint, width, height, (uint)ids, justification, toolTip, topLeft);
        }
        return control;
    }

    public EditControl? create_edit(string? name, string? font, in Vector position, string? hardpoint, float width, float height, int ids, int justification, int toolTip)
    {
        EditControl? control = (EditControl?)Win3D_CreateWindow(name, "EditControl", this, null);
        if (control != null)
        {
            control.init(font, position, hardpoint, width, height, (uint)ids, justification, toolTip, false);
        }
        return control;
    }

    public ScrollControl? create_scroll_control(string? name, string? backMesh, in Vector backOffset, string? backHp, in Vector backMouse, bool backNoMeshRender, string? nextbMesh, in Vector nextbOffset, string? nextbHp, in Vector nextbMouse, bool nextbNoMeshRender, string? prevbMesh, in Vector prevbOffset, string? prevbHp, in Vector prevbMouse, bool prevbNoMeshRender, string? thumbMesh, in Vector thumbOffset0, in Vector thumbOffset1, string? thumbHp0, string? thumbHp1, in Vector thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize, bool sliderBehavior)
    {
        ScrollControl? control = (ScrollControl?)Win3D_CreateWindow(name, "ScrollControl", this, null);
        if (control != null)
        {
            control.init(backMesh, backOffset, backHp, backMouse, backNoMeshRender, nextbMesh, nextbOffset, nextbHp,
                nextbMouse, nextbNoMeshRender, prevbMesh, prevbOffset, prevbHp, prevbMouse, prevbNoMeshRender,
                thumbMesh, thumbOffset0, thumbOffset1, thumbHp0, thumbHp1, thumbMouse, thumbNoMeshRender, minRange,
                maxRange, pageSize, sliderBehavior);
        }
        return control;
    }

    public ToggleButtonControl? create_toggle_button(string? name, string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool noColorChange, int toolTip, int toolTip2)
    {
        ToggleButtonControl? control =
            (ToggleButtonControl?)Win3D_CreateWindow(name, "ToggleButtonControl", this, null);
        if (control != null)
        {
            control.init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, noColorChange, toolTip, toolTip2);
        }
        return control;
    }

    public ShipViewControl? create_ship_view(string? name, in Vector rotSpeed, in Vector offset, in Vector ypr, in Vector viewSize, string? hardpoint, in RGBA rectColor, in RGBA wireColor)
    {
        ShipViewControl? control = (ShipViewControl?)Win3D_CreateWindow(name, "ShipViewControl", this, null);
        if (control != null)
        {
            control.init(rotSpeed, offset, ypr, viewSize, hardpoint, rectColor, wireColor);
        }
        return control;
    }

    public CargoBarControl? create_cargobar(string? name, string? model, in Vector offset, string? hardpointName, in Vector mouseSize, int labelIds, RGBA color)
    {
        CargoBarControl? control = (CargoBarControl?)Win3D_CreateWindow(name, "CargoBarControl", this, null);
        if (control != null)
        {
            control.init(model, offset, hardpointName, mouseSize, labelIds, color);
        }
        return control;
    }

    public RichTextWin? create_rich_text(string? name, float width, float height, in Vector position, bool autoScrollBar)
    {
        RichTextWin? window = (RichTextWin?)Win3D_CreateWindow(name, "RichTextWin", this, null);
        if (window != null)
        {
            window.set_size(width, height);
            window.set_position(position);
            window.set_auto_scroll_bar(autoScrollBar);
        }
        return window;
    }

    public virtual void set_model_offset(Vector offset)
    {
        this.offset = offset;
        if (@object.instance != -1)
        {
            Vector at = offset + transform.Translation;
            EngineHost.Engine.SetPosition(@object.instance, at);
            EngineHost.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public virtual void on_edit_changed(string? text)
    {
    }

    public virtual void show_at(Vector offset)
    {
    }

    public virtual void close_vendor()
    {
    }

    public virtual void set_scroll_range(int first, int last)
    {
    }

    public virtual void set_scroll_pos(int position)
    {
    }

    public virtual int get_scroll_pos()
    {
        return 0;
    }

    public virtual void replace_text(string? text)
    {
    }

    public virtual void replace_text_ids(uint ids)
    {
    }

    public virtual void set_clickable(bool clickable)
    {
    }

    public virtual void set_draw_disabled(bool drawDisabled)
    {
    }

    public virtual void set_rotate(bool rotate)
    {
    }

    public virtual void set_draw_wire(bool drawWire)
    {
    }

    public virtual void set_custom_color(RGBA color, bool use)
    {
    }

    public virtual void set_selected(bool selected)
    {
    }

    public virtual void set_tool_tip(int ids)
    {
        toolTip = ids;
    }

    public virtual void move_hardpoint(in Vector delta)
    {
        hardpointTransform.Translation += delta;
    }

    public virtual bool handle_message(uint message, WinControl? sender, int value)
    {
        return false;
    }

    public virtual Matrix3 get_hardpoint_orientation()
    {
        if (parent != null && hardpointFound && parent.as_control() != null)
        {
            return hardpointTransform.Orientation;
        }
        Matrix3 identity = Matrix3.Identity;
        return identity;
    }

    public virtual Vector get_hardpoint_position()
    {
        if (parent != null && hardpointFound && parent.as_control() != null)
        {
            return hardpointTransform.Translation;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public UIScroll? create_scroll(string? name, in Vector position, float width, float height, int first, int last, int page, bool horizontal)
    {
        UIPage.ScrollParams desc = new();
        desc.height = height;
        desc.width = width;
        desc.first = (float)first;
        desc.last = (float)last;
        desc.page = (float)page;
        desc.step = 1.0f;
        desc.horizontal = horizontal;
        UIScroll? scroll = (UIScroll?)Win3D_CreateWindow(name, "UIScroll", this, desc);
        if (scroll != null)
        {
            scroll.set_origin(position);
            scroll.set_pos(0.0f);
            scroll.set_horizontal(horizontal);
        }
        return scroll;
    }

    public UICycle? create_cycle(string? name, in Vector position, float width, float height, int first, int last, int page, bool horizontal)
    {
        UIPage.ScrollParams desc = new();
        desc.height = height;
        desc.width = width;
        desc.first = (float)first;
        desc.last = (float)last;
        desc.page = (float)page;
        desc.step = 1.0f;
        desc.horizontal = horizontal;
        UICycle? cycle = (UICycle?)Win3D_CreateWindow(name, "UICycle", this, desc);
        if (cycle != null)
        {
            cycle.set_origin(position);
            cycle.set_pos(0.0f);
            cycle.set_horizontal(horizontal);
        }
        return cycle;
    }

    public UITextEdit? create_text_edit(string? name, in Vector position, float width, float height, string? text)
    {
        UIPage.TextParams desc = new();
        desc.height = height;
        desc.width = width;
        desc.text = text;
        UITextEdit? edit = (UITextEdit?)Win3D_CreateWindow(name, "UITextEdit", this,
            desc);
        if (edit != null)
        {
            edit.set_position(position);
        }
        return edit;
    }

    public RichTextWireButtonControl? create_rich_text_button(string? name, string? sound, in Vector position, in Vector size, bool white, int toolTip, uint infocard, int command, int sides)
    {
        RichTextWireButtonControl? control = (RichTextWireButtonControl?)Win3D_CreateWindow(name,
            "RichTextWireButtonControl", this, null);
        if (control != null)
        {
            control.init(sound, position, size, white, toolTip, infocard, command, sides);
        }
        return control;
    }
}

public partial struct WinSize
{
    public readonly bool hit(in Transform transform, in Vector mouse)
    {
        if (x == 0.0f && y == 0.0f && z == 0.0f)
        {
            return false;
        }

        Vector origin = -transform.Translation;
        Vector at = transform.InverseRotateTranslate(mouse);
        Vector dir = at - origin;
        if (dir.X != 0.0f)
        {
            float t = -(origin.X / dir.X);
            if (t > 0.0f)
            {
                Vector p = dir * t + origin;
                if (global::System.MathF.Abs(p.Y) < y && global::System.MathF.Abs(p.Z) < z)
                {
                    return true;
                }
            }
        }
        if (dir.Y != 0.0f)
        {
            float t = -(origin.Y / dir.Y);
            if (t > 0.0f)
            {
                Vector p = dir * t + origin;
                if (global::System.MathF.Abs(p.X) < x && global::System.MathF.Abs(p.Z) < z)
                {
                    return true;
                }
            }
        }
        if (dir.Z != 0.0f)
        {
            float t = -(origin.Z / dir.Z);
            if (t > 0.0f)
            {
                Vector p = dir * t + origin;
                if (global::System.MathF.Abs(p.Y) < y && global::System.MathF.Abs(p.X) < x)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void set(Object3D? model)
    {
        global::System.Span<float> box = stackalloc float[6];
        if (!model!.get_bounding_box(box))
        {
            return;
        }

        x = box[0];
        y = box[2];
        z = 0.0f;
    }
}

internal static partial class WinControl_cpp
{
}
