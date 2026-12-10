
namespace Liberty.Client;
using static Liberty.Client.ButtonControl_cpp;

public partial class ButtonControl
{
    public ButtonControl()
    {
        hover = false;
        flash = false;
        inside = false;
        actionButton = false;
        pressed = false;
        noColorChange = false;
        selected = false;
        noMeshRender = false;
        drawDisabled = false;
        toolTip2 = 0;
        @event = 0;
        soundId = 0;
        useCustomColor = false;
        enabled = true;
        pressHighlight = true;
        hoverBlink = true;
        drawWire = false;
        angle = 0.0f;
        rotate = false;
        blink = false;
        blinkOff = false;
        blinkTimer = 0.0f;
        unknown335 = false;
        rotationSpeed = 180.0f;
        icon = null;
    }

    public virtual void click()
    {
        if (@event != 0)
        {
            KeyMap_SendEvent(@event, false);
        }
        else
        {
            notify_parent(WIN_CLICKED, 0);
        }
    }

    public void notify_enter()
    {
        if (parent != null)
        {
            Win3D_ResetBlink();
            notify_parent(WIN_MOUSE_ENTER, 0);
        }
    }

    public void notify_leave()
    {
        notify_parent(WIN_MOUSE_LEAVE, 0);
    }

    public void find_icon()
    {
        icon = FindIcon(modelFile);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();

        setup_Own(parent, param);

        if (ini != null)
        {
            while (ini.read_value())
            {
                if (ini.is_value("mesh"))
                {
                    set_model(ini.get_value_string(), null);
                }
                else if (ini.is_value("mesh2"))
                {
                    mesh2 = ini.get_value_string()!;
                }
                else if (ini.is_value("button_sound"))
                {
                    string? name = ini.get_value_string();
                    if (name!.Length != 0)
                    {
                        sound = name;
                        soundId = InterfaceSound_Find(sound);
                    }
                }
                else if (ini.is_value("event"))
                {
                    string? name = ini.get_value_string();
                    if (name!.Length != 0)
                    {
                        GetEventCommand(name, ref @event, ref toolTip);
                        if (@event != 0 || toolTip != 0)
                        {
                            update_hardpoint();
                        }
                    }
                }
                else if (ini.is_value("offset"))
                {
                    offset = ini.get_vector();
                    PlaceModel(this);
                }
                else if (ini.is_value("hardpoint"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref hardpointTransform);
                }
                else if (ini.is_value("mouse_size"))
                {
                    size = ini.get_vector();
                }
                else if (ini.is_value("no_mesh_render"))
                {
                    noMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("action_button"))
                {
                    actionButton = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_color_change"))
                {
                    noColorChange = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_z_enable"))
                {
                    zEnable = ini.value_num(0) != 0;
                }
                else if (ini.is_value("tooltip"))
                {
                    toolTip = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("tooltip2"))
                {
                    toolTip2 = DoubleToInt(ini.value_num(0));
                }
            }
            find_icon();
        }

        if (this.parent != null)
        {
            this.parent.move_to(this.parent.transform.Translation);
        }
        return true;
    }

    public void init(string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2, int @event)
    {
        if (model != null)
        {
            modelFile = model;
            find_icon();
            if (icon == null || icon.scale == 0.0f)
            {
                set_model(model, null);
            }
        }

        if (mesh2 != null)
        {
            this.mesh2 = mesh2;
        }

        if (sound != null && sound.Length != 0)
        {
            this.sound = sound;
            soundId = InterfaceSound_Find(this.sound);
        }

        if (eventName != null && eventName.Length != 0)
        {
            GetEventCommand(eventName, ref this.@event, ref this.toolTip);
            if (this.@event != 0 || this.toolTip != 0)
            {
                update_hardpoint();
            }
        }

        this.offset = offset;
        PlaceModel(this);

        if (hardpoint != null)
        {
            this.hardpoint = hardpoint;
            get_parent_hardpoint(hardpoint, ref hardpointTransform);
        }

        this.size = size;
        this.noMeshRender = noMeshRender;
        this.actionButton = actionButton;
        this.noColorChange = noColorChange;
        this.zEnable = zEnable;
        this.toolTip = toolTip;
        this.toolTip2 = toolTip2;
        this.@event = @event;
    }

    public override void draw()
    {
        wireColor = 0;
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_NEURONET) == 0 ||
            GetConfigOption((int)CONFIG_DRAW_BUTTON_CONTROLS) == 0)
        {
            return;
        }
        if (!visible || (!drawDisabled && !active) || (blink && blinkOff))
        {
            return;
        }

        draw_Own();
        bool wasSelected = selected;

        if (rotate)
        {
            if (rotationSpeed > 0.0f)
            {
                float step = (float)(Timing_GetDelta() * rotationSpeed);
                if (hover)
                {
                    angle += step;
                }
                else if (angle > 180.0f)
                {
                    angle += 2.0f * step;
                    if (angle > 359.0f)
                    {
                        angle = 0.0f;
                    }
                }
                else
                {
                    angle -= 2.0f * step;
                    if (angle < 1.0f)
                    {
                        angle = 0.0f;
                    }
                }
            }
            if (angle >= 360.0f)
            {
                angle -= 360.0f;
            }
            else if (angle <= -360.0f)
            {
                angle += 360.0f;
            }

            DALib.Engine.SetOrientation(@object.get_instance(), RotateMatrix(new Vector(0.0f, angle, 0.0f)));
            DALib.Engine.UpdateInstance(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }

        RGBA color;
        RGBA wire;
        if (!active)
        {
            inside = false;
            selected = false;
            color = wire = new RGBA(128, 128, 128, 255);
        }
        else if (selected || (pressHighlight && inside))
        {
            color = wire = new RGBA(255, 255, 0, 255);
        }
        else if (flash || (hover && hoverBlink))
        {
            color = BlinkColor();
            wire = BlinkColor();
        }
        else
        {
            color = wire = colorLightBlue;
        }
        if (noColorChange)
        {
            color = new RGBA(255, 255, 255, 255);
        }
        if (useCustomColor)
        {
            wire = color = customColor;
        }

        if (!noMeshRender)
        {
            if (rotate && hover)
            {
                if (@object.get_instance() != -1)
                {
                    @object.set_color(color);
                    @object.draw(interfaceCamera, false, 1.0f, 0);
                }
            }
            else
            {
                DrawButton(this, color);
            }
        }
        glDisable(GL_DEPTH_TEST);

        if ((noMeshRender || drawWire) && @object.get_instance() != -1)
        {
            wireColor = ColorToARGB(wire);
            Wireframe_Draw(interfaceCamera, @object.get_instance(), true, wire, true, 1.0f, 0);
        }
        glDisable(GL_DEPTH_TEST);

        selected = wasSelected;
        post_draw();
    }

    public override void move_to(in Vector position)
    {
        this.position = position;
        hardpointFound = true;
        base.move_to(attached ? position + get_hardpoint_position() : position);
        if (@object.get_instance() != -1)
        {
            DALib.Engine.SetPosition(@object.get_instance(), attached ? offset + transform.Translation
                : transform.Translation);
            DALib.Engine.UpdateInstance(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void turn_to(in Matrix3 orientation)
    {
        hardpointFound = true;
        transform.Orientation = orientation * get_hardpoint_orientation();
        if (@object.get_instance() != -1)
        {
            DALib.Engine.SetOrientation(@object.get_instance(), transform.Orientation);
            DALib.Engine.UpdateInstance(@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void update()
    {
        update_Own();

        if (pressed)
        {
            Vector direction = default;
            PixelDirection(ref direction);
            if (hit_test(direction))
            {
                if (!inside)
                {
                    inside = true;
                    notify_parent(WIN_DRAGGED_IN, 0);
                    notify_enter();
                }
            }
            else if (inside)
            {
                inside = false;
                notify_parent(WIN_DRAGGED_OUT, 0);
                notify_leave();
            }
        }

        UpdateBlink(this);
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        notify_enter();
        hover = true;
        if (enabled)
        {
            InterfaceSound_PlayRollover();
        }
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        if (toolTip != 0)
        {
            ToolTip_Hide();
        }
        notify_leave();
        hover = false;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!enabled)
        {
            return false;
        }

        if (parent != null && Win3D_HasCapture())
        {
            WinControl? control = parent.as_control();
            if (control == null || !control.hasCapture)
            {
                return false;
            }
        }

        if (pressed)
        {
            if (@event!.key != KEY_BUTTON0 || @event.type != WINEVENT_RELEASED)
            {
                return false;
            }

            pressed = false;
            inside = false;
            Win3D_ReleaseCapture(this);

            Vector direction = default;
            MouseDirection(ref direction);
            if (hit_test(direction))
            {
                if (soundId != -1)
                {
                    InterfaceSound_PlayOrRestart(soundId);
                }
                else if (sound.Length != 0)
                {
                    Sound_PlayOnce(SoundArch_Find(new ID_String(sound)), null,
                        ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>());
                }

                if (doubleClick)
                {
                    notify_parent(WIN_DOUBLE_CLICKED, 0);
                }
                else
                {
                    click();
                }
            }
            else
            {
                notify_parent(WIN_RELEASED_OUTSIDE, 0);
                hover = false;
            }
            return true;
        }

        if (@event!.key == KEY_BUTTON0 && (@event.type == WINEVENT_PRESSED || @event.type == WINEVENT_DOUBLE_CLICKED))
        {
            doubleClick = @event.type == WINEVENT_DOUBLE_CLICKED;
            notify_parent(WIN_PRESSED, 0);
            pressed = true;
            inside = true;
            notify_enter();
            Win3D_SetCapture(this);
            return true;
        }
        return false;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_BLINK:
                blink = arg1 != 0;
                break;
            case BUTTON_SET_ROTATE:
                rotate = arg1 == 1;
                break;
            case BUTTON_SET_DRAW_WIRE:
                drawWire = arg1 != 0;
                break;
            case WIN_SET_DRAW_DISABLED:
                drawDisabled = arg1 != 0;
                break;
            case WIN_SET_COLOR:
                customColor = (RGBA)arg1.Ref!;
                useCustomColor = arg2 == 1;
                break;
            case WIN_SET_SELECTED:
                selected = arg1 != 0;
                break;
            case WIN_GET_COMMAND:
                arg1.AsObject<global::System.Runtime.CompilerServices.StrongBox<int>>()!.Value = @event;
                break;
            case WIN_MOUSE_ENTER:
                flash = true;
                break;
            case WIN_MOUSE_LEAVE:
                flash = false;
                break;
            case BUTTON_SET_NO_MESH_RENDER:
                noMeshRender = arg1 != 0;
                break;
            default:
                return base.handle_message(message, arg1, arg2);
        }
        return 0;
    }

    public override void show_tool_tip()
    {
        using ToolTipInfo tip = new();
        tip.ids = (uint)(tip.id = toolTip);
        tip.command = @event;
        if (@object.get_instance() != -1)
        {
            tip.pos = DALib.Engine.GetTransform(@object.get_instance()).Translation;
        }
        else
        {
            tip.pos = offset + transform.Translation;
        }
        tip.offset = size;
        tip.hasPos = true;
        ToolTip_Request(tip);
    }

    public void set_unknown335(bool value)
    {
        unknown335 = value;
    }
}

public partial class ToggleButtonControl
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        unknown335 = true;
        bool result = base.setup(parent, param);

        if (mesh2.Length != 0)
        {
            object2.load(mesh2, null, false);
            DALib.Engine.SetUserObject(object2.get_instance(), @object.color);
            PlaceSecondModel(this);
        }

        state = 0;
        soundOn = sound;
        soundOff = sound;
        soundOnId = InterfaceSound_Find(soundOn);
        soundOffId = InterfaceSound_Find(soundOff);
        return result;
    }

    public void init(string? model, string? mesh2, string? sound, string? eventName, in Vector offset, string? hardpoint, in Vector size, bool noMeshRender, bool actionButton, bool noColorChange, bool zEnable, int toolTip, int toolTip2)
    {
        unknown335 = true;
        base.init(model, mesh2, sound, eventName, offset, hardpoint, size, noMeshRender, actionButton,
            noColorChange, zEnable, toolTip, toolTip2, 0);

        if (mesh2 != null)
        {
            object2.load(mesh2, null, false);
            DALib.Engine.SetUserObject(object2.get_instance(), @object.color);
            PlaceSecondModel(this);
        }

        state = 0;
        soundOn = this.sound;
        soundOff = this.sound;
        soundOnId = InterfaceSound_Find(soundOn);
        soundOffId = InterfaceSound_Find(soundOff);
    }

    public override void draw()
    {
        int instance;
        if (state == 1)
        {
            instance = object2.get_instance();
            int saved = @object.get_instance();
            @object.instance = instance;
            base.draw();
            @object.instance = saved;
        }
        else
        {
            instance = @object.get_instance();
            base.draw();
        }
        glDisable(GL_DEPTH_TEST);

        if (wireColor != 0 && instance != -1)
        {
            Matrix3 saved = DALib.Engine.GetOrientation(instance);
            Matrix3 turned = default;
            turned.ComposeRotation(1, 180.0f);
            DALib.Engine.SetOrientation(instance, turned);
            DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            RGBA wire = ColorToRGBA(wireColor);
            Wireframe_Draw(interfaceCamera, instance, true, wire, true, 1.0f, 0);
            DALib.Engine.SetOrientation(instance, saved);
        }
        glDisable(GL_DEPTH_TEST);
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);
        if (object2.get_instance() != -1 && @object.get_instance() != -1)
        {
            DALib.Engine.SetTransform(object2.get_instance(), DALib.Engine.GetTransform(@object.get_instance()));
            DALib.Engine.UpdateInstance(object2.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void turn_to(in Matrix3 orientation)
    {
        base.turn_to(orientation);
        if (object2.get_instance() != -1 && @object.get_instance() != -1)
        {
            DALib.Engine.SetOrientation(object2.get_instance(),
                DALib.Engine.GetTransform(@object.get_instance()).Orientation);
            DALib.Engine.UpdateInstance(object2.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void update()
    {
        if (!object2.is_valid() && mesh2.Length != 0)
        {
            object2.load(mesh2, null, false);
            PlaceSecondModel(this);
        }

        update_Own();

        if (hit_test(Win3D_GetMousePosition()))
        {
            if (state == 1)
            {
                if (toolTip2 != 0)
                {
                    RequestToolTip(this, toolTip2);
                }
            }
            else if (toolTip != 0)
            {
                RequestToolTip(this, toolTip);
            }
        }

        if (pressed)
        {
            Vector direction = default;
            MouseDirection(ref direction);
            if (hit_test(direction))
            {
                if (!hover)
                {
                    notify_parent(WIN_DRAGGED_IN, 0);
                    notify_enter();
                }
            }
            else if (inside)
            {
                notify_parent(WIN_DRAGGED_OUT, 0);
                notify_leave();
            }
        }

        UpdateBlink(this);
    }

    public override void click()
    {
        base.click();
        state = state == 0 ? 1 : 0;
        notify_parent(TOGGLE_CHANGED, state);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (state == 0)
        {
            sound = soundOn;
            soundId = soundOnId;
        }
        else
        {
            sound = soundOff;
            soundId = soundOffId;
        }
        return base.on_mouse_button(@event);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_OFFSET:
                offset = (Vector)arg1.Ref!;
                if (@object.get_instance() != -1)
                {
                    DALib.Engine.SetPosition(object2.get_instance(), attached ? offset + transform.Translation
                        : transform.Translation);
                    DALib.Engine.UpdateInstance(object2.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
                return base.handle_message(message, arg1, arg2);

            case TOGGLE_GET_STATE:
                arg1.AsObject<global::System.Runtime.CompilerServices.StrongBox<int>>()!.Value = state;
                return 0;

            case TOGGLE_SET_STATE:
                state = arg1 == 0 ? 1 : 0;
                return 0;

            case TOGGLE_SET_SOUNDS:
                if (arg1 != 0)
                {
                    soundOn = arg1.AsObject<string>()!;
                    soundOnId = InterfaceSound_Find(soundOn);
                }
                if (arg2 != 0)
                {
                    soundOff = arg2.AsObject<string>()!;
                    soundOffId = InterfaceSound_Find(soundOff);
                }
                return 0;

            default:
                return base.handle_message(message, arg1, arg2);
        }
    }
}

public static partial class Globals
{
    public static bool ButtonControl_DrawIcon(ButtonIcon? icon, in Vector position, in RGBA color, float size, int orientation, float angle)
    {
        if (icon == null || icon.shape == null)
        {
            return false;
        }

        ClientDALib.TextureLib!.GetFrame(icon.shape.texture, 0, out global::Liberty.Graphics.Textures.TextureFrame frame);
        QuadImage image = ToQuadImage(frame);

        float left = icon.u + ICON_EDGE;
        float top = icon.v + ICON_EDGE;
        float right = icon.size + icon.u - ICON_EDGE;
        float bottom = icon.size + icon.v - ICON_EDGE;
        switch (orientation)
        {
            case 0:
                image.uv = new QuadRect { x0 = left, y0 = top, x1 = right, y1 = bottom };
                break;
            case 1:
                image.uv = new QuadRect { x0 = right, y0 = top, x1 = left, y1 = bottom };
                break;
            case 2:
                image.uv = new QuadRect { x0 = left, y0 = bottom, x1 = right, y1 = top };
                break;
            case 3:
                image.uv = new QuadRect { x0 = right, y0 = bottom, x1 = left, y1 = top };
                break;
        }

        QuadCache.SetGroup(buttonsGroup);
        QuadCache.GetBatch(image, 2, true);
        QuadCache.AddBillboard(interfaceCamera, position, ColorToARGB(color), size, angle);
        return true;
    }

    public static void ButtonControl_Load()
    {
        if (!iconsLoaded)
        {
            LoadIcons();
        }
    }

    public static void ButtonControl_Flush()
    {
        using ScopedRenderState zfunc = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction,
            global::Liberty.Graphics.D3D8Values.CompareAlways);
        using ScopedRenderState zwrite = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        QuadCache.Flush(ClientDALib.Pipeline, buttonsGroup);
    }

    public static void ButtonControl_Unload()
    {
        icons.clear();
        buttonShapes.unload();
    }

    public static ButtonIcon? ButtonControl_FindIcon(string name)
    {
        return FindIcon(name);
    }

    public static void CensusButtons(CensusWriter census)
    {
        ButtonControl_Load();
        census.section("client.button");
        CensusShapeMap(census, "button.shape", buttonShapes);
        for (int i = 0; i < icons.size(); i++)
        {
            ButtonIcon icon = icons[i];
            using CensusScope scope = new(census, "button.icon[%u]", (uint)i);
            census.text("name", icon.name);
            census.real("u", icon.u);
            census.real("v", icon.v);
            census.real("size", icon.size);

            string? shape = null;
            foreach (ref var entry in buttonShapes)
            {
                if (entry.second == icon.shape)
                {
                    shape = entry.first;
                }
            }
            census.text("shape", shape);
            census.real("scale", icon.scale);
        }
        using CensusScope scope2 = new(census, "button.icon");
        census.integer("count", (long)icons.size());
    }
}

internal static partial class ButtonControl_cpp
{
    internal static WINFACTORY<ButtonControl> buttonFactory;
    internal static WINFACTORY<ToggleButtonControl> toggleButtonFactory;
    internal static WINFACTORY<RichTextButtonControl> richTextButtonFactory;
    internal static StdVector<ButtonIcon> icons = new();
    internal static ShapeMap buttonShapes = new();
    internal static QuadGroup buttonsGroup = new("buttons");
    internal static bool iconsLoaded = false;
    internal const float ICON_EDGE = (float)(1.0f / 256.0f);

    internal static void DrawButton(ButtonControl? button, in RGBA color)
    {
        float radius = 0.022f;
        if (button!.icon != null)
        {
            radius = button.icon.scale;
            if (radius == 0.0f)
            {
                DALib.Engine.GetInstanceBoundingSphere(button.@object.get_instance(),
                    global::Liberty.Engine.Scene.EngineFlags.DontRecurse, out radius, out Vector center);
            }
        }
        float size = radius * 1.4142135f;

        Vector position = button.@object.get_instance() != -1 ? button.@object.get_position()
            : button.get_position();

        if (!ButtonControl_DrawIcon(button.icon, position, color, size, 0, 0.0f) && button.@object.get_instance() != -1)
        {
            button.@object.set_color(color);
            button.@object.draw(interfaceCamera, false, 1.0f, 0);
        }
    }

    internal static void LoadIcons()
    {
        iconsLoaded = true;

        buttonShapes.load("Interface\\ButtonTextures.ini", DALib.Data);
        Shape? montage32 = buttonShapes.find_shape("Montage32");
        Shape? montage64 = buttonShapes.find_shape("Montage64");
        Shape? targetingElements = buttonShapes.find_shape("HUD_targetingelement");
        Shape? talkElements = buttonShapes.find_shape("HUD_talkelement");

        string path = "";
        GetFileSysPath(ref path, "interface\\ButtonMontage.ini", DALib.Data);

        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Montage"))
            {
                continue;
            }

            float u = 0.0f;
            float v = 0.0f;
            float step = 0.0f;
            int size = 0;
            int texture = 0;
            while (ini.read_value())
            {
                if (ini.is_value("size"))
                {
                    size = ini.get_value_int(0);
                    int count = size > 0 ? 256 / size : 4;
                    step = 1.0f / count;
                    u = 0.0f;
                    v = 0.0f;
                }
                else if (ini.is_value("texture"))
                {
                    texture = ini.get_value_int(0);
                }
                else if (ini.is_value("num_pages"))
                {
                }
                else
                {
                    Shape? shape = null;
                    if (texture == 2)
                    {
                        shape = targetingElements;
                    }
                    else if (texture == 3)
                    {
                        shape = talkElements;
                        step = 0.5f;
                    }
                    else if (size == 32)
                    {
                        shape = montage32;
                    }
                    else if (size == 64)
                    {
                        shape = montage64;
                    }

                    float scale = 0.0f;
                    if (!ini.is_value_empty(1))
                    {
                        scale = (float)ini.value_num(1);
                    }
                    icons.push_back(new ButtonIcon(ini.get_name_ptr(), u, v, step, shape, scale));

                    u += step;
                    if (u > 0.99f)
                    {
                        u = 0.0f;
                        v += step;
                        if (v > 0.99f)
                        {
                            v = 0.0f;
                        }
                    }
                }
            }
        }
    }

    internal static ButtonIcon? FindIcon(string? name)
    {
        ButtonControl_Load();
        foreach (ButtonIcon icon in icons)
        {
            if (CRuntime.StrICmp(icon.name, name) == 0)
            {
                return icon;
            }
        }
        return null;
    }

    internal static void GetEventCommand(string? name, ref int @event, ref int toolTip)
    {
        @event = 0;
        toolTip = 0;
        if (CRuntime.StrICmp(name, "tractor") == 0)
        {
            @event = USER_TRACTOR_BEAM;
            toolTip = 3010;
        }
        else if (CRuntime.StrICmp(name, "next") == 0)
        {
            @event = USER_NEXT_TARGET;
            toolTip = 3001;
        }
        else if (CRuntime.StrICmp(name, "prev") == 0)
        {
            @event = USER_PREV_TARGET;
            toolTip = 3002;
        }
        else if (CRuntime.StrICmp(name, "next_subtarget") == 0)
        {
            @event = USER_NEXT_SUBTARGET;
            toolTip = 1055;
        }
        else if (CRuntime.StrICmp(name, "prev_subtarget") == 0)
        {
            @event = USER_PREV_SUBTARGET;
            toolTip = 1056;
        }
    }

    internal static void PlaceModel(WinControl? control)
    {
        if (control!.@object.get_instance() != -1)
        {
            DALib.Engine.SetPosition(control.@object.get_instance(), control.offset + control.transform.Translation);
            DALib.Engine.UpdateInstance(control.@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    internal static void UpdateBlink(ButtonControl? button)
    {
        if (button!.blink)
        {
            button.blinkTimer += (float)Timing_GetDelta();
            while (button.blinkTimer > 1.0f)
            {
                button.blinkTimer -= 1.0f;
                button.blinkOff = !button.blinkOff;
            }
        }
    }

    internal static void PlaceSecondModel(ToggleButtonControl? button)
    {
        int instance = button!.object2.get_instance();
        if (instance != -1)
        {
            DALib.Engine.SetPosition(instance, button.offset + button.transform.Translation);
            DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            if (button.@object.get_instance() != -1)
            {
                DALib.Engine.SetOrientation(instance,
                    DALib.Engine.GetTransform(button.@object.get_instance()).Orientation);
                DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            }
        }
        button.update_hardpoint();
    }

    internal static void RequestToolTip(ToggleButtonControl? button, int toolTip)
    {
        using ToolTipInfo tip = new();
        tip.ids = (uint)(tip.id = toolTip);
        tip.pos = DALib.Engine.GetTransform(button!.@object.instance).Translation;
        tip.offset = button.size;
        tip.hasPos = true;
        ToolTip_Request(tip);
    }
}
