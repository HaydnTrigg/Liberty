using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public static class Space
{
    public static ClientGameObject? GetPlayer()
    {
        return (ClientGameObject?)Instance().Player.Get();
    }

    public static uint GetClientId()
    {
        return Player.ClientId;
    }

    public static bool IsPlayerShip(uint id)
    {
        return !NicknameId.IsNull(id) && Instance().PlayerShipId == id;
    }

    public static void Landed(uint @base)
    {
        Player.SetBase(@base);
        Player.SetLocation(0);
        Instance().State = GameState.RefreshBase;
    }

    public static void StartDeathView()
    {
        SpaceEnvironment space = Instance();

        SpatialPartition? spatial = ObjectDatabase.Instance!.GetSpatial(ObjectType.Solars);
        if (spatial != null)
        {
            SpatialPartition.QueryResult found = new SpatialPartition.QueryResult();
            if (spatial.Query(new Geometry.Sphere(space.Camera!.Position, DeathNearRange), found) > 0)
            {
                ReleaseStatusKeys();
                space._death.MaxSpeed = 100.0f;
            }
            else
            {
                if (HudStatus.Instance!.RearView)
                {
                    KeyMap.SendEvent(UserCommand.RearViewCameraModeOff, false);
                }
                space._death.MaxSpeed = 200.0f;
            }
        }
        else
        {
            space._death.MaxSpeed = 200.0f;
        }
        space._death.Slowdown = 0.5f;

        if (space.Camera == space.FirstPerson)
        {
            space.SetCamera("third_person", space.Player.Get());
        }

        ref readonly Transform view = ref ((EngineCamera)EngineCamera.GetCurrent()!).Transform;
        space._death.SetTransform(view);
        space._death.Rotation = view.Orientation;
        space._death.Place = view.Translation;
        space._death.TimeLeft = space._death.Duration;
        space._death.DriftFactor = 1.0f;

        EquippedObject? ship = EquippedObject.Cast((ClientGameObject?)space.Player.Get());
        if (ship != null && !ship.IsControlExcluded(ExcludeDeath))
        {
            ship.SetControlExclusion(ExcludeDeath);
        }
        space.SetCamera("death", space.Player.Get());
    }

    public static void SetPendingSystem(uint system)
    {
        Instance().PendingSystem = system;
    }

    public static void SetPendingBase(uint @base)
    {
        Instance().PendingBase = @base;
    }

    public static bool IsLoading()
    {
        return Instance().Loading;
    }

    public static GameEnvironment? GetEnvironment()
    {
        return Instance();
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? GetFirstPersonCamera()
    {
        return Instance().FirstPerson;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? GetThirdPersonCamera()
    {
        return Instance().ThirdPerson;
    }

    public static global::Liberty.Engine.Cameras.IRenderCamera? GetTurretCamera()
    {
        return Instance().Turret;
    }

    public static bool IsInside()
    {
        return EngineCamera.GetCurrent() == Instance().FirstPerson;
    }

    public static bool IsDockingView()
    {
        return EngineCamera.GetCurrent() == Instance().Docking;
    }

    public static void SetView(string? name)
    {
        SpaceEnvironment space = Instance();
        if (space.Active)
        {
            space.SetCamera(name, null);
        }
    }

    public static void SetScriptCamera(SpaceObject? @object, Transform? transform, string? script)
    {
        SpaceEnvironment space = Instance();
        space.Script.SetScript(script, @object, transform);
        if (space.Active)
        {
            space.SetCamera("script", null);
        }
        space.ScriptCameraSet = true;
    }

    public static bool IsScriptCameraSet()
    {
        return Instance().ScriptCameraSet;
    }

    public static void SetStaticCamera(in Transform transform)
    {
        SpaceEnvironment space = Instance();
        space.StaticCamera.SetTransform(transform);
        if (space.Active)
        {
            space.SetCamera("static", null);
        }
    }

    public static void SetDockingCamera(in Transform transform)
    {
        SpaceEnvironment space = Instance();
        space.Docking.SetTransform(transform);
        if (space.Active)
        {
            space.SetCamera("docking", null);
        }
    }

    public static void FadeOutDockingCamera(float time)
    {
        SpaceEnvironment space = Instance();
        if (space.Camera != space.Docking)
        {
            GameLog.Error("static docking camera must be the active camera before setting the fade out timer");
        }
        space.Docking.FadeOut(time);
    }

    public static void SetCameraCut()
    {
        SpaceEnvironment space = Instance();
        if (space.Camera != null)
        {
            space.Camera.Cut = true;
        }
    }

    public static void ReleaseStatusKeys()
    {
        HudStatus? status = HudStatus.Instance;
        if (status!.RearView)
        {
            KeyMap.SendEvent(UserCommand.RearViewCameraModeOff, false);
        }
        if (status.TurretView)
        {
            KeyMap.SendEvent(UserCommand.AutoTurret, false);
        }
    }

    public static bool HandleKeyCommand(ShipKeyCommand? command)
    {
        SpaceEnvironment space = Instance();
        if (space.Active)
        {
            return space.KeyCommand(command);
        }
        return false;
    }

    public static bool CreateShipAnswered;
    public static bool ShipLaunched;

    public enum InsideView
    {
        FirstPerson = 0,
        ThirdPerson = 1,
    }

    internal const ControlExclusion ExcludeDeath = ControlExclusion.Behavior | ControlExclusion.Reserved;
    internal const float CutCosine = 0.95f;
    internal const float DeathNearRange = 50.0f;
    internal const float DeathShakeTime = 2.0f;

    public ref struct ScopedFlag
    {
        public ScopedFlag(ref bool value)
        {
            Flag = ref value;
            Flag = true;
        }

        private void Destruct()
        {
            Flag = false;
        }

        public void Dispose() => Destruct();

        public ref bool Flag;
    }

    public class DeathCamera : GameCamera
    {
        public DeathCamera()
        {
            DriftFactor = 1.0f;
            TimeLeft = 0.0f;
            Duration = 1.5f;
            Slowdown = 0.85f;
            MaxSpeed = 100.0f;
        }

        public override void SetTarget(SpaceObject? @object)
        {
            Target.CopyFrom(@object);
            if (Target.Get() != null)
            {
                Ship? ship = Ship.Cast((ClientGameObject?)Target.Get());
                if (ship != null && ship.AtmosphereSolar != null)
                {
                    MaxSpeed = 50.0f;
                    Slowdown = 0.85f;
                }
                Velocity = Target.Get()!.GetVelocity();
                float magnitude = Velocity.Magnitude();
                if (magnitude > MaxSpeed)
                {
                    Velocity = Velocity * (1.0f / magnitude) * MaxSpeed;
                }
            }
            else
            {
                Velocity = new Vector(-1.0f, 0.0f, 0.0f);
            }
        }

        public override bool IsFinished()
        {
            return TimeLeft == 0.0f;
        }

        public override void Update(float delta)
        {
            if (IsFinished())
            {
                return;
            }
            if (TimeLeft > 0.0f)
            {
                TimeLeft -= delta;
                if (TimeLeft < 0.0f)
                {
                    TimeLeft = 0.0f;
                }
            }

            float elapsed = Duration - TimeLeft;
            if (elapsed < DeathShakeTime)
            {
                float fade = (DeathShakeTime - elapsed) * 0.5f;
                float angle = fade * fade * 0.03f;
                Rotation.YRotateLeft(SpaceRandom.Range(-angle, angle));
                Rotation.ZRotateLeft(SpaceRandom.Range(-angle, angle));
            }
            InverseOutOfDate = true;
            Transform.Orientation = Rotation;

            DriftFactor -= delta * Slowdown;
            if (DriftFactor < 0.0f)
            {
                DriftFactor = 0.0f;
            }
            Place = Place + Velocity * (delta * DriftFactor);
            InverseOutOfDate = true;
            Transform.Translation = Place;
        }

        public new Vector Velocity;
        public Matrix3 Rotation;
        public Vector Place;
        public float DriftFactor;
        public float TimeLeft;
        public float Duration;
        public float Slowdown;
        public float MaxSpeed;
    }

    public class SpaceEnvironment : GameEnvironment, Event.IHandler
    {
        public override int GetKind()
        {
            return 0;
        }

        public override void Init()
        {
        }

        public bool Active;
        public bool ShipLostMessageShown;
        public bool Loading;
        public FirstPersonCamera FirstPerson = new();
        public ThirdPersonCamera ThirdPerson = new();
        public TurretCamera Turret = new();
        public RearViewCamera RearView = new();
        internal DeathCamera _death = new();
        public ScriptCamera Script = new();
        public StaticCamera StaticCamera = new();
        public StaticDockingCamera Docking = new();
        public GameCamera? Camera;
        public int LastInsideView;
        public bool ScriptCameraSet;
        public bool LaunchHold;
        public bool ShipDocking;
        public bool ShipDockingStarted;
        public Watcher<SpaceObject> Player = new();
        public uint PlayerShipId;
        public int State;
        public uint PendingSystem;
        public uint PendingBase;

        public SpaceEnvironment()
        {
            Active = false;
            ShipLostMessageShown = false;
            Loading = false;
            Camera = null;
            LastInsideView = (int)InsideView.ThirdPerson;
            ScriptCameraSet = false;
            LaunchHold = false;
            ShipDocking = false;
            ShipDockingStarted = false;
            PlayerShipId = 0;
            State = GameState.None;
            PendingSystem = 0;
            PendingBase = 0;
        }

        public void LoadCameras()
        {
            string? file = GamePaths.GetFullFileName("cameras.ini");
            IniFileReader ini = new();
            if (!ini.Open(file))
            {
                return;
            }

            while (ini.ReadHeader())
            {
                EngineCamera? view;
                if (ini.IsHeader("WinCamera"))
                {
                    view = WindowManager.Camera;
                }
                else if (ini.IsHeader("CockpitCamera"))
                {
                    view = FirstPerson;
                }
                else if (ini.IsHeader("ThirdPersonCamera"))
                {
                    view = ThirdPerson;
                }
                else if (ini.IsHeader("TurretCamera"))
                {
                    view = Turret;
                }
                else if (ini.IsHeader("RearViewCamera"))
                {
                    view = RearView;
                }
                else if (ini.IsHeader("DeathCamera"))
                {
                    view = _death;
                }
                else
                {
                    GameLog.Warning($"Unknown camera type? ({ini.GetHeader()})");
                    continue;
                }

                while (ini.ReadValue())
                {
                    string? name = ini.GetValueName();
                    string? value = ini.GetValueString();
                    if (!view.SetParameter(name, value))
                    {
                        GameLog.Warning($"[{ini.GetHeader()}] unknown property '{name} = {value}'");
                    }
                }
            }
        }

        public void SwitchCamera(GameCamera? next, bool force)
        {
            if (Camera == next && !force)
            {
                return;
            }

            Vector lastDirection = Camera != null ? Camera.Orientation.GetK() : Transform.Identity.Orientation.GetK();
            bool hadNoCamera = Camera == null;
            if (Camera != null)
            {
                Camera.Deactivate();
                Camera = null;
                EngineCamera.SetCurrent(null);
            }

            if (next != null)
            {
                global::Liberty.Platform.Interop.User32.GetClientRect(ClientMain.MainWindow, out global::Liberty.Platform.Interop.Rect client);
                global::Liberty.Engine.Cameras.ViewPane pane = new();
                pane.Left = 0;
                pane.Top = 0;
                pane.Right = client.Right - 1;
                pane.Bottom = client.Bottom - 1;
                next.SetTarget(Player.Get());
                if (pane.Right <= 0 || pane.Bottom <= 0)
                {
                    pane.Right = DisplayManager.ScreenWidth - 1;
                    pane.Bottom = DisplayManager.ScreenHeight - 1;
                }
                next.Activate(pane);

                byte[] color = new byte[3];
                CurrentSystem.GetClearColor(next.Position, color);
                next.SetClearColor(color[0], color[1], color[2]);
                next.ClearDepth = true;
                next.Clear();
            }
            Camera = next;
            EngineCamera.SetCurrent(next);

            Vector currentDirection = next != null ? next.Orientation.GetK() : Transform.Identity.Orientation.GetK();
            if ((Vector.Dot(lastDirection, currentDirection) < CutCosine || hadNoCamera) && Camera != null)
            {
                Camera.Cut = true;
            }
        }

        public void SetCamera(string? name, SpaceObject? @object)
        {
            bool scripted = false;
            string view = name;
            GameCamera? next = null;
            if (string.CompareOrdinal(view, "player") == 0)
            {
                Space.ReleaseStatusKeys();
                switch (LastInsideView)
                {
                    case (int)InsideView.ThirdPerson:
                        next = ThirdPerson;
                        break;
                    case (int)InsideView.FirstPerson:
                        next = FirstPerson;
                        break;
                }
                Mouse.SetCursor("Cross", true);
                Mouse.SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "first_person") == 0)
            {
                Space.ReleaseStatusKeys();
                next = FirstPerson;
                LastInsideView = (int)InsideView.FirstPerson;
                Mouse.SetCursor("Cross", true);
                Mouse.SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "third_person") == 0)
            {
                Space.ReleaseStatusKeys();
                next = ThirdPerson;
                LastInsideView = (int)InsideView.ThirdPerson;
                Mouse.SetCursor("Cross", true);
                Mouse.SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "turret") == 0)
            {
                next = Turret;
                Mouse.SetCursor("Cross", true);
                Mouse.SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "rearview") == 0)
            {
                next = RearView;
                Mouse.SetCursor("Cross", true);
                Mouse.SetEnabled(true);
            }
            else if (string.CompareOrdinal(view, "death") == 0)
            {
                next = _death;
                Mouse.SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "script") == 0)
            {
                scripted = true;
                next = Script;
                Mouse.SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "static") == 0)
            {
                next = StaticCamera;
                Mouse.SetEnabled(false);
            }
            else if (string.CompareOrdinal(view, "docking") == 0)
            {
                next = Docking;
                Mouse.SetEnabled(false);
            }

            if (next != null)
            {
                SwitchCamera(next, scripted);
                if (@object != null)
                {
                    next.SetTarget(@object);
                }
            }
        }

        public bool KeyCommand(ShipKeyCommand? command)
        {
            if (Camera != null)
            {
                Camera.FilterKeyCommand();
                if (command!.Event == UserCommand.None)
                {
                    return true;
                }
                if (Camera.HandleKeyEvent(new global::System.ReadOnlySpan<int>(ref command.Event)))
                {
                    return true;
                }
            }
            if (command!.Event < UserCommand.Cancel)
            {
                return false;
            }

            if (Camera != null)
            {
                ClientGameObject? @object = (ClientGameObject?)Camera.Target.Get();
                if (@object != null && @object.Kind == (int)ObjectKind.Ship)
                {
                    ((ClientEquippedObject)@object).KeyCommand(command);
                }
            }
            return true;
        }

        public override void RefreshView(uint width, uint height)
        {
            if (Camera != null)
            {
                global::Liberty.Engine.Cameras.ViewPane pane = new();
                pane.Left = 0;
                pane.Top = 0;
                pane.Right = (int)(width - 1);
                pane.Bottom = (int)(height - 1);
                Camera.SetViewPane(pane);
            }
        }

        public virtual bool Handle(int @event)
        {
            HudStatus? status = HudStatus.Instance;
            switch (@event)
            {
                case UserCommand.CockpitCameraMode:
                    if (NeuroNet.IsUnavailable())
                    {
                        break;
                    }
                    if (LastInsideView == (int)InsideView.FirstPerson)
                    {
                        LastInsideView = (int)InsideView.ThirdPerson;
                        Space.SetView("third_person");
                        Hud.SetInterfaceStateBits(InterfaceState.Cockpit, false);
                    }
                    else if (LastInsideView == (int)InsideView.ThirdPerson)
                    {
                        LastInsideView = (int)InsideView.FirstPerson;
                        Space.SetView("first_person");
                        Hud.SetInterfaceStateBits(InterfaceState.Cockpit, true);
                    }
                    return true;

                case UserCommand.AutoTurret:
                    if (NeuroNet.IsUnavailable())
                    {
                        break;
                    }
                    status!.TurretView = !status.TurretView;
                    if (status.TurretView)
                    {
                        BehaviorManager? behavior = BehaviorManager.GetOrCreate(Player.Get());
                        if (behavior != null)
                        {
                            behavior.ResetCurrentBehaviorDirection();
                        }
                        Space.SetView("turret");
                    }
                    else
                    {
                        KeyMap.SendEvent(UserCommand.LookRotateCameraReset, false);
                        Space.SetView("player");
                    }
                    status.ShowModeTexts();
                    return true;

                case UserCommand.RearViewCameraMode:
                    if (NeuroNet.IsUnavailable() && !status!.RearView)
                    {
                        break;
                    }
                    status!.RearView = KeyMap.GetState()!.Down;
                    if (status.RearView)
                    {
                        Space.SetView("rearview");
                    }
                    else if (Camera == RearView)
                    {
                        Space.SetView(status.TurretView ? "turret" : "player");
                    }
                    status.ShowModeTexts();
                    return true;

                case UserCommand.RearViewCameraModeOff:
                    status!.RearView = false;
                    if (Camera == RearView)
                    {
                        Space.SetView(status.TurretView ? "turret" : "player");
                    }
                    status.ShowModeTexts();
                    return true;

                case UserCommand.Cancel:
                    if (GameMode.IsSinglePlayer() && ShipDocking)
                    {
                        Ship? ship = Ship.Cast((ClientGameObject?)Player.Get());
                        if (ship == null)
                        {
                            break;
                        }
                        BehaviorManager? behavior = ship.GetBehaviorInterface();
                        if (behavior == null)
                        {
                            break;
                        }
                        SpaceObject? port = null;
                        int index = -1;
                        behavior.GetDockingPort(ref port, ref index);
                        if (port != null)
                        {
                            uint target = 0;
                            port.GetDockTarget(ref target);
                            if (target != 0)
                            {
                                ClientMain.Server!.Dock(target, Liberty.Client.Screens.Player.ClientId);
                                return true;
                            }
                        }
                    }
                    break;
            }

            return false;
        }

        public void CarryOutPending()
        {
            if (PendingSystem != 0)
            {
                GameObject? ship = GameObject.Cast((ClientGameObject?)Player.Get());
                LoadingProgress.Refresh();
                PhysicsSystem.CreateParameters parameters = new();
                parameters.Mass = ship!.GetMass();
                parameters.HasInertia = true;
                parameters.MomentOfInertia = ship.GetMomentOfInertia();
                parameters.CollisionState = PhysicsSystem.GetCollisionState(ship);
                PhysicsSystem.GetDamping(ship, ref parameters.LinearDamping, ref parameters.AngularDamping);
                parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(ship)!;
                ship.UnmakePhysical();
                CurrentSystem.Unload((ClientGameObject?)Player.Get());
                Liberty.Client.Screens.Player.SetSystem(PendingSystem);
                CurrentSystem.Load(PendingSystem);
                parameters.System = PendingSystem;
                ship.RemakePhysical(parameters, 0.0f);
                ClientMain.Server!.SystemSwitchOutComplete(PlayerShipId, Liberty.Client.Screens.Player.ClientId);
                PendingSystem = 0;
            }
            else if (PendingBase != 0)
            {
                Liberty.Client.Screens.Player.SetBase(PendingBase);
                Liberty.Client.Screens.Player.SetLocation(0);
                State = GameState.Base;
                PendingBase = 0;
            }
        }

        public override void Shutdown()
        {
            CurrentSystem.Shutdown();
            Leave();
            GameObject.ReleaseAll();
            DepthSort.Shutdown();
        }

        public override bool Enter(bool skipArrival)
        {
            using ScopedFlag loadingScope = new ScopedFlag(ref Loading);
            LoadingScreen.Show();
            NeuroNet.Create(true);
            LoadingProgress.Refresh();
            Active = true;
            KeyMap.ActivateMap("IDR_SPACE");

            ClientMain.Server!.RequestCreateShip(Liberty.Client.Screens.Player.ClientId);
            Space.CreateShipAnswered = false;
            LoginManager.WaitForAnswer(ref Space.CreateShipAnswered, LoginManager.AnswerNoticeTime, LoginManager.AnswerTimeout);
            if (!Space.CreateShipAnswered)
            {
                if (GameMode.IsSinglePlayer())
                {
                    ClientMain.ReturnToIntro = true;
                }
                else
                {
                    ClientMain.ServerConnectionLost = true;
                }
                State = GameState.None;
                return true;
            }

            LoadingProgress.Refresh();
            JumpEffect.Load();
            StarEffects.LoadShapes();
            LoadingProgress.Refresh();

            string path = "";
            GamePaths.GetFileSystemPath(ref path, "fx\\lightanim.ini", null);
            LightAnimations.LoadAnimations(path);
            ClientFuseDatabase.Load();
            GamePaths.GetFileSystemPath(ref path, ClientConfig.Current.GateTunnels, null);
            GateTunnel.LoadAll(path);
            ArchetypeClient.IniSound.LoadClasses(SoundClasses.Space);
            LoadingProgress.Refresh();

            CurrentSystem.Load(Liberty.Client.Screens.Player.GetSystem());
            LoadingProgress.Refresh();
            CreatePlayerShip();
            LoadingProgress.Refresh();
            ClientMain.Server.Update();
            LoadingProgress.Refresh();

            string file = "";
            ArchetypeClient.Ship? shipArchetype = (ArchetypeClient.Ship?)((ClientShip?)(ClientGameObject?)Player.Get())!.GetShipArchetype()!.ClientObject;
            if (shipArchetype!.Cockpit.Value.Length == 0)
            {
                GameLog.Warning("ship has no cockpit definition");
                GamePaths.GetFileSystemPath(ref file, "cockpits\\cockpit.ini", null);
            }
            else
            {
                GamePaths.GetFileSystemPath(ref file, shipArchetype.Cockpit.Value, null);
            }
            FirstPerson.Load(file);
            ThirdPerson.Load(file);
            Turret.Load(file);
            RearView.Load(file);

            Hud.Load();
            ShipDocking = false;
            LoadingProgress.Refresh();
            SwitchCamera(null, false);
            HudCamera.ShakeAngle = 0.0f;
            LoadingProgress.Refresh();
            LoadCameras();
            LoadingProgress.Refresh();
            ScreenFade.FadeIn(true);
            ShipLostMessageShown = false;

            int[] events = new int[] { UserCommand.NextObject, UserCommand.PreviousObject, UserCommand.Cancel, UserCommand.CockpitCameraMode,
                UserCommand.RearViewCameraModeOff, UserCommand.RearViewCameraMode, UserCommand.AutoTurret };
            foreach (int @event in events)
            {
                ((Event.IHandler)this).Add(@event);
            }
            LoadingProgress.Refresh();
            NeuroNetArrivalText.ShowSystemDelayed();

            LaunchHold = true;
            if (Hud.HasInterfaceState(InterfaceState.Cockpit))
            {
                LastInsideView = (int)InsideView.FirstPerson;
            }
            if (Camera == null)
            {
                SetCamera("player", null);
            }

            LoginManager.WaitForAnswer(ref Space.ShipLaunched, LoginManager.AnswerNoticeTime, LoginManager.AnswerTimeout);
            if (!Space.ShipLaunched)
            {
                if (GameMode.IsSinglePlayer())
                {
                    ClientMain.ReturnToIntro = true;
                }
                else
                {
                    ClientMain.ServerConnectionLost = true;
                }
            }
            State = GameState.None;
            if (!GameMode.IsSinglePlayer())
            {
                Chat.ShowMessageWindow(true);
            }
            LoadingProgress.Refresh();
            return true;
        }

        public override void Leave()
        {
            KeyMap.DeactivateMap("IDR_SPACE");
            ((Event.IHandler)this).RemoveAll();
            ArchetypeCache.Instance.Release();
            CharacterScripts.ResetScripts();
            SwitchCamera(null, false);
            FirstPerson.ReleaseCockpit();
            Hud.Unload();
            LaunchHold = false;
            ScriptCameraSet = false;
            ShipDocking = false;
            WindowManager.NeuroNetDialogOpen = false;
            ShipDockingStarted = false;

            Ship? ship = Ship.Cast((ClientGameObject?)Player.Get());
            if (ship != null && ship.IsControlExcluded(ControlExclusion.All))
            {
                ship.SetControlExclusion(ControlExclusion.None);
            }
            Active = false;

            CurrentSystem.Unload(null);
            Mouse.SetCursor("Arrow", true);
            GameObject.ReleaseAll();
            DepthSort.Shutdown();
            ClientFuseDatabase.Shutdown();
            JumpEffect.Unload();
            StarEffects.UnloadShapes();
            GateTunnel.UnloadAll();
            EffectSystem.RemoveAll();
            GameLight.ClearTree();
            GameLight.ReleaseLights();
            LightAnimations.FreeAnimations();
            Sound.Shutdown();
            ArchetypeClient.IniSound.ReleaseClasses(SoundClasses.Space);
            NeuroNet.Destroy();
        }

        public override int Update(float delta)
        {
            if (Camera == null)
            {
                return GameState.Intro;
            }

            if (!FrameTiming.IsGameSuspended())
            {
                State = GameState.None;
                ObjectDatabase.Update(delta);
                AnimationDatabase.Update(delta);
                PhysicsSystem.Update(CurrentSystem.GetId(), delta);
                ObjectDatabase.MoveBeams(delta);
                CollisionPass.Update();
                TradeLane.UpdateAll(delta);
                if (ClientConfig.IsOptionOn(ConfigOption.Lighting))
                {
                    GameLight.UpdateLights(delta);
                    GameLight.BuildTree();
                }
                UpdateDocking();
                if (Camera != null)
                {
                    Camera.Update(delta);
                }
                CurrentSystem.Update(delta);
                ModelLibraryRegister.Update(delta);
            }

            Sound.SetViewMode(Camera!.GetSoundViewMode());
            Sound.UpdateAll(Camera, delta);

            bool drawn = DisplayManager.BeginScene();
            if (drawn)
            {
                WireControls.Begin();
                ButtonIcons.Load();
                Hud.UpdateMouseSteering();
                HudTargetableObjects.HideIndicatorsInLetterbox();
                if (Camera != null)
                {
                    Camera.Setup();
                    Camera.Render(SceneParts.All);
                }
                WireControls.Flush();
                ButtonIcons.Flush();
                Font.Flush();
                WindowManager.Draw();
                if (delta > 0.0f && !FrameTiming.IsSuspended())
                {
                    ScreenFade.Update(delta);
                    ScreenFade.Draw(Camera);
                }
                DisplayManager.EndScene();
            }

            ObjectDatabase.RemoveGone();
            if (!FrameTiming.IsGameSuspended())
            {
                ObjectDatabase.UpdateRemote(delta);
            }
            CarryOutPending();

            if (Player.Get() != null)
            {
                Liberty.Client.Screens.Player.SetPosition(Player.Get()!.GetPosition());
                Liberty.Client.Screens.Player.SetOrientation(Player.Get()!.GetOrientation());
            }

            if (Camera != null && Camera.IsFinished())
            {
                if (Player.Get() == null)
                {
                    if (!ShipLostMessageShown)
                    {
                        NeuroNetExit.ShowShipLostMessage();
                        ShipLostMessageShown = true;
                    }
                }
                else
                {
                    SetCamera("player", Player.Get());
                    ScriptCameraSet = false;
                }
            }

            if (drawn)
            {
                DisplayManager.SwapBuffers();
            }
            LoadingScreen.Start();
            return State;
        }

        public void UpdateDocking()
        {
            if (LaunchHold)
            {
                Ship? ship = Ship.Cast((ClientGameObject?)Player.Get());
                if (ship != null && !ship.IsControlExcluded(ControlExclusion.Player))
                {
                    LaunchHold = false;
                    if (!ScriptCameraSet)
                    {
                        SetCamera("player", null);
                    }
                }
            }
            else if (!ShipDocking)
            {
                SpaceObject? watched = Camera!.Target.Get();
                Ship? ship = Ship.Cast((ClientGameObject?)Player.Get());
                if (ship != null && watched == Player.Get())
                {
                    SpaceObject? port = null;
                    int index = -1;
                    BehaviorManager? behavior = ship.GetBehaviorInterface();
                    ShipDocking = behavior != null && behavior.GetDockingPort(ref port, ref index);
                    if (ShipDocking)
                    {
                        ClientMain.Server!.RequestInvincibility(ship.Id, true, InvincibilityReason.Docking, Liberty.Client.Screens.Player.ClientId);
                        ObjectType type = ObjectType.None;
                        if (port != null)
                        {
                            port.QueryObjectType(ref type);
                        }
                        if ((type & (ObjectType.DockingRing | ObjectType.Station)) != 0)
                        {
                            Transform view = Transform.Identity;
                            if (ClientShip.GetDockCamera((ClientGameObject?)port, (uint)index, ref view))
                            {
                                Space.SetDockingCamera(view);
                            }
                        }
                        Space.ReleaseStatusKeys();
                        if (!Letterbox.IsOn())
                        {
                            Letterbox.Set(1.0f, 3.0f);
                            Mouse.SetEnabled(false);
                        }
                        ship.SetControlExclusion(ControlExclusion.Player);
                    }
                }
            }

            if (ShipDocking)
            {
                ClientShip? ship = (ClientShip?)(ClientGameObject?)Player.Get();
                if (ship != null)
                {
                    if (ShipDockingStarted)
                    {
                        if (ship.JumpState == 0)
                        {
                            ShipDockingStarted = false;
                            ShipDocking = false;
                        }
                    }
                    else if (ship.JumpState != 0)
                    {
                        ShipDockingStarted = true;
                    }
                }
            }
        }

        public void CreatePlayerShip()
        {
            ClientShip ship = new ClientShip();
            Archetype.Ship? archetype = Archetype.GetShip(Liberty.Client.Screens.Player.GetShipArchetype());
            archetype!.Load();
            ship.MakeCommonObject(archetype);
            archetype.Release();
            Ship? commonShip = Ship.Cast(ship);

            Ship.CreateParameters parameters = new();
            parameters.Id = Liberty.Client.Screens.Player.ShipId;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.OwnerPlayer = Liberty.Client.Screens.Player.ClientId;
            parameters.Vibe = Liberty.Client.Screens.Player.GetReputation();
            parameters.Costume = Liberty.Client.Screens.Player.GetCommCostume();
            parameters.VoiceId = Liberty.Client.Screens.Player.GetVoice();
            parameters.HitPoints = Liberty.Client.Screens.Player.GetHullStatus() * archetype.HitPoints;
            parameters.Equipment.CopyFrom(new EquipmentItemVector(Liberty.Client.Screens.Player.GetEquipment()!));
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(Liberty.Client.Screens.Player.GetCollisionGroups()!);
            uint rank = 0;
            Reputation.Vibe.GetRank(Liberty.Client.Screens.Player.GetReputation(), ref rank);
            parameters.Rank = rank;
            commonShip!.Initialize(parameters);

            commonShip.GetArchetype()!.ClientObject!.Load();
            ArchetypeClient.LoadEquipment(parameters.Equipment);
            MaterialHookups.HookUpInstance(ship.GetIndex());
            ship.OnCreated();

            ObjectDatabase.Add(ship, true);
            if (!GameMode.IsSinglePlayer())
            {
                commonShip.EnableCollisions(true);
            }

            PlayerShipId = Liberty.Client.Screens.Player.ShipId;
            Player.CopyFrom(ship);
            Space.ShipLaunched = false;
            ClientMain.Server!.PlayerLaunch(Liberty.Client.Screens.Player.ShipId, Liberty.Client.Screens.Player.ClientId);
        }
    }

    internal static SpaceEnvironment? s_environment;

    internal static SpaceEnvironment Instance()
    {
        s_environment ??= new SpaceEnvironment();
        return s_environment;
    }
}
