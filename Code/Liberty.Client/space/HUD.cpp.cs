
namespace Liberty.Client;
using static Liberty.Client.HUD_cpp;

public partial class HUD_Button : WinButton, HUDItem
{
    public HUD_Button(INI_Reader ini)
    {
        @event = 0;
        HUDItem_state.name = "Button";
        transform.Translation = new Vector(0.0f, 0.0f, -5.0f);
        while (ini.read_value())
        {
            if (ini.is_value("action"))
                set_action(ini.get_value_string());
            else if (ini.is_value("object"))
                create(null, ini.get_value_string(), null);
            else if (ini.is_value("object_pos"))
            {
                Vector position = ini.get_vector();
                transform.Translation = position;
                @base.Translation = position;
                set_transform(@base);
            }
            else if (ini.is_value("tool_tip_id"))
                HUDItem_state.toolTipIds = FloatToInt(ini.get_value_float(0));
        }
    }

    protected override void Destruct()
    {
        base.on_close();
        HUDItem_state.Delete();
        base.Destruct();
    }

    public void set_action(string? value)
    {
        action = Text.Fit(value ?? "", 31);
        @event = 0;
        if (action == "radio")
            @event = USER_RADIO;
        else if (action == "status")
            @event = USER_STATUS;
        else if (action == "zoom")
            @event = USER_RADAR_ZOOM;
        else if (action == "navmap")
            @event = USER_NAV_MAP;
        else if (action == "toggle_manuevers")
            @event = USER_MANEUVER_WINDOW;
        else
            DebugPrint("Warning: unknown HUD_Button action %s\n", value);
    }

    public override void draw()
    {
        glDisable(GL_DEPTH_TEST);
        base.draw();
    }

    public override void update()
    {
        visible = buttonsShown && GetConfigOption((int)CONFIG_INTERFACE) != 0 && GetConfigOption((int)CONFIG_HUD) != 0;
        if (mouseOver)
            ((HUDItem)this).request_tool_tip();
        base.update();
    }

    public override bool on_mouse_button(WinEvent? e)
    {
        if (e!.key == KEY_BUTTON0 && e.type == WINEVENT_PRESSED)
        {
            ShipKeyCommand command = new ShipKeyCommand();
            command.@event = @event;
            if (command.@event != 0)
                return Space_KeyCommand(command);
        }
        return false;
    }

    public string action = "";
    public int @event;

    public HUDItem_State HUDItem_state { get; } = new();
}

public partial class HUD_Steer : HUDItem
{
    public HUD_Steer(INI_Reader ini)
    {
        radius = 40.0f;
        range = 200.0f;
        HUDItem_state.name = "Steer";
        arrow.load("interface\\hud\\HUD_steeringarrow.3db", null, true);
        while (ini.read_value())
        {
            if (ini.is_value("radius"))
                radius = ini.get_value_float(0);
            else if (ini.is_value("range"))
                range = ini.get_value_float(0);
        }
    }

    public float get_length()
    {
        float y = MouseY();
        int x = MousePosition.X;
        Vector center = new Vector((float)(screenWidth / 2), (float)(screenHeight / 2), 0.0f);
        float size = range * screenWidth / 800.0f;
        Vector direction = (new Vector((float)x, (float)FloatToInt(y), 0.0f) - center) / -size;
        float inner = radius / range;
        float length = direction.Magnitude();
        if (length > 1.0f)
            length = 1.0f;
        if (length <= inner)
            length = 0.0f;
        return length;
    }

    public virtual void render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        bool show = true;
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null)
        {
            IBehaviorManager? behavior = ship.get_behavior_interface();
            if (behavior != null)
                show = behavior.port.steerable;
            if (ship.is_using_tradelane() || Letterbox_IsOn())
                show = false;
        }
        if (!HUD_IsMouseSteering() && HUD_IsShown())
            return;
        if (hudStatus != null && (hudStatus.turretView || hudStatus.rearView))
            return;
        if (Timing_IsGameSuspended())
            return;
        if (!show)
            return;

        float length = get_length();
        int x = MousePosition.X;
        float angle = -HeadingAngle((float)(x - screenWidth / 2),
            (float)(screenHeight / 2 - FloatToInt(MouseY())));

        Win3D_BeginDraw();
        arrow.set_color(colorLightBlueAlpha);
        Matrix3 rotation = default;
        rotation.SetOrientation(0.0f, -angle * (180.0f / global::System.MathF.PI), 0.0f);
        for (float t = 0.15f; t < length; t += 0.15f)
        {
            Vector position = rotation * new Vector(0.0f, t * 0.265f, 0.0f);
            position.Z = -1.0f;
            Transform transform = new Transform(rotation, position);
            transform.Orientation.Scale(t * 0.5f + 0.1f);
            arrow.set_transform(transform);
            arrow.update();
            ((ObjectHandle)arrow).draw(interfaceCamera, 0);
        }
        Win3D_EndDraw();
    }

    public float radius;
    public float range;
    public Object3D arrow = new();

    public HUDItem_State HUDItem_state { get; } = new();

    protected virtual void Destruct()
    {
        arrow.Delete();
        HUDItem_state.Delete();
    }

    public void Delete() => Destruct();
}

public partial interface HUDItem
{
    bool unknown04()
    {
        return false;
    }

    void set_pane(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
    }

    bool keep()
    {
        return true;
    }

    void unload()
    {
    }

    void set_target(IObjRW? @object)
    {
        HUDItem_state.target.CopyFrom(@object);
    }

    void render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
    }

    bool key_command(ShipKeyCommand? command)
    {
        return false;
    }

    bool key_event(global::System.ReadOnlySpan<int> @event)
    {
        return false;
    }

    bool unknown24(uint unknown)
    {
        return false;
    }

    void unknown28()
    {
    }

    void request_tool_tip()
    {
        if (toolTipIds != 0)
        {
            using ToolTipInfo tip = new();
            tip.ids = (uint)toolTipIds;
            tip.id = ToolTip_ObjectId(this) + toolTipIds;
            ToolTip_Request(tip);
        }
    }
}

public partial class HUDItem_Factory
{
    public virtual HUDItem? create(INI_Reader ini)
    {
        return null;
    }

    public virtual int unknown04(uint unknown)
    {
        return 0;
    }
}

public static partial class Globals
{
    public static void HUD_AddFactory(HUDItem_Factory? factory)
    {
        if (lastFactory != null)
            lastFactory.next = factory;
        else
            firstFactory = factory;
        lastFactory = factory;
    }

    public static void HUD_RemoveFactory(HUDItem_Factory? factory)
    {
        HUDItem_Factory? previous = null;
        for (HUDItem_Factory? f = firstFactory; f != null; f = f.next)
        {
            if (f == factory)
            {
                if (previous != null)
                    previous.next = f.next;
                else
                    firstFactory = f.next;
                if (f == lastFactory)
                    lastFactory = previous;
                factory!.next = null;
                return;
            }
            previous = f;
        }
    }

    public static void HUD_SetFile(string? name)
    {
        file = name ?? "";
    }

    public static void HUD_Load()
    {
        using INI_Reader ini = new INI_Reader();
        if (ini.open(file, false))
        {
            while (ini.read_header())
            {
                if (ini.is_header("HUD"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("shapes"))
                            shapes.load(ini.get_value_string(), DALib.Data);
                        else if (ini.is_value("static_txm"))
                            staticTexture.load(ini.get_value_string());
                        else if (ini.is_value("static_blend"))
                            staticBlend = FloatToInt(ini.get_value_float(0));
                    }
                    continue;
                }

                HUDItem? item = null;
                for (HUDItem_Factory? factory = firstFactory; factory != null; factory = factory.next)
                {
                    if (ini.is_header(factory.name))
                    {
                        item = factory.create(ini);
                        if (item != null)
                            break;
                    }
                }

                if (item == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: HUD - unknown INI entry '%s'\n",
                        "Lancer/space/HUD.cpp", 451, ini.get_header_ptr());
                }
                else if (item.keep())
                {
                    if (lastItem != null)
                        lastItem.next = item;
                    else
                        firstItem = item;
                    lastItem = item;
                }
                else
                    item.Delete();
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: hud file not found '%s'\n", "Lancer/space/HUD.cpp",
                468, file);
        }

        hidden = false;
        steerTime = 0.0f;
        steering = false;
        clicked = false;
        steerStartX = 0.0f;
        steerStartY = 0.0f;
    }

    public static void HUD_Unload()
    {
        staticTexture.release();
        for (HUDItem? item1 = firstItem; item1 != null; item1 = item1.next)
            item1.unload();

        HUDItem? item = firstItem;
        while (item != null)
        {
            HUDItem? next = item.next;
            item.Delete();
            item = next;
        }
        firstItem = null;
        lastItem = null;
        shapes.unload();
    }

    public static void HUD_SetTarget(IObjRW? @object)
    {
        for (HUDItem? item = firstItem; item != null; item = item.next)
            item.set_target(@object);
    }

    public static void HUD_SetPane(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        for (HUDItem? item = firstItem; item != null; item = item.next)
            item.set_pane(pane);
    }

    public static void HUD_Render(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        ClientDALib.MaterialBatcher!.SetBinPriority(1, -1);
        for (HUDItem? item = firstItem; item != null; item = item.next)
            item.render(camera, dt);
        ClientDALib.MaterialBatcher.SetBinPriority(1, 1);
    }

    public static bool HUD_KeyCommand(ShipKeyCommand? command)
    {
        for (HUDItem? item = firstItem; item != null; item = item.next)
        {
            if (item.key_command(command))
                return true;
        }
        return false;
    }

    public static void HUD_TargetObject(uint id, ushort subObj)
    {
        ShipKeyCommand command = new ShipKeyCommand();
        command.@event = USER_SET_TARGET;
        command.target = id;
        command.subTarget = subObj;
        Space_KeyCommand(command);
    }

    public static bool HUD_KeyEvent(global::System.ReadOnlySpan<int> @event)
    {
        for (HUDItem? item = firstItem; item != null; item = item.next)
        {
            if (item.key_event(@event))
                return true;
        }
        return false;
    }

    public static int HUD_GetObjectCount()
    {
        return hudWaypoint != null && hudWaypoint.get_object() != null ? 1 : 0;
    }

    public static GameObject? HUD_GetObject(int index)
    {
        if (index == 0 && hudWaypoint != null)
            return hudWaypoint.get_object();
        return null;
    }

    public static global::Liberty.Engine.Cameras.ViewPane HUD_GetScreenRect(in Vector from, in Vector to)
    {
        global::Liberty.Engine.Cameras.ViewPane rect = new global::Liberty.Engine.Cameras.ViewPane();
        Vector screen = default;
        if (interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, from))
        {
            rect.X0 = FloatToInt(screen.X);
            rect.Y0 = FloatToInt(screen.Y);
        }
        if (interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, to))
        {
            rect.X1 = FloatToInt(screen.X);
            rect.Y1 = FloatToInt(screen.Y);
        }
        return rect;
    }

    public static bool HUD_IsShown()
    {
        if (NeuroNet_IsWindowOpen())
            return true;
        return !hidden;
    }

    public static bool HUD_IsHidden()
    {
        return !HUD_IsShown();
    }

    public static void HUD_ToggleHidden()
    {
        hidden = !hidden;
        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_TOGGLE_MOUSE_FLIGHT);
    }

    public static void HUD_SetButtonsShown(bool shown)
    {
        buttonsShown = shown;
    }

    public static bool HUD_IsMouseSteering()
    {
        return steerTime >= STEER_DELAY;
    }

    public static void HUD_UpdateMouseSteering()
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        IBehaviorManager? behavior = ship != null ? ship.get_behavior_interface() : null;
        bool held = false;
        if (behavior != null)
            held = !behavior.port.steerable;
        if (Letterbox_IsOn() || (ship != null && ship.is_using_tradelane()))
            held = true;

        if (((mouseButtons & 1) == 1 || hidden) && !held)
        {
            if (!clicked && !hidden)
                return;
            if (!steering && Win3D_GetMouseOver() != null)
            {
                steerTime = 0.0f;
                return;
            }
            if (steerTime == 0.0f)
            {
                steerStartX = (float)MousePosition.X;
                steerStartY = MouseY();
            }
            steerTime += (float)Timing_GetDelta();
            if (steerTime >= STEER_DELAY)
            {
                float halfWidth = screenWidth * 0.5f;
                float x = (MousePosition.X - halfWidth) / halfWidth;
                float halfHeight = screenHeight * 0.5f;
                float y = (MouseY() - halfHeight) / halfHeight;
                HUD_SetDirection(x, y, 0.0f);
                steering = true;
            }
            else
            {
                float dx = MousePosition.X - steerStartX;
                float dy = MouseY() - steerStartY;
                float distance = 800.0f / screenWidth * STEER_DISTANCE;
                if (dx * dx + dy * dy > distance * distance)
                    steerTime = STEER_DELAY;
            }
            return;
        }

        steerTime = 0.0f;
        if (steering)
        {
            steering = false;
            clicked = false;
            HUD_SetDirection(0.0f, 0.0f, 0.0f);
            CShip? player = CShip.cast(Space_GetPlayer());
            if (player != null)
            {
                IBehaviorManager? manager = player.get_behavior_interface();
                if (manager != null && manager.behaviorID == BEHAVIOR_DRASTIC_EVADE && hudManeuvers != null)
                    hudManeuvers.end_mouse_steering(0);
            }
        }
    }

    public static void HUD_WindowMessage(uint message, uint wParam, uint lParam)
    {
        if (message == WM_LBUTTONDOWN)
            clicked = true;
    }

    public static void HUD_SetInterfaceState(int state)
    {
        interfaceState = state;
    }

    public static bool HUD_HasInterfaceState(int bits)
    {
        return (interfaceState & bits) != 0;
    }

    public static void HUD_SetInterfaceStateBits(int bits, bool on)
    {
        if (on)
            interfaceState |= bits;
        else
            interfaceState &= ~bits;
        if (Globals.g_pServer != null)
            Globals.g_pServer.SetInterfaceState(clientID, interfaceState);
    }

    public static void HUD_SetTargetWindowSetting(uint value)
    {
        targetWindowSetting = value;
    }

    public static void HUD_SetStatusWindowSetting(uint value)
    {
        statusWindowSetting = value;
    }

    public static void HUD_SetDirection(float x, float y, float z)
    {
        if ((x != 0.0f || y != 0.0f) && hudStatus != null && (hudStatus.turretView || hudStatus.rearView))
            return;
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_direction(new Vector(x, y, z));
    }

    public static void HUD_ResetDirection()
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.reset_current_behavior_direction();
    }

    public static void HUD_SetAfterburner(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_afterburner(on);
    }

    public static void HUD_SetAutoLevel(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_auto_level(on);
    }

    public static void HUD_SetAutoAvoidance(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_auto_avoidance(on);
    }

    public static void HUD_SetBrakeReverse(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_brake_reverse(on);
    }

    public static void HUD_SetCruise(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_cruise(on);
    }

    public static void HUD_SetEngineEngaged(bool on)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_engage_engine(on);
    }

    public static void HUD_StrafeBurst(int direction)
    {
        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_slide_strafe_burst((StrafeDir)direction);
    }

    public static float HUD_GetThrottle()
    {
        if (Space_GetPlayer() == null)
            return 0.0f;
        Space_GetPlayer()!.get_throttle(ref throttle);
        return throttle;
    }

    public static void HUD_SetThrottle(float value)
    {
        throttle = value;
        if (value < -1.0f)
            throttle = -1.0f;
        else if (value > 1.0f)
            throttle = 1.0f;

        IBehaviorManager? manager = PlayerBehaviorManager();
        if (manager != null)
            manager.update_current_behavior_throttle(throttle);
        if (throttle == 0.0f)
            HUD_SetCruise(false);
    }

    public static bool HUD_IsCruiseEngaged()
    {
        CEEngine? engine = PlayerEngine();
        return engine != null ? engine.IsCruiseEngaged() : false;
    }

    public static bool HUD_IsEngineActive()
    {
        CEEngine? engine = PlayerEngine();
        return engine != null ? engine.IsActive() : false;
    }

    public static void CensusHUD(CensusWriter census)
    {
        bool load = firstItem == null;
        if (load)
            HUD_Load();

        census.section("client.hud");
        census.text("hud.file", CensusDataPath(file));
        census.integer("hud.static_blend", staticBlend);
        CensusShapeMap(census, "hud.shape", shapes);
        int index = 0;
        for (HUDItem? item = firstItem; item != null; item = item.next)
        {
            using CensusScope scope = new CensusScope(census, "hud.item[%d]", index++);
            census.text("name", item.HUDItem_state.name);
            census.integer("tool_tip_id", item.toolTipIds);
            if (item is HUD_Button button)
            {
                census.text("action", button.action);
                census.integer("event", button.@event);
                census.vector("object_pos", button.@base.Translation);
            }
            else if (item is HUD_Steer steer)
            {
                census.real("radius", steer.radius);
                census.real("range", steer.range);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "hud.item");
            census.integer("count", index);
        }

        if (load)
            HUD_Unload();
    }
}

internal static partial class HUD_cpp
{
    internal static HUDItem_Factory? firstFactory;
    internal static HUDItem_Factory? lastFactory;
    internal static HUDItem? firstItem;
    internal static HUDItem? lastItem;
    internal static string file { get; set => field = Text.Fit(value, 259); } = "";
    internal static ShapeMap shapes = new();
    internal const float STEER_DELAY = 0.25f;
    internal const float STEER_DISTANCE = 50.0f;
    internal static int interfaceState = INTERFACE_TARGET_OPEN | INTERFACE_STATUS_OPEN;
    internal static bool hidden = false;
    internal static float steerTime = 0.0f;
    internal static bool steering = false;
    internal static bool clicked = false;
    internal static float steerStartX = 0.0f;
    internal static float steerStartY = 0.0f;
    internal static bool buttonsShown = false;
    internal static float throttle = 0.0f;
    internal static uint targetWindowSetting = 0;
    internal static uint statusWindowSetting = 0;

    internal static void SetTurnSensitivity(float value)
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null)
        {
            IBehaviorManager? behavior = ship.get_behavior_interface();
            if (behavior != null)
                behavior.set_turn_sensitivity(value);
        }
    }

    internal static PerfOptions.Registrar turnSensitivityOption;

    internal static IBehaviorManager? PlayerBehaviorManager()
    {
        return GetBehaviorManager(Space_GetPlayer());
    }

    internal static float MouseY()
    {
        if ((!HUD_IsShown() || steerTime >= STEER_DELAY) && GetConfigOption((int)CONFIG_INVERSE_MOUSE) != 0)
            return (float)(screenHeight - MousePosition.Y);
        return (float)MousePosition.Y;
    }

    internal static CEEngine? PlayerEngine()
    {
        CShip? ship = CShip.cast(Space_GetPlayer());
        if (ship != null)
            return CEEngine.cast(ship.equipManager.FindFirst(CEquip.ENGINE_TYPE));
        return null;
    }

    internal static HUDFACTORY<HUD_Steer> steerFactory;
    internal static HUDFACTORY<HUD_Button> buttonFactory;
}
