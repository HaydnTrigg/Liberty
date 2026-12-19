using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Files;
using Liberty.Game.Common.Ai;
using Liberty.Platform.Interop;
using Liberty.Files.Ini;

namespace Liberty.Client.Flight;

public static class Space
{
    public static ClientGameObject? GetPlayer() => (ClientGameObject?)Instance().Player.Get();

    public static ClientId GetClientId() => Player.ClientId;

    public static bool IsPlayerShip(ObjectId id) => id.IsValid && Instance().PlayerShipId == id;

    public static void Landed(BaseId @base)
    {
        Player.SetBase(@base);
        Player.Location = RoomId.None;
        Instance().State = GameState.RefreshBase;
    }

    public static void StartDeathView()
    {
        SpaceEnvironment space = Instance();

        if (ObjectDatabase.Instance.GetSpatial(ObjectTypeSet.Solars) is { } spatial)
        {
            SpatialPartition<SpaceObject>.QueryResult found = new SpatialPartition<SpaceObject>.QueryResult();
            if (spatial.Query(new Geometry.Sphere(space.RequiredCamera.Position, DeathNearRange), found) > 0)
            {
                ReleaseStatusKeys();
                space._death.MaxSpeed = 100.0f;
            }
            else
            {
                if (HudStatus.Required.RearView)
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

        ref readonly Transform view = ref ((EngineCamera)Require(EngineCamera.Current)).Transform;
        space._death.SetTransform(view);
        space._death.Rotation = view.Orientation;
        space._death.Place = view.Translation;
        space._death.TimeLeft = space._death.Duration;
        space._death.DriftFactor = 1.0f;

        EquippedObject? ship = EquippedObject.Cast((ClientGameObject?)space.Player.Get());
        if (ship != null && !(ship.ControlExclusion.Behavior || ship.ControlExclusion.Scripted))
        {
            ship.ControlExclusion = ExcludeDeath;
        }
        space.SetCamera("death", space.Player.Get());
    }

    public static void SetPendingSystem(SystemId system) => Instance().PendingSystem = system;

    public static void EndDocking()
    {
        Instance().ShipDocking = false;
        Instance().ShipDockingStarted = false;
    }

    public static void SetPendingBase(BaseId @base) => Instance().PendingBase = @base;

    public static bool IsLoading() => Instance().Loading;

    public static GameEnvironment GetEnvironment() => Instance();

    public static IRenderCamera? GetFirstPersonCamera() => Instance().FirstPerson;

    public static IRenderCamera? GetThirdPersonCamera() => Instance().ThirdPerson;

    public static IRenderCamera? GetTurretCamera() => Instance().Turret;

    public static bool IsInside() => EngineCamera.Current == Instance().FirstPerson;

    public static bool IsDockingView() => EngineCamera.Current == Instance().Docking;

    public static void SetView(string name)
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

    public static bool IsScriptCameraSet() => Instance().ScriptCameraSet;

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
            Log.Error("static docking camera must be the active camera before setting the fade out timer");
        }
        space.Docking.FadeOut(time);
    }

    public static void SetCameraCut()
    {
        SpaceEnvironment space = Instance();
        space.Camera?.Cut = true;
    }

    public static void ReleaseStatusKeys()
    {
        HudStatus status = HudStatus.Required;
        if (status.RearView)
        {
            KeyMap.SendEvent(UserCommand.RearViewCameraModeOff, false);
        }
        if (status.TurretView)
        {
            KeyMap.SendEvent(UserCommand.AutoTurret, false);
        }
    }

    public static bool HandleKeyCommand(ShipKeyCommand command)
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
        FirstPerson,
        ThirdPerson,
    }

    internal static readonly ControlExclusion ExcludeDeath = new() { Behavior = true, Scripted = true };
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

        private void Destruct() => Flag = false;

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
                Velocity = RequiredTarget.GetVelocity();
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

        public override bool IsFinished() => TimeLeft == 0.0f;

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
        public override GameEnvironmentKind GetKind() => GameEnvironmentKind.Space;

        internal GameCamera RequiredCamera => Camera ?? throw new InvalidOperationException("There is no view.");

        private SpaceObject RequiredPlayer => Player.Get() ?? throw new InvalidOperationException("There is no player's ship.");

        public override void Init()
        {
        }

        public bool Active;
        public bool ShipLostMessageShown;
        public bool Loading;
        public readonly FirstPersonCamera FirstPerson = new();
        public readonly ThirdPersonCamera ThirdPerson = new();
        public readonly TurretCamera Turret = new();
        public readonly RearViewCamera RearView = new();
        internal readonly DeathCamera _death = new();
        public readonly ScriptCamera Script = new();
        public readonly StaticCamera StaticCamera = new();
        public readonly StaticDockingCamera Docking = new();
        public GameCamera? Camera;
        public InsideView LastInsideView;
        public bool ScriptCameraSet;
        public bool LaunchHold;
        public bool ShipDocking;
        public bool ShipDockingStarted;
        public readonly Watcher<SpaceObject> Player = new();
        public ObjectId PlayerShipId;
        public GameState State;
        public SystemId PendingSystem;
        public BaseId PendingBase;

        public SpaceEnvironment() => LastInsideView = InsideView.ThirdPerson;

        public void LoadCameras()
        {
            string? file = DataFolder.FullPath("cameras.ini");
            IniReader ini = new();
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
                    Log.Warning($"Unknown camera type? ({ini.Header})");
                    continue;
                }

                while (ini.ReadValue())
                {
                    string? name = ini.Name;
                    string? value = ini.Value;
                    if (!view.SetParameter(name, value))
                    {
                        Log.Warning($"[{ini.Header}] unknown property '{name} = {value}'");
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
                EngineCamera.Current = null;
            }

            if (next != null)
            {
                User32.GetClientRect(ClientMain.MainWindow, out Rect client);
                ViewPane pane = new();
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
            EngineCamera.Current = next;

            Vector currentDirection = next != null ? next.Orientation.GetK() : Transform.Identity.Orientation.GetK();
            if ((Vector.Dot(lastDirection, currentDirection) < CutCosine || hadNoCamera) && Camera != null)
            {
                Camera.Cut = true;
            }
        }

        public void SetCamera(string name, SpaceObject? @object)
        {
            bool scripted = false;
            string view = name;
            GameCamera? next = null;
            if (string.CompareOrdinal(view, "player") == 0)
            {
                Space.ReleaseStatusKeys();
                switch (LastInsideView)
                {
                    case InsideView.ThirdPerson:
                        next = ThirdPerson;
                        break;
                    case InsideView.FirstPerson:
                        next = FirstPerson;
                        break;
                }
                Mouse.SetCursor("Cross", true);
                Mouse.IsEnabled = true;
            }
            else if (string.CompareOrdinal(view, "first_person") == 0)
            {
                Space.ReleaseStatusKeys();
                next = FirstPerson;
                LastInsideView = InsideView.FirstPerson;
                Mouse.SetCursor("Cross", true);
                Mouse.IsEnabled = true;
            }
            else if (string.CompareOrdinal(view, "third_person") == 0)
            {
                Space.ReleaseStatusKeys();
                next = ThirdPerson;
                LastInsideView = InsideView.ThirdPerson;
                Mouse.SetCursor("Cross", true);
                Mouse.IsEnabled = true;
            }
            else if (string.CompareOrdinal(view, "turret") == 0)
            {
                next = Turret;
                Mouse.SetCursor("Cross", true);
                Mouse.IsEnabled = true;
            }
            else if (string.CompareOrdinal(view, "rearview") == 0)
            {
                next = RearView;
                Mouse.SetCursor("Cross", true);
                Mouse.IsEnabled = true;
            }
            else if (string.CompareOrdinal(view, "death") == 0)
            {
                next = _death;
                Mouse.IsEnabled = false;
            }
            else if (string.CompareOrdinal(view, "script") == 0)
            {
                scripted = true;
                next = Script;
                Mouse.IsEnabled = false;
            }
            else if (string.CompareOrdinal(view, "static") == 0)
            {
                next = StaticCamera;
                Mouse.IsEnabled = false;
            }
            else if (string.CompareOrdinal(view, "docking") == 0)
            {
                next = Docking;
                Mouse.IsEnabled = false;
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

        public bool KeyCommand(ShipKeyCommand command)
        {
            if (Camera != null)
            {
                if (command.Event == UserCommand.None)
                {
                    return true;
                }
                if (Camera.HandleKeyEvent(new ReadOnlySpan<UserCommand>(ref command.Event)))
                {
                    return true;
                }
            }
            if (command.Event < UserCommand.Cancel)
            {
                return false;
            }

            if (Camera != null)
            {
                ClientGameObject? @object = (ClientGameObject?)Camera.Target.Get();
                if (@object != null && @object.Kind == ObjectKind.Ship)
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
                ViewPane pane = new();
                pane.Left = 0;
                pane.Top = 0;
                pane.Right = (int)(width - 1);
                pane.Bottom = (int)(height - 1);
                Camera.SetViewPane(pane);
            }
        }

        public virtual bool Handle(UserCommand @event)
        {
            HudStatus status;
            switch (@event)
            {
                case UserCommand.CockpitCameraMode:
                    if (NeuroNet.IsUnavailable())
                    {
                        break;
                    }
                    if (LastInsideView == InsideView.FirstPerson)
                    {
                        LastInsideView = InsideView.ThirdPerson;
                        Space.SetView("third_person");
                        Hud.UpdateInterfaceState(Hud.InterfaceState & ~InterfaceState.Cockpit);
                    }
                    else if (LastInsideView == InsideView.ThirdPerson)
                    {
                        LastInsideView = InsideView.FirstPerson;
                        Space.SetView("first_person");
                        Hud.UpdateInterfaceState(Hud.InterfaceState | InterfaceState.Cockpit);
                    }
                    return true;

                case UserCommand.AutoTurret:
                    if (NeuroNet.IsUnavailable())
                    {
                        break;
                    }
                    status = HudStatus.Required;
                    status.TurretView = !status.TurretView;
                    if (status.TurretView)
                    {
                        BehaviorManager.GetOrCreate(Player.Get())?.ResetCurrentBehaviorDirection();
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
                    if (NeuroNet.IsUnavailable() && !HudStatus.Required.RearView)
                    {
                        break;
                    }
                    status = HudStatus.Required;
                    status.RearView = KeyMap.State.Down;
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
                    status = HudStatus.Required;
                    status.RearView = false;
                    if (Camera == RearView)
                    {
                        Space.SetView(status.TurretView ? "turret" : "player");
                    }
                    status.ShowModeTexts();
                    return true;

                case UserCommand.Cancel:
                    if (GameMode.IsSinglePlayer() && ShipDocking)
                    {
                        if (Ship.Cast((ClientGameObject?)Player.Get()) is not { } ship)
                        {
                            break;
                        }
                        if (ship.GetBehaviorInterface() is not { } behavior)
                        {
                            break;
                        }
                        SpaceObject? port = null;
                        int index = -1;
                        behavior.GetDockingPort(ref port, ref index);
                        if (port != null)
                        {
                            BaseId target = BaseId.None;
                            port.GetDockTarget(ref target);
                            if (target != BaseId.None)
                            {
                                ClientMain.Server.Dock(target, Liberty.Client.Screens.Player.ClientId);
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
            if (PendingSystem != SystemId.None)
            {
                GameObject ship = RequiredPlayer.RequireCommonObject<GameObject>();
                LoadingProgress.Refresh();
                PhysicsSystem.CreateParameters parameters = new();
                parameters.Mass = ship.GetMass();
                parameters.HasInertia = true;
                parameters.MomentOfInertia = ship.GetMomentOfInertia();
                parameters.CollisionState = PhysicsSystem.GetCollisionState(ship);
                PhysicsSystem.GetDamping(ship, ref parameters.LinearDamping, ref parameters.AngularDamping);
                parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(ship);
                ship.UnmakePhysical();
                CurrentSystem.Unload((ClientGameObject?)Player.Get());
                Liberty.Client.Screens.Player.SetSystem(PendingSystem);
                CurrentSystem.Load(PendingSystem);
                parameters.System = PendingSystem;
                ship.RemakePhysical(parameters, 0.0f);
                ClientMain.Server.SystemSwitchOutComplete(PlayerShipId, Liberty.Client.Screens.Player.ClientId);
                PendingSystem = SystemId.None;
            }
            else if (PendingBase != BaseId.None)
            {
                Liberty.Client.Screens.Player.SetBase(PendingBase);
                Liberty.Client.Screens.Player.Location = RoomId.None;
                State = GameState.Base;
                PendingBase = BaseId.None;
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

            ClientMain.Server.RequestCreateShip(Liberty.Client.Screens.Player.ClientId);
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

            string path = DataFolder.Path("fx\\lightanim.ini");
            LightAnimations.LoadAnimations(path);
            ClientFuseDatabase.Load();
            path = DataFolder.Path(ClientConfig.Current.GateTunnels);
            GateTunnel.LoadAll(path);
            ArchetypeClient.IniSound.LoadPersistent(SoundPersistence.Space);
            LoadingProgress.Refresh();

            CurrentSystem.Load(Liberty.Client.Screens.Player.System);
            LoadingProgress.Refresh();
            CreatePlayerShip();
            LoadingProgress.Refresh();
            ClientMain.Server.Update();
            LoadingProgress.Refresh();

            string file = "";
            ArchetypeClient.Ship shipArchetype = ((ClientShip)RequiredPlayer).CommonShip().ShipArchetype().RequireClientObject<ArchetypeClient.Ship>();
            if (shipArchetype.Cockpit.Value.Length == 0)
            {
                Log.Warning("ship has no cockpit definition");
                file = DataFolder.Path("cockpits\\cockpit.ini");
            }
            else
            {
                file = DataFolder.Path(shipArchetype.Cockpit.Value);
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

            UserCommand[] events = new UserCommand[] { UserCommand.NextObject, UserCommand.PreviousObject, UserCommand.Cancel, UserCommand.CockpitCameraMode,
                UserCommand.RearViewCameraModeOff, UserCommand.RearViewCameraMode, UserCommand.AutoTurret };
            foreach (UserCommand @event in events)
            {
                ((Event.IHandler)this).Add(@event);
            }
            LoadingProgress.Refresh();
            NeuroNetArrivalText.ShowSystemDelayed();

            LaunchHold = true;
            if (Hud.InterfaceState.HasFlag(InterfaceState.Cockpit))
            {
                LastInsideView = InsideView.FirstPerson;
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
            if (ship != null && ship.ControlExclusion.Any)
            {
                ship.ControlExclusion = ControlExclusion.None;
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
            ArchetypeClient.IniSound.ReleasePersistent(SoundPersistence.Space);
            NeuroNet.Destroy();
        }

        public override GameState Update(float delta)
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
                DockAssist.Update(delta);
                TradeLane.UpdateAll(delta);
                if (ClientConfig.IsOptionOn(ConfigOption.Lighting))
                {
                    GameLight.UpdateLights(delta);
                    GameLight.BuildTree();
                }
                UpdateDocking();
                Camera?.Update(delta);
                CurrentSystem.Update(delta);
                ModelLibraryRegister.Update(delta);
            }

            Sound.SetViewMode(RequiredCamera.GetSoundViewMode());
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
                    Camera.Render();
                }
                WireControls.Flush();
                ButtonIcons.Flush();
                Font.Flush();
                WindowManager.Draw();
                if (delta > 0.0f && !FrameTiming.IsSuspended())
                {
                    ScreenFade.Update((float)FrameTiming.GetDelta());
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
                Liberty.Client.Screens.Player.SetPosition(RequiredPlayer.GetPosition());
                Liberty.Client.Screens.Player.SetOrientation(RequiredPlayer.GetOrientation());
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
                if (ship != null && !ship.ControlExclusion.Player)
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
                SpaceObject? watched = RequiredCamera.Target.Get();
                Ship? ship = Ship.Cast((ClientGameObject?)Player.Get());
                if (ship != null && watched == Player.Get())
                {
                    SpaceObject? port = null;
                    int index = -1;
                    BehaviorManager? behavior = ship.GetBehaviorInterface();
                    ShipDocking = behavior != null && behavior.GetDockingPort(ref port, ref index);
                    if (ShipDocking)
                    {
                        ClientMain.Server.RequestInvincibility(ship.Id, true, InvincibilityReason.Docking, Liberty.Client.Screens.Player.ClientId);
                        ObjectType type = ObjectType.None;
                        port?.QueryObjectType(ref type);
                        if (port != null && type is ObjectType.DockingRing or ObjectType.Station)
                        {
                            Transform view = Transform.Identity;
                            if (ClientShip.GetDockCamera((ClientGameObject)port, (uint)index, ref view))
                            {
                                Space.SetDockingCamera(view);
                            }
                        }
                        Space.ReleaseStatusKeys();
                        if (!Letterbox.IsOn())
                        {
                            Letterbox.Set(1.0f, 3.0f);
                            Mouse.IsEnabled = false;
                        }
                        ship.ControlExclusion = new ControlExclusion { Player = true };
                    }
                }
            }

            if (ShipDocking)
            {
                if ((ClientShip?)(ClientGameObject?)Player.Get() is { } ship)
                {
                    if (ShipDockingStarted)
                    {
                        if (ship.JumpState == JumpState.None)
                        {
                            ShipDockingStarted = false;
                            ShipDocking = false;
                        }
                    }
                    else if (ship.JumpState != JumpState.None)
                    {
                        ShipDockingStarted = true;
                    }
                }
            }
        }

        public void CreatePlayerShip()
        {
            ClientShip ship = new ClientShip();
            Archetype.Ship archetype = Archetype.RequireShip(Liberty.Client.Screens.Player.ShipArchetype);
            archetype.Load();
            ship.MakeCommonObject(archetype);
            archetype.Release();
            Ship commonShip = ship.CommonShip();

            Ship.CreateParameters parameters = new();
            parameters.Id = Liberty.Client.Screens.Player.ShipId;
            parameters.ObjectDatabase = ObjectDatabase.Instance;
            parameters.OwnerPlayer = Liberty.Client.Screens.Player.ClientId;
            parameters.Vibe = Liberty.Client.Screens.Player.Reputation;
            parameters.Costume = Liberty.Client.Screens.Player.GetCommCostume();
            parameters.VoiceId = Liberty.Client.Screens.Player.Voice;
            parameters.HitPoints = Liberty.Client.Screens.Player.HullStatus * archetype.HitPoints;
            parameters.Equipment.CopyFrom(new EquipmentItemVector(Liberty.Client.Screens.Player.Equipment));
            parameters.CollisionGroups.Clear();
            parameters.CollisionGroups.AddRange(Liberty.Client.Screens.Player.CollisionGroups);
            uint rank = 0;
            Reputation.Vibe.GetRank(Liberty.Client.Screens.Player.Reputation, ref rank);
            parameters.Rank = rank;
            commonShip.Initialize(parameters);

            commonShip.ShipArchetype().RequireClientObject<ArchetypeClient.Ship>().Load();
            ArchetypeClient.LoadEquipment(parameters.Equipment);
            MaterialHookups.HookUpInstance(ship.GetInstance());
            ship.OnCreated();

            ObjectDatabase.Add(ship);
            ship.Remote = new();
            if (!GameMode.IsSinglePlayer())
            {
                commonShip.EnableCollisions(true);
            }

            PlayerShipId = Liberty.Client.Screens.Player.ShipId;
            Player.CopyFrom(ship);
            Space.ShipLaunched = false;
            ClientMain.Server.PlayerLaunch(Liberty.Client.Screens.Player.ShipId, Liberty.Client.Screens.Player.ClientId);
        }
    }

    internal static SpaceEnvironment? s_environment;

    internal static SpaceEnvironment Instance()
    {
        s_environment ??= new SpaceEnvironment();
        return s_environment;
    }
}
