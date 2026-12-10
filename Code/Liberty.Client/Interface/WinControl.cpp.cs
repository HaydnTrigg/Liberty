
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
        userData1 = 0;
        userData2 = 0;
        attached = true;
        mouseAreaUnrotated = true;
        mouseAreaOffset = new Vector(0.0f, 0.0f, 0.0f);
        position = new Vector(0.0f, 0.0f, 10000.0f);
        hardpointFound = false;
        modelFile = "";
        hardpoint = "";
        unknown2D2 = false;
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
        if (@object.instance != -1 && CRuntime.StrICmp(modelFile, file) == 0)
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
            DALib.Engine.SetTransform(@object.instance, new Transform(offset + transform.Translation));
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        update_hardpoint();
    }

    public virtual void post_draw()
    {
    }

    public virtual bool has_name(string? name)
    {
        return string.CompareOrdinal(this.name, name) == 0;
    }

    public virtual void read_ini(string? file)
    {
        using INI_Reader ini = new();
        if (!ini.open(file, false) || !ini.find_header("BaseFrame") || !ini.is_header("BaseFrame"))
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
                    DALib.Engine.SetPosition(@object.get_instance(), offset + transform.Translation);
                    DALib.Engine.UpdateInstance(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
            string name = Text.Fit(ini.get_header_ptr(), 255);
            while (ini.read_value())
            {
                if (ini.is_value("class_name"))
                {
                    Win3D_CreateWindow(name, ini.get_value_string(), this, MsgArg.Of(ini));
                    break;
                }
            }
        }
    }

    public virtual void write_ini(CFile? file)
    {
    }

    public virtual void unknown78(uint unknown)
    {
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
            t = DALib.Engine.GetTransform(@object.instance);
        }
        else
        {
            t.Translation = transform.Translation + offset;
        }
        t.Translation += mouseAreaOffset;
        if (mouseAreaUnrotated)
        {
            t.Orientation = Matrix3.Identity;
        }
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
                    control.handle_message(WIN_MOUSE_OVER, MsgArg.Of(as_control()), 0);
                    if (toolTip == 0 ||
                        control.handle_message(WIN_HANDLES_TOOLTIP, MsgArg.Of(as_control()), 0) != 0)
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
        if (GetConfigOption((int)CONFIG_DRAW_STATIC_CONTROLS) != 0 && @object.is_valid())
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
        post_draw();
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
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
            Vector at = attached ? transform.Translation + offset : transform.Translation;
            DALib.Engine.SetPosition(@object.instance, at);
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
            DALib.Engine.SetOrientation(@object.instance, orientation);
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
            int archetype = DALib.Engine.GetInstanceArchetype(@object.instance);
            DALib.Engine.ReleaseArchetype(archetype);
            if (DALib.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.Of(hardpoint), out global::Liberty.Engine.Scene.HardpointInfo info))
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
                control.handle_message(WIN_HIDE, hidden, 0);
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

    public ButtonControl? create_button_control(string? name, string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2, int @event)
    {
        ButtonControl? control = (ButtonControl?)Win3D_CreateWindow(name, "ButtonControl", this, 0);
        if (control != null)
        {
            control.init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
                noColorChange, zEnable, toolTip, toolTip2, @event);
        }
        return control;
    }

    public WireButtonControl? create_button(string? name, string? sound, in Vector position, in Vector size, bool white, bool zEnable, int toolTip, int command, int sides)
    {
        WireButtonControl? control =
            (WireButtonControl?)Win3D_CreateWindow(name, "WireButtonControl", this, 0);
        if (control != null)
        {
            control.init(sound, position, size, white, zEnable, toolTip, command, sides);
        }
        return control;
    }

    public WireStaticControl? create_wire_static(string? name, in Vector position, in Vector size, bool white, bool zEnable, int toolTip, int sides)
    {
        WireStaticControl? control =
            (WireStaticControl?)Win3D_CreateWindow(name, "WireStaticControl", this, 0);
        if (control != null)
        {
            control.init(position, size, white, zEnable, toolTip, sides);
        }
        return control;
    }

    public StaticControl? create_static(string? name, string? model, in Vector position, string? hardpoint, in Vector size, bool zEnable, bool zclear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, bool noClearRender, int forceRadius, int rotationSpeed, bool enableRotation, in Vector start)
    {
        StaticControl? control = (StaticControl?)Win3D_CreateWindow(name, "StaticControl", this, 0);
        if (control != null)
        {
            control.init(model, position, hardpoint, size, zEnable, zclear, noMeshRender, noWireRender, noColoring,
                renderToWindow, noClearRender, forceRadius, rotationSpeed, enableRotation, start);
        }
        return control;
    }

    public TextControl? create_text(string? name, string? font, in Vector position, string? hardpoint, float width, float height, float unused, int ids, int justification, int toolTip, bool topLeft)
    {
        TextControl? control = (TextControl?)Win3D_CreateWindow(name, "TextControl", this, 0);
        if (control != null)
        {
            control.init(font, position, hardpoint, width, height, unused, (uint)ids, justification, toolTip, topLeft);
        }
        return control;
    }

    public TextControl? create_edit(string? name, string? font, in Vector position, string? hardpoint, float width, float height, float unused, int ids, int justification, int toolTip)
    {
        TextControl? control = (TextControl?)Win3D_CreateWindow(name, "EditControl", this, 0);
        if (control != null)
        {
            control.init(font, position, hardpoint, width, height, unused, (uint)ids, justification, toolTip, false);
        }
        return control;
    }

    public ScrollControl? create_scroll_control(string? name, string? backMesh, in Vector backOffset, string? backHp, in Vector backMouse, bool backNoMeshRender, string? nextbMesh, in Vector nextbOffset, string? nextbHp, in Vector nextbMouse, bool nextbNoMeshRender, string? prevbMesh, in Vector prevbOffset, string? prevbHp, in Vector prevbMouse, bool prevbNoMeshRender, string? thumbMesh, in Vector thumbOffset0, in Vector thumbOffset1, string? thumbHp0, string? thumbHp1, in Vector thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize, bool sliderBehavior, bool zEnable)
    {
        ScrollControl? control = (ScrollControl?)Win3D_CreateWindow(name, "ScrollControl", this, 0);
        if (control != null)
        {
            control.init(backMesh, backOffset, backHp, backMouse, backNoMeshRender, nextbMesh, nextbOffset, nextbHp,
                nextbMouse, nextbNoMeshRender, prevbMesh, prevbOffset, prevbHp, prevbMouse, prevbNoMeshRender,
                thumbMesh, thumbOffset0, thumbOffset1, thumbHp0, thumbHp1, thumbMouse, thumbNoMeshRender, minRange,
                maxRange, pageSize, sliderBehavior, zEnable);
        }
        return control;
    }

    public ToggleButtonControl? create_toggle_button(string? name, string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2)
    {
        ToggleButtonControl? control =
            (ToggleButtonControl?)Win3D_CreateWindow(name, "ToggleButtonControl", this, 0);
        if (control != null)
        {
            control.init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
                noColorChange, zEnable, toolTip, toolTip2);
        }
        return control;
    }

    public ShipViewControl? create_ship_view(string? name, in Vector rotSpeed, in Vector offset, in Vector ypr, in Vector viewSize, string? hardpoint, bool showRect, bool showWireframe, in RGBA rectColor, in RGBA wireColor)
    {
        ShipViewControl? control = (ShipViewControl?)Win3D_CreateWindow(name, "ShipViewControl", this, 0);
        if (control != null)
        {
            control.init(rotSpeed, offset, ypr, viewSize, hardpoint, showRect, showWireframe, rectColor, wireColor);
        }
        return control;
    }

    public CargoBarControl? create_cargobar(string? name, string? model, in Vector offset, string? hardpointName, in Vector mouseSize, bool horizontal, int labelIds, RGBA color, RGBA highlight)
    {
        CargoBarControl? control = (CargoBarControl?)Win3D_CreateWindow(name, "CargoBarControl", this, 0);
        if (control != null)
        {
            control.init(model, offset, hardpointName, mouseSize, horizontal, labelIds, color, highlight);
        }
        return control;
    }

    public RichTextWin? create_rich_text(string? name, float width, float height, in Vector position, bool autoScrollBar)
    {
        RichTextWin? window = (RichTextWin?)Win3D_CreateWindow(name, "RichTextWin", this, 0);
        if (window != null)
        {
            window.set_size(width, height);
            window.set_position(position);
            window.set_auto_scroll_bar(autoScrollBar);
        }
        return window;
    }

    public virtual void move_hardpoint(in Vector delta)
    {
        hardpointTransform.Translation += delta;
    }

    public virtual int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_HIDE:
                if (arg1 == 1)
                {
                    hide();
                }
                else
                {
                    show();
                }
                return 1;

            case WIN_DISABLE:
                active = arg1 == 0;
                return 1;

            case WIN_SET_POSITION:
                move_to((Vector)arg1.Ref!);
                return 1;

            case WIN_SET_OFFSET:
                offset = (Vector)arg1.Ref!;
                if (@object.instance != -1)
                {
                    Vector at = attached ? offset + transform.Translation : transform.Translation;
                    DALib.Engine.SetPosition(@object.instance, at);
                    DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
                return 0;

            case WIN_GET_OFFSET:
                arg1.AsObject<global::System.Runtime.CompilerServices.StrongBox<Vector>>()!.Value = offset;
                return 0;

            case WIN_SET_ORIENTATION:
                if (@object.instance != -1)
                {
                    Transform t = new((Matrix3)arg1.Ref!, transform.Translation + offset);
                    DALib.Engine.SetTransform(@object.instance, t);
                    DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
                return 1;

            case WIN_SET_TOOLTIP:
                toolTip = arg1.AsInt();
                return 1;

            case WIN_SET_UNKNOWN2D2:
                unknown2D2 = arg1 != 0;
                return 1;

            case WIN_SET_MODEL:
                set_model(arg1.AsObject<string>(), arg2.AsObject<string>());
                return 1;

            case WIN_GET_MODEL_FILE:
                arg1.AsObject<global::System.Runtime.CompilerServices.StrongBox<string>>()!.Value =
                    Text.Fit(modelFile, arg2.AsInt());
                return 0;

            case WIN_GET_INSTANCE:
                return @object.instance;
        }
        return 0;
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
        UIScroll? scroll = (UIScroll?)Win3D_CreateWindow(name, "UIScroll", this, MsgArg.Of(desc));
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
        UICycle? cycle = (UICycle?)Win3D_CreateWindow(name, "UICycle", this, MsgArg.Of(desc));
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
            MsgArg.Of(desc));
        if (edit != null)
        {
            edit.set_position(position);
        }
        return edit;
    }

    public RichTextWireButtonControl? create_rich_text_button(string? name, string? sound, in Vector position, in Vector size, bool white, bool zEnable, int toolTip, uint infocard, int command, int sides)
    {
        RichTextWireButtonControl? control = (RichTextWireButtonControl?)Win3D_CreateWindow(name,
            "RichTextWireButtonControl", this, 0);
        if (control != null)
        {
            control.init(sound, position, size, white, zEnable, toolTip, infocard, command, sides);
        }
        return control;
    }

    public virtual void unknown00(uint unknown1, uint unknown2)
    {
    }

    public virtual void unknown04(uint unknown)
    {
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

    public bool set(Object3D? model)
    {
        global::System.Span<float> box = stackalloc float[6];
        if (!model!.get_bounding_box(box))
        {
            return false;
        }

        x = box[0];
        y = box[2];
        z = 0.0f;
        return true;
    }
}

internal static partial class WinControl_cpp
{
    internal static WINFACTORY<WinControl> factory;
}
