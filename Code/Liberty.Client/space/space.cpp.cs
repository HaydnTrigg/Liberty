
namespace Liberty.Client;
using static Liberty.Client.space_cpp;

public static partial class Globals
{
    public static GameObject? Space_GetPlayer()
    {
        return (GameObject?)App().player.get();
    }

    public static uint Space_GetClientID()
    {
        return clientID;
    }

    public static bool Space_IsPlayerShip(uint id)
    {
        return !IsNullID(id) && App().playerShipID == id;
    }

    public static void Space_Landed(uint @base)
    {
        Player_SetBase(@base);
        Player_SetLocation(0);
        App().state = STATE_REFRESH_BASE;
    }

    public static void Space_StartDeathView()
    {
        SpaceApp app = App();

        ISpatialPartition? spatial = clientObjDB!.get_spatial(OBJ_SOLARS);
        if (spatial != null)
        {
            ISpatialPartition.Result_2048 found = new ISpatialPartition.Result_2048();
            if (spatial.query(new Geometry.Sphere(app.camera!.Position, DEATH_NEAR_RANGE), found) > 0)
            {
                Space_ReleaseStatusKeys();
                app.death.maxSpeed = 100.0f;
            }
            else
            {
                if (hudStatus!.rearView)
                {
                    KeyMap_SendEvent(USER_REARVIEW_CAMERA_MODE_OFF, false);
                }
                app.death.maxSpeed = 200.0f;
            }
        }
        else
        {
            app.death.maxSpeed = 200.0f;
        }
        app.death.slowdown = 0.5f;

        if (app.camera == app.firstPerson)
        {
            app.set_camera("third_person", app.player.get());
        }

        ref readonly Transform view = ref ((EngineCamera)GetCurrentCamera()!).transform;
        app.death.set_transform(view);
        app.death.rotation = view.Orientation;
        app.death.place = view.Translation;
        app.death.time = app.death.duration;
        app.death.speed = 1.0f;

        CEqObj? ship = CEqObj.cast((GameObject?)app.player.get());
        if (ship != null && !ship.is_control_excluded(EXCLUDE_DEATH))
        {
            ship.set_control_exclusion(EXCLUDE_DEATH);
        }
        app.set_camera("death", app.player.get());
    }

    public static void Space_SetPendingSystem(uint system, bool unused)
    {
        App().pendingSystem = system;
    }

    public static void Space_SetPendingBase(uint @base)
    {
        App().pendingBase = @base;
    }

    public static bool Space_IsLoading()
    {
        return App().loading;
    }

    public static IEnvironment? Space_Get()
    {
        return App();
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? Space_GetFirstPersonCamera()
    {
        return App().firstPerson;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? Space_GetThirdPersonCamera()
    {
        return App().thirdPerson;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? Space_GetTurretCamera()
    {
        return App().turret;
    }

    public static bool Space_IsInside()
    {
        return GetCurrentCamera() == App().firstPerson;
    }

    public static bool Space_IsDockingView()
    {
        return GetCurrentCamera() == App().docking;
    }

    public static void Space_SetCamera(string? name)
    {
        SpaceApp app = App();
        if (app.active)
        {
            app.set_camera(name, null);
        }
    }

    public static void Space_SetScriptCamera(IObjRW? @object, in Transform transform, string? script)
    {
        SpaceApp app = App();
        app.script.set_script(script, @object, in transform);
        if (app.active)
        {
            app.set_camera("script", null);
        }
        app.scriptCameraSet = true;
    }

    public static bool Space_IsScriptCameraSet()
    {
        return App().scriptCameraSet;
    }

    public static void Space_SetStaticCamera(in Transform transform)
    {
        SpaceApp app = App();
        app.staticCamera.set_transform(transform);
        if (app.active)
        {
            app.set_camera("static", null);
        }
    }

    public static void Space_SetDockingCamera(in Transform transform)
    {
        SpaceApp app = App();
        app.docking.set_transform(transform);
        if (app.active)
        {
            app.set_camera("docking", null);
        }
    }

    public static void Space_FadeOutDockingCamera(float time)
    {
        SpaceApp app = App();
        if (app.camera != app.docking)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/space.cpp", 1400,
                "static docking camera must be the active camera before setting the fade out timer");
        }
        app.docking.fade_out(time);
    }

    public static void Space_SetCameraCut()
    {
        SpaceApp app = App();
        if (app.camera != null)
        {
            app.camera.cut = true;
        }
    }

    public static void Space_ReleaseStatusKeys()
    {
        HUD_Status? status = hudStatus;
        if (status!.rearView)
        {
            KeyMap_SendEvent(USER_REARVIEW_CAMERA_MODE_OFF, false);
        }
        if (status.turretView)
        {
            KeyMap_SendEvent(USER_AUTO_TURRET, false);
        }
    }

    public static bool Space_KeyCommand(ShipKeyCommand? command)
    {
        SpaceApp app = App();
        if (app.active)
        {
            return app.key_command(command);
        }
        return false;
    }
}

internal static partial class space_cpp
{
    public enum InsideView
    {
        INSIDE_FIRST_PERSON = 0,
        INSIDE_THIRD_PERSON = 1,
    }

    internal const uint EXCLUDE_DEATH = 3;
    internal const int HUD_STATE_COCKPIT = 8;
    internal const float CUT_COSINE = 0.95f;
    internal const float DEATH_NEAR_RANGE = 50.0f;
    internal const float DEATH_SHAKE_TIME = 2.0f;

    public ref partial struct ScopedFlag
    {
        public ScopedFlag(ref bool value)
        {
            flag = ref value;
            flag = true;
        }

        private void Destruct()
        {
            flag = false;
        }

        public void Delete() => Destruct();

        public void Dispose() => Destruct();

        public ref bool flag;
    }

    public partial class DeathCam : GameCamera
    {
        public DeathCam()
        {
            speed = 1.0f;
            time = 0.0f;
            duration = 1.5f;
            slowdown = 0.85f;
            maxSpeed = 100.0f;
        }

        public override void set_target(IObjRW? @object)
        {
            target.CopyFrom(@object);
            if (target.get() != null)
            {
                CShip? ship = CShip.cast((GameObject?)target.get());
                if (ship != null && ship.atmosphereSolar != null)
                {
                    maxSpeed = 50.0f;
                    slowdown = 0.85f;
                }
                position = target.get()!.get_position();
                velocity = target.get()!.get_velocity();
                float magnitude = velocity.Magnitude();
                if (magnitude > maxSpeed)
                {
                    velocity = velocity * (1.0f / magnitude) * maxSpeed;
                }
            }
            else
            {
                position = new Vector(0.0f, 0.0f, 0.0f);
                velocity = new Vector(-1.0f, 0.0f, 0.0f);
            }
        }

        public override bool is_finished()
        {
            return time == 0.0f;
        }

        public override void update(float dt)
        {
            if (is_finished())
            {
                return;
            }
            if (time > 0.0f)
            {
                time -= dt;
                if (time < 0.0f)
                {
                    time = 0.0f;
                }
            }

            float elapsed = duration - time;
            if (elapsed < DEATH_SHAKE_TIME)
            {
                float fade = (DEATH_SHAKE_TIME - elapsed) * 0.5f;
                float angle = fade * fade * 0.03f;
                rotation.YRotateLeft(RandRange(-angle, angle));
                rotation.ZRotateLeft(RandRange(-angle, angle));
            }
            dirty = true;
            transform.Orientation = rotation;

            speed -= dt * slowdown;
            if (speed < 0.0f)
            {
                speed = 0.0f;
            }
            place = place + velocity * (dt * speed);
            dirty = true;
            transform.Translation = place;
        }

        public Vector position;
        public new Vector velocity;
        public Matrix3 rotation;
        public Vector place;
        public float speed;
        public float time;
        public float duration;
        public float slowdown;
        public float maxSpeed;
    }

    public partial class SpaceApp : IEnvironment, Event.Handler
    {
        public override bool unknown04(uint window, uint message, uint wParam)
        {
            return false;
        }

        public override void mouse_leave()
        {
        }

        public override void unknown18(uint unknown)
        {
        }

        public override int get_type()
        {
            return 0;
        }

        public override void init()
        {
        }

        public override void unknown28()
        {
        }

        public bool active;
        public bool exitShown;
        public bool loading;
        public FirstPersonCamera firstPerson = new();
        public ThirdPersonCamera thirdPerson = new();
        public TurretCamera turret = new();
        public RearViewCamera rearView = new();
        internal DeathCam death = new();
        public ScriptCamera script = new();
        public StaticCamera staticCamera = new();
        public StaticDockingCamera docking = new();
        public GameCamera? camera;
        public int insideView;
        public bool scriptCameraSet;
        public bool launchHold;
        public bool shipDocking;
        public bool shipDockingStarted;
        public Watcher<IObjRW> player = new();
        public uint playerShipID;
        public int state;
        public uint pendingSystem;
        public uint pendingBase;

        protected virtual void Destruct()
        {
            player.Delete();
            docking.Delete();
            staticCamera.Delete();
            script.Delete();
            death.Delete();
            rearView.Delete();
            turret.Delete();
            thirdPerson.Delete();
            firstPerson.Delete();
            Event.Handler.Destruct(this);
        }

        public void Delete() => Destruct();
    }

    internal static SpaceApp? App_app;

    internal static SpaceApp App()
    {
        App_app ??= new SpaceApp();
        return App_app;
    }

    internal static byte Modifiers(bool shift, bool control)
    {
        return (byte)((shift ? 1 : 0) | (control ? 2 : 0));
    }

    public partial class SpaceApp
    {
        public SpaceApp()
        {
            active = false;
            exitShown = false;
            loading = false;
            camera = null;
            insideView = (int)InsideView.INSIDE_THIRD_PERSON;
            scriptCameraSet = false;
            launchHold = false;
            shipDocking = false;
            shipDockingStarted = false;
            playerShipID = 0;
            state = STATE_NONE;
            pendingSystem = 0;
            pendingBase = 0;
        }

        public void load_cameras()
        {
            string? file = GetFullFilename("cameras.ini");
            using INI_Reader ini = new();
            if (!ini.open(file, false))
            {
                return;
            }

            while (ini.read_header())
            {
                EngineCamera? view;
                if (ini.is_header("WinCamera"))
                {
                    view = interfaceCamera;
                }
                else if (ini.is_header("CockpitCamera"))
                {
                    view = firstPerson;
                }
                else if (ini.is_header("ThirdPersonCamera"))
                {
                    view = thirdPerson;
                }
                else if (ini.is_header("TurretCamera"))
                {
                    view = turret;
                }
                else if (ini.is_header("RearViewCamera"))
                {
                    view = rearView;
                }
                else if (ini.is_header("DeathCamera"))
                {
                    view = death;
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Unknown camera type? (%s)", "Lancer/space/space.cpp",
                        382, ini.get_header_ptr());
                    continue;
                }

                while (ini.read_value())
                {
                    string? name = ini.get_name_ptr();
                    string? value = ini.get_value_string();
                    if (!view.set_parameter(name, value))
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: [%s] unknown property '%s = %s'",
                            "Lancer/space/space.cpp", 393, ini.get_header_ptr(), name, value);
                    }
                }
            }
        }

        public void switch_camera(GameCamera? next, bool force)
        {
            if (camera == next && !force)
            {
                return;
            }

            Vector last = camera != null ? camera.Orientation.GetK() : Transform.Identity.Orientation.GetK();
            bool none = camera == null;
            if (camera != null)
            {
                camera.deactivate();
                camera = null;
                SetCurrentCamera(null);
            }

            if (next != null)
            {
                global::Liberty.Platform.Interop.User32.GetClientRect(mainWindow, out global::Liberty.Platform.Interop.Rect client);
                global::Liberty.Engine.Cameras.ViewPane pane = new();
                pane.X0 = 0;
                pane.Y0 = 0;
                pane.X1 = client.Right - 1;
                pane.Y1 = client.Bottom - 1;
                next.set_target(player.get());
                if (pane.X1 <= 0 || pane.Y1 <= 0)
                {
                    pane.X1 = screenWidth - 1;
                    pane.Y1 = screenHeight - 1;
                }
                next.activate(pane);

                byte[] color = new byte[3];
                StarSys_GetClearColor(next.Position, color);
                next.set_clear_color(color[0], color[1], color[2]);
                next.clearDepth = true;
                next.clear();
            }
            camera = next;
            SetCurrentCamera(next);

            Vector current = next != null ? next.Orientation.GetK() : Transform.Identity.Orientation.GetK();
            if ((Vector.Dot(last, current) < CUT_COSINE || none) && camera != null)
            {
                camera.cut = true;
            }
        }

        public GameCamera? set_camera(string? name, IObjRW? @object)
        {
            bool scripted = false;
            string view = Text.Fit(name, 31);
            GameCamera? next = null;
            if (string.CompareOrdinal(view, "player") == 0)
            {
                Space_ReleaseStatusKeys();
                switch (insideView)
                {
                    case (int)InsideView.INSIDE_THIRD_PERSON:
                        next = thirdPerson;
                        break;
                    case (int)InsideView.INSIDE_FIRST_PERSON:
                        next = firstPerson;
                        break;
                }
                Mouse_SetCursor("Cross", true);
                Mouse_SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "first_person") == 0)
            {
                Space_ReleaseStatusKeys();
                next = firstPerson;
                insideView = (int)InsideView.INSIDE_FIRST_PERSON;
                Mouse_SetCursor("Cross", true);
                Mouse_SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "third_person") == 0)
            {
                Space_ReleaseStatusKeys();
                next = thirdPerson;
                insideView = (int)InsideView.INSIDE_THIRD_PERSON;
                Mouse_SetCursor("Cross", true);
                Mouse_SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "turret") == 0)
            {
                next = turret;
                Mouse_SetCursor("Cross", true);
                Mouse_SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "rearview") == 0)
            {
                next = rearView;
                Mouse_SetCursor("Cross", true);
                Mouse_SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "death") == 0)
            {
                next = death;
                Mouse_SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "script") == 0)
            {
                scripted = true;
                next = script;
                Mouse_SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "static") == 0)
            {
                next = staticCamera;
                Mouse_SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "docking") == 0)
            {
                next = docking;
                Mouse_SetEnabled(false);
            }

            if (next != null)
            {
                switch_camera(next, scripted);
                if (@object != null)
                {
                    next.set_target(@object);
                }
            }
            return next;
        }

        public bool key_command(ShipKeyCommand? command)
        {
            if (camera != null)
            {
                camera.filter_key_command(command);
                if (command!.@event == USER_NONE)
                {
                    return true;
                }
                if (camera.handle_key_event(new global::System.ReadOnlySpan<int>(ref command.@event)) != 0)
                {
                    return true;
                }
            }
            if (command!.@event < USER_CANCEL)
            {
                return false;
            }

            if (camera != null)
            {
                GameObject? @object = (GameObject?)camera.target.get();
                if (@object != null && @object.kind == (int)OBJDB_SHIP)
                {
                    ((EquippedObj)@object).key_command(command);
                }
            }
            return true;
        }

        public override bool key_message(uint window, uint message, uint wParam, uint lParam)
        {
            ShipKeyCommand command = new();
            command.@event = USER_KEY;
            command.message = message;
            command.wParam = wParam;
            command.lParam = lParam;
            bool control = (global::Liberty.Platform.Keyboard.GetKeyState(VK_CONTROL) & 0x8000) != 0;
            bool shift = (global::Liberty.Platform.Keyboard.GetKeyState(VK_SHIFT) & 0x8000) != 0;
            command.modifiers = Modifiers(shift, control);

            int keyState = 0;
            switch (message)
            {
                case WM_KEYUP:
                case WM_SYSKEYUP:
                    keyState = 0x100;
                    break;
                case WM_KEYDOWN:
                case WM_SYSKEYDOWN:
                    keyState = 0x200;
                    break;
            }
            command.inputState = (byte)keyState;

            if (!Chat_IsInputOpen())
            {
                key_command(command);
            }
            return true;
        }

        public override bool mouse_move(uint window, uint wParam, uint lParam)
        {
            ShipKeyCommand command = new();
            command.@event = USER_MOVE;
            command.message = WM_MOUSEMOVE;
            command.wParam = wParam;
            command.lParam = lParam;
            command.position.X = (short)(ushort)(lParam & 0xFFFF);
            command.position.Y = (short)(ushort)((lParam >> 16) & 0xFFFF);
            key_command(command);
            return true;
        }

        public override bool mouse_button(uint window, uint message, uint wParam, uint lParam)
        {
            ShipKeyCommand command = new();
            command.position.X = (short)(ushort)(lParam & 0xFFFF);
            command.position.Y = (short)(ushort)((lParam >> 16) & 0xFFFF);
            command.@event = USER_BUTTON;
            command.message = message;
            command.wParam = wParam;
            command.lParam = lParam;
            command.modifiers = Modifiers((wParam & MK_SHIFT) != 0, (wParam & MK_CONTROL) != 0);

            int buttonState = 0;
            switch (message)
            {
                case WM_LBUTTONDOWN:
                    buttonState = 0x201;
                    break;
                case WM_LBUTTONUP:
                    buttonState = 0x101;
                    break;
                case WM_RBUTTONDOWN:
                    buttonState = 0x202;
                    break;
                case WM_RBUTTONUP:
                    buttonState = 0x102;
                    break;
                case WM_MBUTTONDOWN:
                    buttonState = 0x204;
                    break;
                case WM_MBUTTONUP:
                    buttonState = 0x104;
                    break;
                case WM_LBUTTONDBLCLK:
                    buttonState = 0x401;
                    break;
                case WM_RBUTTONDBLCLK:
                    buttonState = 0x402;
                    break;
            }
            command.inputState = (byte)buttonState;
            return key_command(command);
        }

        public override bool mouse_wheel(uint window, uint wParam, uint lParam)
        {
            ShipKeyCommand command = new();
            command.@event = USER_WHEEL;
            command.message = 0;
            command.wParam = wParam;
            command.lParam = lParam;
            command.position.X = (short)(ushort)(lParam & 0xFFFF);
            command.position.Y = (short)(ushort)((lParam >> 16) & 0xFFFF);
            command.modifiers = Modifiers((wParam & MK_SHIFT) != 0, (wParam & MK_CONTROL) != 0);
            command.inputState = 0;
            key_command(command);
            return true;
        }

        public override void refresh_view(uint width, uint height)
        {
            if (camera != null)
            {
                global::Liberty.Engine.Cameras.ViewPane pane = new();
                pane.X0 = 0;
                pane.Y0 = 0;
                pane.X1 = (int)(width - 1);
                pane.Y1 = (int)(height - 1);
                camera.set_view_pane(pane);
            }
        }

        public virtual bool handle(int @event)
        {
            HUD_Status? status = hudStatus;
            switch (@event)
            {
                case USER_COCKPIT_CAMERA_MODE:
                    if (NeuroNet_IsUnavailable())
                    {
                        break;
                    }
                    if (insideView == (int)InsideView.INSIDE_FIRST_PERSON)
                    {
                        insideView = (int)InsideView.INSIDE_THIRD_PERSON;
                        Space_SetCamera("third_person");
                        HUD_SetInterfaceStateBits(HUD_STATE_COCKPIT, false);
                    }
                    else if (insideView == (int)InsideView.INSIDE_THIRD_PERSON)
                    {
                        insideView = (int)InsideView.INSIDE_FIRST_PERSON;
                        Space_SetCamera("first_person");
                        HUD_SetInterfaceStateBits(HUD_STATE_COCKPIT, true);
                    }
                    return true;

                case USER_AUTO_TURRET:
                    if (NeuroNet_IsUnavailable())
                    {
                        break;
                    }
                    status!.turretView = !status.turretView;
                    if (status.turretView)
                    {
                        IBehaviorManager? behavior = GetBehaviorManager(player.get());
                        if (behavior != null)
                        {
                            behavior.reset_current_behavior_direction();
                        }
                        Space_SetCamera("turret");
                    }
                    else
                    {
                        KeyMap_SendEvent(USER_LOOK_ROTATE_CAMERA_RESET, false);
                        Space_SetCamera("player");
                    }
                    status.show_mode_texts();
                    return true;

                case USER_REARVIEW_CAMERA_MODE:
                    if (NeuroNet_IsUnavailable() && !status!.rearView)
                    {
                        break;
                    }
                    status!.rearView = KeyMap_GetState()!.down;
                    if (status.rearView)
                    {
                        Space_SetCamera("rearview");
                    }
                    else if (camera == rearView)
                    {
                        Space_SetCamera(status.turretView ? "turret" : "player");
                    }
                    status.show_mode_texts();
                    return true;

                case USER_REARVIEW_CAMERA_MODE_OFF:
                    status!.rearView = false;
                    if (camera == rearView)
                    {
                        Space_SetCamera(status.turretView ? "turret" : "player");
                    }
                    status.show_mode_texts();
                    return true;

                case USER_CANCEL:
                    if (global::Liberty.Game.Common.Globals.SinglePlayer() && shipDocking)
                    {
                        CShip? ship = CShip.cast((GameObject?)player.get());
                        if (ship == null)
                        {
                            break;
                        }
                        IBehaviorManager? behavior = ship.get_behavior_interface();
                        if (behavior == null)
                        {
                            break;
                        }
                        IObjRW? port = null;
                        int index = -1;
                        behavior.get_docking_port(ref port, ref index);
                        if (port != null)
                        {
                            uint target = 0;
                            port.get_dock_target(ref target);
                            if (target != 0)
                            {
                                Globals.g_pServer!.Dock(target, clientID);
                                return true;
                            }
                        }
                    }
                    break;
            }

            return false;
        }

        public void carry_out_pending()
        {
            if (pendingSystem != 0)
            {
                CObject? ship = CObject.cast((GameObject?)player.get());
                RefreshLoadingProgress();
                PhySys.CreateParms parms = new();
                parms.mass = ship!.get_mass();
                parms.hasInertia = true;
                parms.momentOfInertia = ship.get_moment_of_inertia();
                parms.collisionState = PhySys.GetCollisionState(ship);
                PhySys.GetDamping(ship, ref parms.linearDamping, ref parms.angularDamping);
                parms.collisionGroup = PhySys.GetCollisionGroup(ship)!;
                ship.unmake_physical();
                StarSys_Unload((GameObject?)player.get());
                Player_SetSystem(pendingSystem);
                StarSys_Load(pendingSystem);
                parms.system = pendingSystem;
                ship.remake_physical(parms, 0.0f);
                Globals.g_pServer!.SystemSwitchOutComplete(playerShipID, clientID);
                pendingSystem = 0;
            }
            else if (pendingBase != 0)
            {
                Player_SetBase(pendingBase);
                Player_SetLocation(0);
                state = STATE_BASE;
                pendingBase = 0;
            }
        }

        public override void shutdown()
        {
            StarSys_Shutdown();
            leave();
            CObject.ReleaseAll();
            ZItem.Shutdown();
        }

        public override bool enter(bool skip_arrival)
        {
            using ScopedFlag flag = new ScopedFlag(ref loading);
            LoadingScreen_Show();
            NeuroNet_Create(true);
            RefreshLoadingProgress();
            active = true;
            KeyMap_ActivateMap("IDR_SPACE");

            Globals.g_pServer!.RequestCreateShip(clientID);
            createShipAnswered = false;
            createShipResponse = false;
            WaitForAnswer(ref createShipAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
            if (!createShipAnswered)
            {
                if (global::Liberty.Game.Common.Globals.SinglePlayer())
                {
                    returnToIntro = true;
                }
                else
                {
                    serverConnectionLost = true;
                }
                state = STATE_NONE;
                return true;
            }

            RefreshLoadingProgress();
            JumpEffect_Load();
            StarEffects_LoadShapes();
            RefreshLoadingProgress();

            string path = "";
            GetFileSysPath(ref path, "fx\\lightanim.ini", null);
            Light.LoadAnimations(path);
            ClientFuseDB.Load();
            GetFileSysPath(ref path, clientConfig.gate_tunnels, null);
            GateTunnel_Load(path);
            SoundArch_LoadClasses(1);
            RefreshLoadingProgress();

            StarSys_Load(Player_GetSystem());
            RefreshLoadingProgress();
            create_player_ship();
            RefreshLoadingProgress();
            Globals.g_pServer.Update();
            RefreshLoadingProgress();

            string file = "";
            Archetype_Client.CliShip? cli = (Archetype_Client.CliShip?)((Ship?)(GameObject?)player.get())!.get_shiparch()!.cliObj;
            if (cli!.cockpit.value.Length == 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/space.cpp", 897,
                    "ship has no cockpit definition");
                GetFileSysPath(ref file, "cockpits\\cockpit.ini", null);
            }
            else
            {
                GetFileSysPath(ref file, cli.cockpit.value, null);
            }
            firstPerson.load(file);
            thirdPerson.load(file);
            turret.load(file);
            rearView.load(file);

            HUD_Load();
            shipDocking = false;
            RefreshLoadingProgress();
            switch_camera(null, false);
            cameraShake = 0.0f;
            RefreshLoadingProgress();
            load_cameras();
            RefreshLoadingProgress();
            FadeToBlack_FadeIn(true);
            exitShown = false;

            int[] events = new int[] { USER_NEXT_OBJECT, USER_PREV_OBJECT, USER_CANCEL, USER_COCKPIT_CAMERA_MODE,
                USER_REARVIEW_CAMERA_MODE_OFF, USER_REARVIEW_CAMERA_MODE, USER_AUTO_TURRET };
            foreach (int @event in events)
            {
                ((Event.Handler)this).add(@event);
            }
            RefreshLoadingProgress();
            ArrivalText_ShowSystemDelayed();

            launchHold = true;
            if (HUD_HasInterfaceState(HUD_STATE_COCKPIT))
            {
                insideView = (int)InsideView.INSIDE_FIRST_PERSON;
            }
            if (camera == null)
            {
                set_camera("player", null);
            }

            WaitForAnswer(ref shipLaunched, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
            if (!shipLaunched)
            {
                if (global::Liberty.Game.Common.Globals.SinglePlayer())
                {
                    returnToIntro = true;
                }
                else
                {
                    serverConnectionLost = true;
                }
            }
            state = STATE_NONE;
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                Chat_ShowMessageWindow(true);
            }
            RefreshLoadingProgress();
            return true;
        }

        public override void leave()
        {
            KeyMap_DeactivateMap("IDR_SPACE");
            ((Event.Handler)this).remove_all();
            archetypeCache.release();
            CharacterInfo_ResetScripts();
            switch_camera(null, false);
            firstPerson.release_cockpit();
            thirdPerson.release_cockpit();
            turret.release_cockpit();
            rearView.release_cockpit();
            HUD_Unload();
            launchHold = false;
            scriptCameraSet = false;
            shipDocking = false;
            neuroNetDialogOpen = false;
            shipDockingStarted = false;

            CShip? ship = CShip.cast((GameObject?)player.get());
            if (ship != null && ship.is_control_excluded(CEqObj.EXCLUDE_ALL))
            {
                ship.set_control_exclusion(0);
            }
            active = false;

            StarSys_Unload(null);
            Mouse_SetCursor("Arrow", true);
            CObject.ReleaseAll();
            ZItem.Shutdown();
            ClientFuseDB.Shutdown();
            JumpEffect_Unload();
            StarEffects_UnloadShapes();
            GateTunnel_Unload();
            Effect_RemoveAll();
            GameLight_ClearTree();
            GameLight_ReleaseAll();
            GameLight_ShrinkHeap();
            Light.FreeAnimations();
            Sound_Shutdown();
            SoundArch_ReleaseClasses(1);
            AnimDB.Shutdown();
            NeuroNet_Destroy();
        }

        public override int update(float dt)
        {
            if (camera == null)
            {
                return STATE_INTRO;
            }

            if (!Timing_IsGameSuspended())
            {
                state = STATE_NONE;
                ObjDB_Update(dt);
                AnimDB.Update(dt);
                PhySys.Update(StarSys_GetSystem(), dt);
                ObjDB_MoveBeams(dt);
                Collide_Update();
                Tradelane_Update(dt, camera);
                if (GetConfigOption((int)CONFIG_LIGHTING) != 0)
                {
                    GameLight_UpdateAll(dt);
                    GameLight_BuildTree();
                }
                update_docking();
                if (camera != null)
                {
                    camera.update(dt);
                }
                StarSys_Update(dt);
                MaterialLib_Update(dt);
            }

            Sound_SetViewMode(camera!.get_view_mode());
            Sound_Update(camera, dt);

            bool drawn = RenderMgr_BeginScene();
            if (drawn)
            {
                WireControls_Begin();
                ButtonControl_Load();
                HUD_UpdateMouseSteering();
                HUD_Targetable_Objects_HideIndicators();
                if (camera != null)
                {
                    camera.setup();
                    camera.render(0xFFFF, 0);
                }
                WireControls_Flush();
                ButtonControl_Flush();
                Font_Flush();
                Win3D_Draw();
                if (dt > 0.0f && !Timing_IsSuspended())
                {
                    FadeToBlack_Update(dt);
                    FadeToBlack_Draw(camera);
                }
                RenderMgr_EndScene();
            }

            ObjDB_RemoveGone();
            if (!Timing_IsGameSuspended())
            {
                ObjDB_UpdateRemote(dt);
            }
            carry_out_pending();

            if (player.get() != null)
            {
                Player_SetPosition(player.get()!.get_position());
                Player_SetOrientation(player.get()!.get_orientation());
            }

            if (camera != null && camera.is_finished())
            {
                if (player.get() == null)
                {
                    if (!exitShown)
                    {
                        NN_Exit_ShowShipLostMessage();
                        exitShown = true;
                    }
                }
                else
                {
                    set_camera("player", player.get());
                    scriptCameraSet = false;
                }
            }

            if (drawn)
            {
                RenderMgr_SwapBuffers();
            }
            LoadingScreen_Start();
            return state;
        }

        public void update_docking()
        {
            if (launchHold)
            {
                CShip? ship = CShip.cast((GameObject?)player.get());
                if (ship != null && !ship.is_control_excluded(CEqObj.EXCLUDE_PLAYER))
                {
                    launchHold = false;
                    if (!scriptCameraSet)
                    {
                        set_camera("player", null);
                    }
                }
            }
            else if (!shipDocking)
            {
                IObjRW? watched = camera!.target.get();
                CShip? ship = CShip.cast((GameObject?)player.get());
                if (ship != null && watched == player.get())
                {
                    IObjRW? port = null;
                    int index = -1;
                    IBehaviorManager? behavior = ship.get_behavior_interface();
                    shipDocking = behavior != null && behavior.get_docking_port(ref port, ref index);
                    if (shipDocking)
                    {
                        Globals.g_pServer!.SPRequestInvincibility(ship.id, true, INVINCIBILITY_DOCKING, clientID);
                        uint type = 0;
                        if (port != null)
                        {
                            port.get_type(ref type);
                        }
                        if ((type & (OBJ_DOCKING_RING | OBJ_STATION)) != 0)
                        {
                            Transform view = Transform.Identity;
                            if (Ship_GetDockCamera((GameObject?)port, (uint)index, ref view))
                            {
                                Space_SetDockingCamera(view);
                            }
                        }
                        Space_ReleaseStatusKeys();
                        if (!Letterbox_IsOn())
                        {
                            Letterbox_Set(1.0f, 3.0f);
                            Mouse_SetEnabled(false);
                        }
                        ship.set_control_exclusion(CEqObj.EXCLUDE_PLAYER);
                    }
                }
            }

            if (shipDocking)
            {
                Ship? ship = (Ship?)(GameObject?)player.get();
                if (ship != null)
                {
                    if (shipDockingStarted)
                    {
                        if (ship.jumpState == 0)
                        {
                            shipDockingStarted = false;
                            shipDocking = false;
                        }
                    }
                    else if (ship.jumpState != 0)
                    {
                        shipDockingStarted = true;
                    }
                }
            }
        }

        public Ship? create_player_ship()
        {
            Ship ship = new Ship();
            Archetype.Ship? arch = Archetype.GetShip(Player_GetShipArch());
            arch!.load();
            ship.make_cobject(arch);
            arch.Release();
            CShip? cship = CShip.cast(ship);

            CShip.CreateParms parms = new();
            parms.id = playerShip;
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = clientID;
            parms.vibe = Player_GetReputation();
            parms.costume = Player_GetCommCostume();
            parms.voiceID = Player_GetVoice();
            parms.hitPts = Player_GetHullStatus() * arch.hitPoints;
            parms.equipment.CopyFrom(new EquipDescVector(Player_GetEquipment()!));
            parms.collisionGroups.CopyFrom(Player_GetCollisionGroups()!);
            uint rank = 0;
            Reputation.Vibe.GetRank(Player_GetReputation(), ref rank);
            parms.rank = rank;
            int length = 0;
            while (playerName[length] != 0)
            {
                parms.name[length] = playerName[length];
                length++;
            }
            parms.name[length] = 0;
            cship!.init(parms);

            cship.get_archetype()!.cliObj!.load(true);
            ShapeDB_LoadEquipment(parms.equipment, true);
            ShapeDB_HookUpInstanceMaterials(ship.get_index());
            ship.on_created();

            ObjDB_Add(ship, true);
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                cship.enable_collisions_r(true);
            }

            playerShipID = playerShip;
            player.CopyFrom(ship);
            shipLaunched = false;
            Globals.g_pServer!.PlayerLaunch(playerShip, clientID);
            return ship;
        }
    }
}
