using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;
using Liberty.Game.Common.Notifications;
using Liberty.Game.Server.Space;

namespace Liberty.Client.Flight;

public class ClientShip : ClientEquippedObject
{
    public static ClientShip? Cast(ClientGameObject gameObject)
    {
        return gameObject.Kind == ObjectKind.Ship ? (ClientShip)gameObject : null;
    }

    public float SecondsUntilBaysClose;
    public int OpenBays;
    public IRequestCallback? RequestCallback;
    public ThrusterSound? ThrusterSound;
    public EffectInstance AtmosphereBurnEffect = new();
    public Archetype.Root? PilotArchetype;
    public ObjectHandle Pilot = new();
    public Transform PilotTransform = Transform.Identity;
    public ArchetypeClient.SoundArchetype? FireFailedSoundArchetype;
    public Sound.Source? FireFailedSource;
    public float FireFailedTimer;
    public bool HullBreachWarned;
    public JumpState JumpState;
    public bool ArrivalPointSet;
    public ShipLaneState LaneState = new();
    public JumpEffect? JumpEffect;
    public bool HullHit;
    public bool ShieldHit;
    public bool TradeRequested;
    public bool Landing;

    public Ship? GetCommonShip()
    {
        return Ship.Cast(this);
    }

    public Archetype.Ship? GetShipArchetype()
    {
        return CommonShip().ShipArchetype();
    }

    public ClientShip() : base(ObjectKind.Ship)
    {
        SecondsUntilBaysClose = 0.0f;
        OpenBays = 0;
        RequestCallback = null;
        ThrusterSound = null;
        PilotArchetype = null;
        FireFailedSoundArchetype = null;
        FireFailedSource = null;
        FireFailedTimer = 0.0f;
        HullBreachWarned = false;
        ArrivalPointSet = false;
        JumpEffect = null;
        HullHit = false;
        ShieldHit = false;
        TradeRequested = false;
        Landing = false;

        JumpState = JumpState.None;
        ZoneTimer = GameRandom.NextSingle();
    }

    protected override void Destruct()
    {
        Pilot.Unload();
        if (PilotArchetype != null)
        {
            PilotArchetype.Release();
            PilotArchetype = null;
        }
        if (FireFailedSoundArchetype != null)
        {
            FireFailedSoundArchetype.Release();
        }
        if (FireFailedSource != null)
        {
            FireFailedSource.Stop();
            FireFailedSource.Release();
            FireFailedSource = null;
        }
        if (ThrusterSound != null)
        {
            ThrusterSound.Stop();
            ThrusterSound.Release();
            ThrusterSound = null;
        }
        JumpEffect?.Delete();
        JumpEffect = null;

        if (Link.CommonObject != null)
        {
            if (!GameMode.IsSinglePlayer() || OwnerPlayer() == Space.GetClientId())
            {
                CommonShip().Disconnect(ObjectDatabase.Instance);
            }
            CommonShip().Disconnect();
        }

        LaneState.Delete();
        Pilot.Delete();
        AtmosphereBurnEffect.Delete();
        base.Destruct();
    }

    internal JumpEffect RequiredJumpEffect => JumpEffect ?? throw new InvalidOperationException("The ship has no jump effect.");

    public void JumpOut(ClientGameObject? gate)
    {
        JumpEffect?.Delete();
        JumpEffect = new JumpEffect(this, (ClientSolar?)gate);

        ObjectType type = ObjectType.None;
        if (gate != null)
        {
            gate.QueryObjectType(ref type);
        }
        SetJumpState(JumpState.JumpOut);
        Actions.Add(new JumpOutAction(this, JumpEffect.GetJumpOutTime(), type));
    }

    public void ArriveThroughGate(in Vector position, in Matrix3 orientation)
    {
        ArrivalPointSet = true;
        if (this == Space.GetPlayer())
        {
            RequiredJumpEffect.ArrivalPosition = position;
            RequiredJumpEffect.ArrivalOrientation = orientation;
            Space.SetCameraCut();
            return;
        }

        JumpEffect?.Delete();
        JumpEffect = new JumpEffect(this);
        JumpEffect.ArrivalPosition = position;
        JumpEffect.ArrivalOrientation = orientation;
        SetJumpState(JumpState.JumpIn);
    }

    public void LeaveThrough(ClientGameObject gate)
    {
        SystemId system = ((Solar)gate.RequiredCommonObject).GetDestinationSystem();
        Space.SetPendingSystem(system);
    }

    public void ArriveFromAirlock(in Vector position, in Matrix3 orientation)
    {
        CommonShip().AirlockIn(position, orientation);
    }

    public void SetJumpState(JumpState state)
    {
        switch (state)
        {
            case JumpState.None:
                JumpEffect?.Delete();
                JumpEffect = null;
                if (JumpState == JumpState.Done && this == Space.GetPlayer())
                {
                    CommonShip().SetControlExclusion(ControlExclusion.None);
                    WindowManager.NeuroNetDialogOpen = false;
                }
                break;

            case JumpState.JumpOut:
                if (JumpEffect != null)
                {
                    JumpEffect.JumpOut();
                }
                if (this == Space.GetPlayer())
                {
                    Space.SetView("player");
                    Ship commonShip = CommonShip();
                    if (commonShip.ControlExclusion.Any)
                    {
                        commonShip.SetControlExclusion(ControlExclusion.None);
                    }
                    commonShip.SetControlExclusion(ControlExclusion.All);
                    WindowManager.NeuroNetDialogOpen = true;
                }
                CommonShip().SetTarget(null);
                break;

            case JumpState.OutTunnel:
            {
                if (JumpEffect != null)
                {
                    JumpEffect.TunnelOut();
                }
                ObjectAction? action = Actions.Find("JumpOut");
                if (action != null)
                {
                    Actions.Remove(action);
                }
                if (this != Space.GetPlayer())
                {
                    SetVanished(true);
                    if (GameMode.IsSinglePlayer())
                    {
                        Ship commonShip = CommonShip();
                        commonShip.LaunchClear = true;
                        commonShip.AddReference();
                        if (commonShip.Release() != 1)
                        {
                            commonShip.SetOwnerPlayer(ClientId.None);
                            commonShip.SetControlExclusion(ControlExclusion.None);
                        }
                    }
                }
                break;
            }

            case JumpState.InTunnel:
                if (JumpEffect != null)
                {
                    Space.SetPendingSystem(JumpEffect.DestinationSystem);
                }
                break;

            case JumpState.JumpIn:
                if (JumpEffect != null)
                {
                    if (GetId() == Player.ShipId)
                    {
                        CommonShip().JumpIn(this, JumpEffect.ArrivalPosition, JumpEffect.ArrivalOrientation,
                            JumpEffect.JumpInTime);
                        JumpEffect.TunnelIn();
                    }
                    else
                    {
                        CommonShip().BeamObject(JumpEffect.ArrivalPosition, JumpEffect.ArrivalOrientation, false);
                    }
                }
                CommonShip().SetTarget(null);
                ArrivalPointSet = false;
                break;

            case JumpState.Done:
                RequiredJumpEffect.JumpDone();
                if (GetId() == Player.ShipId)
                {
                    NeuroNetArrivalText.ShowSystem();
                }
                break;

            default:
                GameLog.Warning("invalid jump state set in ship");
                break;
        }

        if (JumpEffect != null)
        {
            JumpEffect.TimeInState = 0.0f;
        }
        JumpState = state;
    }

    public void Land(ClientGameObject? target, BaseId @base)
    {
        Landing = true;
        if (target != null)
        {
            Actions.Add(new LandAction(this, (Solar)target.RequiredCommonObject));
            SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));
            if (this == Space.GetPlayer())
            {
                if (!Space.IsDockingView())
                {
                    Transform camera = Transform.Identity;
                    if (FindDockCamera(target, "HPDockCam", 0, ref camera))
                    {
                        Space.ReleaseStatusKeys();
                        Space.SetDockingCamera(camera);
                    }
                }
                Space.FadeOutDockingCamera(LandTime);
            }
        }
        else if (this == Space.GetPlayer())
        {
            if (@base == BaseId.None)
            {
                GameLog.Error("Cannot land: no base");
            }
            Space.SetPendingBase(@base);
            ScreenFade.SetAlpha(1.0f);
        }
        else
        {
            SetVanished(true);
        }
    }

    public void Launch(ClientGameObject? from, uint dock)
    {
        if (GetId() != Player.ShipId)
        {
            return;
        }

        ClientGameObject origin = from ?? throw new InvalidOperationException("The ship is launched from no dock.");
        CommonShip().Launch(this, (EquippedObject)origin.RequiredCommonObject, (int)dock);
        CurrentSystem.SetCollisionDelay(7.0);
        if (this == Space.GetPlayer())
        {
            Transform camera = Transform.Identity;
            bool found = FindDockCamera(origin, "HPLaunchCam", dock, ref camera) || FindDockCamera(origin, "HPDockCam", dock, ref camera);
            Space.ReleaseStatusKeys();
            if (found)
            {
                Space.SetDockingCamera(camera);
            }
            else
            {
                Space.SetView("player");
            }
        }
    }

    public void PlayJettisonSound()
    {
        if (GameConstants.CargoJettisonedSound.IsEmpty())
        {
            return;
        }
        PlayAtBay(this, ArchetypeClient.IniSound.Find(GameConstants.CargoJettisonedSound));
    }

    public void LoadPilot(in IdString name)
    {
        if (name.IsEmpty())
        {
            return;
        }

        int part = 0;
        global::Liberty.Engine.Scene.HardpointInfo seat = default;
        if (!Hierarchy.FindHardpointInParentSpace(GetIndex(), "HpPilot", ref part, ref seat))
        {
            return;
        }

        PilotArchetype = Archetype.GetSimple(new ArchetypeId(name.Id));
        if (PilotArchetype == null)
        {
            return;
        }
        PilotArchetype.Load();
        ((ArchetypeClient.Root)PilotArchetype.RequiredClientObject).Load();

        int instance = PilotArchetype.CreateInstance(null);
        if (instance == -1)
        {
            return;
        }
        Pilot.Instance = instance;

        global::Liberty.Engine.Scene.HardpointInfo connect = default;
        Hierarchy.FindHardpointInParentSpace(instance, "HpConnect", ref part, ref connect);
        PilotTransform = new Transform(seat.Orientation, seat.Point - connect.Point);
    }

    public override void OnCreated()
    {
        base.OnCreated();
        HullHit = false;
        ShieldHit = false;
        SetJumpState(JumpState.None);

        Ship commonShip = CommonShip();
        LoadPilot(((ArchetypeClient.Ship)commonShip.GetArchetype().RequiredClientObject).PilotMesh);

        if (commonShip.OwnerPlayer == Player.ClientId)
        {
            commonShip.CreateBehaviorInterface(this, StateGraphs.GetStateGraph("Player", StateGraphs.GraphType.Leader));
        }
        if (!commonShip.IsLaunching() && !commonShip.IsJumping())
        {
            commonShip.EnableCollisions(true);
        }
    }

    private static int s_disableCollideOption;
    private static bool s_disableCollideOptionRead;

    public override void Update(float delta)
    {
        if (IsVanished())
        {
            return;
        }

        Ship commonShip = CommonShip();
        if (this == Space.GetPlayer())
        {
            if (!s_disableCollideOptionRead)
            {
                s_disableCollideOption = ClientConfig.GetOption(ConfigOption.DisableCollide);
                s_disableCollideOptionRead = true;
            }
            if (s_disableCollideOption != ClientConfig.GetOption(ConfigOption.DisableCollide))
            {
                s_disableCollideOption = ClientConfig.GetOption(ConfigOption.DisableCollide);
                commonShip.EnableCollisions(s_disableCollideOption == 0);
            }
        }

        if (OwnerPlayer() == Space.GetClientId())
        {
            commonShip.Update(delta, UpdateLevel.Full);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            commonShip.Update(delta, UpdateLevel.Dumb);
        }
        base.Update(delta);

        if (SecondsUntilBaysClose != 0.0f)
        {
            SecondsUntilBaysClose -= delta;
            if (SecondsUntilBaysClose <= 0.0f)
            {
                while (OpenBays > 0)
                {
                    CommonShip().CloseBay();
                    OpenBays--;
                }
                SecondsUntilBaysClose = 0.0f;
            }
        }

        if (JumpState != JumpState.None && JumpEffect != null)
        {
            float step = delta;
            if (delta > 0.1f)
            {
                step = 0.1f;
            }
            JumpEffect.TimeInState += step;
            if (s_jumpFadeOutReady && JumpState == JumpState.OutTunnel && JumpEffect.JumpOutTunnelTime - JumpEffect.TimeInState <= JumpFadeOutTime)
            {
                s_jumpFadeOutReady = false;
                ScreenFade.FadeOutTo(new Vector(1.0f, 1.0f, 1.0f), JumpFadeOutTime);
            }

            switch (JumpState)
            {
                case JumpState.JumpOut:
                    if (JumpEffect.JumpOutTime < JumpEffect.TimeInState)
                    {
                        SetJumpState(JumpState.OutTunnel);
                    }
                    break;
                case JumpState.OutTunnel:
                    if (JumpEffect.JumpOutTunnelTime < JumpEffect.TimeInState)
                    {
                        s_jumpFadeOutReady = true;
                        SetJumpState(JumpState.InTunnel);
                        ScreenFade.FadeInFrom(new Vector(1.0f, 1.0f, 1.0f), JumpFadeInTime, true);
                    }
                    break;
                case JumpState.InTunnel:
                    if (JumpEffect.JumpInTunnelTime < JumpEffect.TimeInState && ArrivalPointSet)
                    {
                        SetJumpState(JumpState.JumpIn);
                    }
                    break;
                case JumpState.JumpIn:
                    if (JumpEffect.JumpInTime < JumpEffect.TimeInState)
                    {
                        SetJumpState(JumpState.Done);
                    }
                    break;
                case JumpState.Done:
                    if (JumpEffect.TimeInState > 1.0f)
                    {
                        SetJumpState(JumpState.None);
                    }
                    break;
            }
            if (JumpEffect != null)
            {
                JumpEffect.Update(step);
            }
        }

        bool colliding = PhysicsSystem.GetCollisionState(RequiredCommonObject);
        if (!AtmosphereBurnEffect.Alive())
        {
            if (colliding && commonShip.AtmosphereSolar != null && !Landing)
            {
                CreateEffectFactory.Basic.Create(new IdString("atmosphere_burn"), this, GetIndex(), Transform.Identity, AtmosphereBurnEffect);
                if (this == Space.GetPlayer())
                {
                    if (commonShip.AtmosphereSolar.Type == ObjectType.Sun)
                    {
                        Say(s_danger);
                        Say(s_enteringSunCorona);
                    }
                    else if (commonShip.AtmosphereSolar.Type == ObjectType.Planet)
                    {
                        Say(s_danger);
                        Say(s_enteringAtmosphere);
                    }
                }
            }
        }
        else if (!colliding || commonShip.AtmosphereSolar == null || Landing)
        {
            Effects.Remove(AtmosphereBurnEffect);
        }

        if (ThrusterSound == null && commonShip.EquipManager.FindFirst(EquipType.Thruster) != null)
        {
            ThrusterSound = new ThrusterSound(this);
        }
        if (ThrusterSound != null)
        {
            ThrusterSound.Update();
        }

        if (FireFailedTimer > 0.0f)
        {
            FireFailedTimer -= delta;
        }
    }

    public override void UpdateZone(float delta)
    {
        ZoneTimer += delta;
        if (JumpState == JumpState.OutTunnel || JumpState == JumpState.InTunnel)
        {
            Zone = null;
            ZoneImmersion = 0.0f;
            return;
        }

        float interval = 1.0f;
        if (this == Space.GetPlayer())
        {
            if (ZoneImmersion > 0.0f && ZoneImmersion < 1.0f)
            {
                interval = 0.1f;
            }
            else
            {
                interval = 0.5f;
            }
        }
        if (ZoneTimer > interval)
        {
            Zone = CurrentSystem.FindNebula(GetPosition(), out ZoneImmersion, Zone);
            while (ZoneTimer > interval)
            {
                ZoneTimer -= interval;
            }
        }
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case BayDoorsNotification doors:
            {
                ArchetypeClient.Ship shipArchetype = (ArchetypeClient.Ship)CommonShip().ShipArchetype().RequiredClientObject;
                IdString sound = doors.Open ? shipArchetype.BayDoorsOpenSound : shipArchetype.BayDoorsCloseSound;
                PlayAtBay(this, ArchetypeClient.IniSound.Find(sound));
                break;
            }

            case CargoDecayedNotification:
                if (this == Space.GetPlayer())
                {
                    Say(s_cargoExpired);
                }
                break;

            case EquipDecayedNotification:
                if (this == Space.GetPlayer())
                {
                    Say(s_weaponExpired);
                }
                break;

            case CollisionGroupDamagedNotification damaged:
                if (this == Space.GetPlayer() && damaged.Group.IsEngine() && damaged.Group.GetRelativeHealth() < 0.05)
                {
                    Say(s_engineCritical);
                }
                break;

            default:
                break;
        }
        base.Notify(notification);
    }

    public override bool LightFuse(ObjectId inflictor, in IdString fuse, ushort subObject, float fuseTime, float lifetime)
    {
        bool lit = base.LightFuse(inflictor, fuse, subObject, fuseTime, lifetime);
        if (lit && fuse.Id == GameConstants.DeathCommFuse.Id)
        {
            Ship commonShip = CommonShip();
            foreach (Watcher<SpaceObject> follower in commonShip.FormationFollowers)
            {
                TellDying(follower, GetId());
            }
            foreach (Watcher<SpaceObject> follower in commonShip.Followers)
            {
                TellDying(follower, GetId());
            }

            ClientGameObject? player = Space.GetPlayer();
            if (player != null && Ship.Cast(player) is { } playerShip)
            {
                SpaceObject? target = playerShip.GetTarget();
                if (target != null && target.GetId() == GetId())
                {
                    player.SetTarget(null, SubObjectIds.None, Player.ClientId);
                }
            }
        }
        return lit;
    }

    public virtual void FireFailed()
    {
        if (FireFailedTimer > 0.0f)
        {
            return;
        }

        if (FireFailedSoundArchetype == null)
        {
            FireFailedSoundArchetype = ArchetypeClient.IniSound.Find(GameConstants.FireFailedSound);
            if (FireFailedSoundArchetype != null)
            {
                FireFailedSoundArchetype.AddRef();
            }
        }
        if (FireFailedSoundArchetype != null)
        {
            if (FireFailedSource == null)
            {
                Sound.Play(FireFailedSoundArchetype, null, ref FireFailedSource, false);
            }
            else if (FireFailedSource.IsOn())
            {
                FireFailedSource.SetOffset(0);
            }
            else
            {
                FireFailedSource.PlayFrom(FireFailedSoundArchetype, 0);
            }
        }
        FireFailedTimer = GameConstants.FireFailedDelay;
    }

    public override void Explode(Vector? position)
    {
        AtmosphereBurnEffect.Stop();
        base.Explode(position);
    }

    public override void HitByObject(CollisionContact contact, ushort subObject, ClientGameObject other)
    {
        base.HitByObject(contact, subObject, other);
        if (this == Space.GetPlayer() && HudDamageIndicator.Instance != null)
        {
            HudDamageIndicator.Instance.AddCollision(contact.Position);
        }
    }

    public override void HitByMunition(CollisionContact contact, ushort subObject, ClientGameObject munition)
    {
        base.HitByMunition(contact, subObject, munition);
        if (!SubObjectIds.IsShieldId(subObject))
        {
            HullHit = true;
        }
        else
        {
            ShieldHit = true;
        }
        if (this == Space.GetPlayer() && HudDamageIndicator.Instance != null)
        {
            HudDamageIndicator.Instance.AddMunitionHit(contact.Position, munition.GetVelocity());
        }
    }

    public override void ApplyDamage(DamageList damage)
    {
        if (damage.GetCause() == DamageCause.CruiseDisruptor && this == Space.GetPlayer())
        {
            ToggleCruise(false, true, Player.ClientId);
            BehaviorManager? behavior = CommonShip().GetBehaviorInterface();
            if (behavior != null)
            {
                behavior.UpdateCurrentBehaviorCruise(false);
            }
        }

        base.ApplyDamage(damage);

        if (this == Space.GetPlayer())
        {
            if (CommonShip().GetRelativeHealth() >= HullBreachHealth)
            {
                HullBreachWarned = false;
            }
            else if (!HullBreachWarned && !damage.Destroyed)
            {
                HullBreachWarned = true;
                Say(s_hullBreachImminent);
            }
        }
        CurrentSystem.OnShipDamaged(this, damage);
    }

    public override ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        if (Space.IsInside() && Space.GetPlayer() == this)
        {
            return new ObjectLod(global::Liberty.Engine.Cameras.Visibility.Undetermined, LodLevel.NotDrawn);
        }

        if (ClientConfig.GetOption(ConfigOption.Ships) > 0 && lod.Visibility >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible &&
            lod.Level < LodLevel.BeyondRenderDistance && Pilot.IsValid())
        {
            if (CommonShip().CloakPercentage > 0.0f)
            {
                EngineAppearance.GetMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Cloak, ref appearance);
                global::Liberty.Rendering.Materials.Appearance.AppearanceValue value = default;
                GetAppearanceValue(GetIndex(), ref value);
                EngineAppearance.SetValue(Pilot.Instance, value);
            }
            SetLights(camera);
            Pilot.SetTransform(GetTransform() * PilotTransform);
            RenderHost.Renderer.RenderInstance(camera, Pilot.Instance, 1.0f, new global::Liberty.Rendering.Meshes.RenderOptions { Lod = global::Liberty.Rendering.Meshes.LodMode.Relative }, null, appearance);
        }
        List<StarEffects.Star>? stars = StarEffects.GetStars();
        if (stars != null && stars.Count != 0)
        {
            StarEffects.Star? star = stars[0];
            if (star != null)
            {
                Vector direction = GetPosition() - star.GetCenter();
                direction.Normalize();
            }
        }
        return base.Draw(camera, lod.Clone(), appearance);
    }

    public override void SetLights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!((JumpState == JumpState.OutTunnel || JumpState == JumpState.InTunnel) && this == Space.GetPlayer()))
        {
            base.SetLights(camera);
            return;
        }

        EngineLight.DisableAll();
        if (JumpEffect == null)
        {
            return;
        }
        global::Liberty.Client.Common.Rgb? ambient = JumpEffect.GetAmbient();
        if (ambient != null)
        {
            EngineLight.SetAmbient(ambient.Value);
        }
        if (JumpEffect.Tunnel != null)
        {
            Vector position = GetPosition();
            EngineLight? light = JumpEffect.Tunnel.Light;
            if (light != null)
            {
                light.SetPosition(position);
                EngineLight.UpdateAll(new global::System.Span<EngineLight?>(ref light), 1, camera, position);
            }
        }
    }

    public override void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Ship, archetype);
        CommonShip().Open(archetype);
        CommonShip().Connect(this);
    }

    public override bool FindCommonObject(ObjectId id)
    {
        Link.CommonObject = GameObject.Find(id, GameObject.Class.Ship);
        Ship.Cast(this)?.Connect(this);
        return Link.CommonObject != null;
    }

    public void FireAllForward()
    {
        Vector direction = -GetOrientation().GetK();
        direction.Normalize();
        Vector lead = default;
        if (CommonShip().GetTargetLeadFirePosition(ref lead))
        {
            direction *= (lead - GetPosition()).Magnitude();
        }
        else
        {
            direction *= 1.0e10f;
        }
        Vector target = GetPosition() + direction;
        FireWeapons(default, 0, target, Player.ClientId);
    }

    public SpaceObject? FindNearestEnemy()
    {
        SpaceObject? nearest = null;
        float nearestDistance = 1.0e9f;
        SpaceObject? nearestListed = null;
        float nearestListedDistance = 1.0e9f;

        Ship ship = CommonShip();
        ScannerEquip? scanner = (ScannerEquip?)ship.EquipManager.FindFirst(EquipType.Scanner);
        if (scanner == null)
        {
            return null;
        }

        ScanList list = scanner.ScanList;
        for (int scanIndex = 0; scanIndex < list.Count; scanIndex++)
        {
            SpaceObject? @object = list.Objects[scanIndex].Get();
            if (@object == null || !ship.IsEnemy(@object) || @object.IsDying())
            {
                continue;
            }
            bool listed = false;
            SimpleObject? simple = SimpleObject.Cast(@object.GetCommonObject());
            if (simple != null)
            {
                ClientGameObject? clientObject = ObjectDatabase.FindById(@object.GetId(), ObjectKind.Any);
                if (clientObject != null)
                {
                    listed = ((ClientSimple)clientObject).Listed;
                }
                if (!simple.Type.IsShip && !listed)
                {
                    continue;
                }
            }
            float distance = (@object.GetPosition() - GetPosition()).Magnitude();
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = @object;
            }
            if (listed && distance < nearestListedDistance)
            {
                nearestListedDistance = distance;
                nearestListed = @object;
            }
        }
        return nearestListed != null ? nearestListed : nearest;
    }

    public void TargetObject(SpaceObject? target, ushort targetSubObject)
    {
        SetTarget(target, targetSubObject, Player.ClientId);
        EquipTraverser traverser = new(EquipType.Gun);
        Equip? gun;
        while ((gun = CommonShip().EquipManager.Traverse(traverser)) != null)
        {
            base.SetGunTarget(gun.GetId(), target, targetSubObject, Player.ClientId);
        }
    }

    public void TractorObject(SpaceObject? @object)
    {
        Equip? tractor = CommonShip().EquipManager.FindFirst(EquipType.Tractor);
        if (tractor == null)
        {
            return;
        }
        if (@object != null && !tractor.IsActive())
        {
            if (Loot.Cast(@object.GetCommonObject()) != null)
            {
                TractorSingle(tractor.GetId(), @object, Player.ClientId);
            }
        }
        else
        {
            ToggleItem(tractor.GetId(), false, Player.ClientId);
        }
    }

    public void TractorAll(List<SpaceObject> objects)
    {
        Equip? tractor = CommonShip().EquipManager.FindFirst(EquipType.Tractor);
        if (tractor == null)
        {
            return;
        }
        TractorObjects(tractor.GetId(), objects, Player.ClientId);
    }

    public override bool KeyCommand(ShipKeyCommand command)
    {
        if (FrameTiming.IsGameSuspended())
        {
            return true;
        }

        ShipKeyCommand copy = command.Clone();
        PrepareKeyCommand(copy);
        if (base.KeyCommand(copy))
        {
            return true;
        }

        switch (copy.Event)
        {
            case UserCommand.FireForward:
                FireAllForward();
                break;

            case UserCommand.SetTarget:
            {
                ClientGameObject? target = ObjectDatabase.FindById(copy.Target, ObjectKind.Any);
                if (target != null)
                {
                    TargetObject(target, copy.SubTarget);
                }
                break;
            }
        }
        return true;
    }

    public void PrepareKeyCommand(ShipKeyCommand command)
    {
        Ship? commonShip = Ship.Cast(this);
        if (commonShip == null)
        {
            return;
        }

        EquipTraverser traverser = new(EquipType.Attached);
        switch (command.Event)
        {
            case UserCommand.PreviousItem:
                command.Event = UserCommand.ActivateItem;
                command.Equipment = NextLauncher(() => commonShip.EquipManager.ReverseTraverse(traverser));
                command.Mode = ActivateMode.Alone;
                break;

            case UserCommand.NextItem:
                command.Event = UserCommand.ActivateItem;
                command.Equipment = NextLauncher(() => commonShip.EquipManager.Traverse(traverser));
                command.Mode = ActivateMode.Alone;
                break;
        }
    }

    public override void SetThrottle(float throttle)
    {
        CommonShip().SetThrottle(throttle);
    }

    public override void SetAxisThrottle(in Vector throttle)
    {
        CommonShip().Steering.SetAxisThrottle(throttle);
    }

    public override void SetNudgeVector(in Vector nudge)
    {
        CommonShip().SetNudgeVector(nudge);
    }

    public override void SetStrafeDirection(StrafeDirection direction)
    {
        if (CommonShip().GetStrafeDirection() != direction)
        {
            EquipTraverser traverser = new(EquipType.Engine);
            while (CommonShip().EquipManager.Traverse(traverser) is Equip engine)
            {
                if (!engine.IsActive())
                {
                    ToggleItem(engine.GetId(), true, Space.GetClientId());
                }
            }
            CommonShip().SetStrafeDirection(direction);
        }
    }

    public override void JettisonCargo(ushort id, uint count, ClientId client)
    {
        if (client == ClientId.Local || client == Space.GetClientId())
        {
            JettisonCargoRequest packet = new();
            packet.Ship = GetId();
            packet.Slot = id;
            packet.Count = count;
            ClientMain.Server.JettisonCargo(Player.ClientId, packet);
            return;
        }

        CargoEquip? cargo = CargoEquip.Cast(CommonShip().EquipManager.FindById(id));
        if (cargo != null)
        {
            cargo.RemoveFromStack(count);
            float open = CommonShip().OpenBay();
            OpenBays++;
            SecondsUntilBaysClose += open + Ship.JettisonClearanceTime;
        }
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, ClientId client)
    {
        bool local = client == ClientId.Local || client == Space.GetClientId();
        Ship ship = CommonShip();
        if (local)
        {
            if (target != null)
            {
                KeyMap.SendEvent(UserCommand.TargetChanged, false);
            }
            if (ship.GetTarget() != target)
            {
                subObject = SubObjectIds.None;
            }
        }

        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        if (ship.GetTarget() != target || ship.GetSubTarget() != subObject)
        {
            ship.SetTarget(target);
            ship.SetSubTarget(subObject);
            if (local)
            {
                SetTargetRequest packet = new();
                packet.Ship = GetId();
                packet.Slot = SubObjectIds.None;
                packet.Target = target != null ? target.GetId() : ObjectId.None;
                packet.SubObjectId = subObject;
                ClientMain.Server.SetTarget(Player.ClientId, packet);
            }
        }
    }

    public override void ToggleCruise(bool engage, bool disrupted, ClientId client)
    {
        bool local = client == ClientId.Local || client == Space.GetClientId();
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        bool hasEngine = false;
        bool changed = false;
        EquipTraverser traverser = new(EquipType.Engine);
        while (EngineEquip.Cast(CommonShip().EquipManager.Traverse(traverser)) is EngineEquip engine)
        {
            hasEngine = true;

            if (engine.CruiseEngaged != engage)
            {
                changed = true;
                if (engage && local)
                {
                    ToggleThrusters(false, Space.GetClientId());
                }

                engine.EngageCruise(engage, disrupted);
            }
        }

        if (!hasEngine)
        {
            return;
        }

        if (changed && local)
        {
            ActivateCruiseRequest packet = new();
            packet.Ship = GetId();
            packet.Activate = engage;
            packet.Disrupted = disrupted;
            ClientMain.Server.ActivateCruise(Player.ClientId, packet);
        }
    }

    public override void ToggleThrusters(bool activate, ClientId client)
    {
        bool local = client == ClientId.Local || client == Space.GetClientId();
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        bool hasEngine = false;
        EquipTraverser traverser = new(EquipType.Engine);
        while (EngineEquip.Cast(CommonShip().EquipManager.Traverse(traverser)) is EngineEquip engine)
        {
            hasEngine = true;
            if (local && activate && engine.CruiseEngaged)
            {
                return;
            }
        }
        if (!hasEngine)
        {
            return;
        }
        if (local && activate)
        {
            traverser = new EquipTraverser(EquipType.Engine);
            while (CommonShip().EquipManager.Traverse(traverser) is Equip engine)
            {
                if (!engine.IsActive())
                {
                    ToggleItem(engine.GetId(), true, client);
                }
            }
        }

        bool changed = false;
        traverser = new EquipTraverser(EquipType.Thruster);
        Equip? thruster;
        while ((thruster = CommonShip().EquipManager.Traverse(traverser)) != null)
        {
            if (thruster.IsActive() != activate)
            {
                changed = true;
                thruster.Activate(activate);
            }
        }

        if (changed && local)
        {
            ActivateThrustersRequest packet = new();
            packet.Ship = GetId();
            packet.Activate = activate;
            ClientMain.Server.ActivateThrusters(Player.ClientId, packet);
        }
    }

    public void FormationReturned(FormationRequestResult response)
    {
        if (RequestCallback == null)
        {
            GameLog.Warning("stale request detected");
            return;
        }

        if (!RequestCallback.FormationResponse(response))
        {
            RequestCallback = null;
        }
    }

    public void DockReturned(ShipRequest type, DockHostResponse response, int port)
    {
        if (RequestCallback == null)
        {
            GameLog.Warning("stale request detected");
            return;
        }

        if (!RequestCallback.DockResponse(type, response, port))
        {
            RequestCallback = null;
        }

        if (this != Space.GetPlayer())
        {
            return;
        }

        uint line = 0;
        if (type == ShipRequest.Lane)
        {
            switch (response)
            {
                case DockHostResponse.ProceedDock:
                    line = s_dockGranted;
                    break;
                case DockHostResponse.Hostile:
                case DockHostResponse.AccessDenied:
                case DockHostResponse.DockDenied:
                case DockHostResponse.Dock:
                    line = s_cannotDock;
                    break;
            }
        }
        else if (type == ShipRequest.Dock)
        {
            switch (response)
            {
                case DockHostResponse.Hostile:
                    line = s_dockDeniedHostile;
                    break;
                case DockHostResponse.AccessDenied:
                    line = s_dockDeniedLocked;
                    break;
                case DockHostResponse.DockDenied:
                case DockHostResponse.Dock:
                    line = s_cannotDock;
                    break;
                case DockHostResponse.DockInUse:
                    line = s_waitingToDock;
                    break;
                case DockHostResponse.ProceedDock:
                    line = s_dockGranted;
                    break;
            }
        }
        if (line != 0)
        {
            Say(line);
        }
    }

    public override void RequestEvent(ShipRequest type, ObjectId target, ObjectId nextRing, bool noTimeout, IRequestCallback? callback)
    {
        RequestCallback = callback;
        ClientMain.Server.RequestEvent(type, GetId(), target, nextRing, noTimeout);
    }

    public override void RequestCancel(ShipRequest type, ObjectId target)
    {
        RequestCallback = null;
        ClientMain.Server.RequestCancel(type, GetId(), target);
    }

    public override ObjectResult GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        if (exit == null)
        {
            return ObjectResult.Invalid;
        }
        ReadOnlySpaceObject firstRing = entrance ?? throw new InvalidOperationException("The trade lane has no entrance ring.");
        if (CommonShip().GoTradelane(firstRing, exit, this, instant) != ObjectResult.Ok)
        {
            return ObjectResult.Failed;
        }

        GoTradelaneRequest packet = new();
        packet.Ship = GetId();
        packet.FirstRing = firstRing.GetId();
        packet.SecondRing = exit.GetId();
        packet.Instant = instant;
        ClientMain.Server.GoTradelane(Player.ClientId, packet);
        ClientGameObject? entranceRing = ObjectDatabase.FindById(firstRing.GetId(), ObjectKind.Solar);
        ClientGameObject? exitRing = ObjectDatabase.FindById(exit.GetId(), ObjectKind.Solar);
        TradeLane.StartTravel(entranceRing, exitRing, this, false);
        return ObjectResult.Ok;
    }

    public override void StopTradelane()
    {
        CommonShip().StopTradelane();
        BehaviorManager? behavior = CommonShip().GetBehaviorInterface();
        if (behavior != null)
        {
            PlayerTradelaneEvent laneEvent = new();
            laneEvent.Ship = GetId();
            laneEvent.EntryRing = CommonShip().GetTradelaneEntranceRing();

            behavior.Receive(laneEvent);
        }

        ObjectId exitRing = CommonShip().GetTradelaneExitRing();
        ObjectId entranceRing = CommonShip().GetTradelaneEntranceRing();
        ClientMain.Server.StopTradelane(Player.ClientId, GetId(), entranceRing, exitRing);
        TradeLane.StopTravel(this);
    }

    public override void SetFormationOffset(in Vector offset)
    {
        CommonShip().FormationOffset = offset;
    }

    public override void SetFormationLeader(SpaceObject? leader)
    {
        CommonShip().FormationLeader.Set(leader);
    }

    public override void AddFormationFollower(SpaceObject? follower)
    {
        CommonShip().AddFormationFollower(follower);
    }

    public override void RemoveFormationFollower(SpaceObject? follower)
    {
        CommonShip().RemoveFormationFollower(follower);
    }

    public override void ReportLaunchComplete(ObjectId from)
    {
        ClientMain.Server.LaunchComplete(from, GetId());
    }

    public override void ReportJumpInComplete(SystemId system)
    {
        ClientMain.Server.JumpInComplete(system, GetId());
    }

    public override void RequestDockCancel(DockCancelReason reason)
    {
        if (Space.GetPlayer() != this)
        {
            return;
        }

        uint line = 0;
        switch (reason)
        {
            case DockCancelReason.TooFar:
                line = s_dockTooFar;
                break;
            case DockCancelReason.LaneDisrupted:
                line = s_tradeLaneDisrupted;
                break;
            case DockCancelReason.FormationLost:
                line = s_formationLost;
                break;
            case DockCancelReason.GaveUp:
                line = s_cannotDock;
                break;
        }
        if (line != 0)
        {
            Say(line);
        }
    }

    public static bool GetDockCamera(ClientGameObject @object, uint dock, ref Transform camera)
    {
        return FindDockCamera(@object, "HPDockCam", dock, ref camera);
    }

    internal static readonly uint s_cargoExpired = NicknameId.Create("cargo_expired");
    internal static readonly uint s_weaponExpired = NicknameId.Create("weapon_expired");
    internal static readonly uint s_hullBreachImminent = NicknameId.Create("hull_breach_imminent");
    internal static readonly uint s_engineCritical = NicknameId.Create("engine_critical");
    internal static readonly uint s_danger = NicknameId.Create("danger");
    internal static readonly uint s_enteringSunCorona = NicknameId.Create("entering_sun_corona");
    internal static readonly uint s_enteringAtmosphere = NicknameId.Create("entering_atmosphere");
    internal static readonly uint s_tradeLaneDisrupted = NicknameId.Create("nnvoice_trade_lane_disrupted");
    internal static readonly uint s_dockGranted = NicknameId.Create("dock_granted");
    internal static readonly uint s_dockDeniedHostile = NicknameId.Create("dock_denied_hostile");
    internal static readonly uint s_dockDeniedLocked = NicknameId.Create("dock_denied_locked");
    internal static readonly uint s_cannotDock = NicknameId.Create("cannot_dock");
    internal static readonly uint s_waitingToDock = NicknameId.Create("waiting_to_dock");
    internal static readonly uint s_dockTooFar = NicknameId.Create("nnv_dock_too_far");
    internal static readonly uint s_formationLost = NicknameId.Create("nnv_formation_lost");
    internal const float LandTime = 3.0f;
    internal const float HullBreachHealth = 0.2f;
    internal const float JumpFadeOutTime = 1.5f;
    internal const float JumpFadeInTime = 1.5f;
    internal static bool s_jumpFadeOutReady = true;
    internal static void Say(uint line)
    {
        Messaging.Say(line);
    }

    internal static void FindBay(ClientShip ship, ref global::Liberty.Engine.Scene.HardpointInfo bay)
    {
        int part = 0;
        CacheString hardpoint = ship.CommonShip().ShipArchetype().BaySurfaceHardpoint;
        if (hardpoint.Value.Length == 0 || !Hierarchy.FindHardpointInParentSpace(ship.GetIndex(), hardpoint, ref part, ref bay))
        {
            bay.Point = new Vector(0.0f, 0.0f, 0.0f);
            bay.Orientation = Matrix3.Identity;
        }
    }

    internal static void PlayAtBay(ClientShip ship, ArchetypeClient.SoundArchetype? sound)
    {
        global::Liberty.Engine.Scene.HardpointInfo bay = default;
        FindBay(ship, ref bay);
        EffectArchetype effect = new();
        effect.SoundEffect = sound;
        Transform transform = new(bay.Orientation, bay.Point);
        CreateEffectFactory.Basic.Create(effect, ship, ship.GetIndex(), transform, null);
        effect.Delete();
    }

    internal static void GetAppearanceValue(int instance, ref global::Liberty.Rendering.Materials.Appearance.AppearanceValue value)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            appearance.GetValue(instance, out value);
        }
    }

    internal static bool FindDockCamera(ClientGameObject @object, string? kind, uint dock, ref Transform camera)
    {
        string name = $"{kind}{(char)('A' + dock)}";
        return @object.GetHardpoint(name, ref camera.Translation, ref camera.Orientation) == ObjectResult.Ok;
    }

    internal static float Lerp(float start, float end, float fraction)
    {
        return (end - start) * fraction + start;
    }

    internal static void TellDying(Watcher<SpaceObject> watcher, ObjectId ship)
    {
        SpaceObject? @object = watcher.Get();
        if (@object == null || !Space.IsPlayerShip(@object.GetId()))
        {
            return;
        }
        BehaviorManager? behavior = ((Ship)@object.RequiredCommonObject).GetBehaviorInterface();
        if (behavior != null)
        {
            behavior.Receive(new DyingEvent { Ship = ship });
        }
    }

    internal static ushort NextLauncher(global::System.Func<Equip?> step)
    {
        Equip? active;
        for (active = step(); active != null; active = step())
        {
            if (LauncherEquip.Cast(active) != null && active.IsActive())
            {
                break;
            }
        }
        Equip? next = step();
        if (next == null)
        {
            next = step();
        }
        if (next == active || next == null)
        {
            return SubObjectIds.None;
        }
        return next.GetId();
    }

    public Ship CommonShip()
    {
        return Ship.Cast(this) ?? throw new InvalidOperationException("The client object is linked to no ship.");
    }

    internal static Ship? CommonShipOf(ClientShip? ship)
    {
        return Ship.Cast(ship);
    }

    public class LandAction : ObjectAction, PhysicsSystem.IController
    {
        public override string? GetId()
        {
            return "Land";
        }

        public ClientGameObject? Ship;
        public BaseId DockTarget;
        public float Elapsed = 0.0f;
        public float StartSpeed = 0.0f;
        public bool Instant = false;
        public Matrix3 ReversedLaunchOrientation;

        public PhysicsSystem.ControllerState ControllerState { get; } = new();

        public LandAction(ClientGameObject? ship, EquippedObject target)
        {
            this.Ship = ship;
            DockTarget = BaseId.None;
            if (ship == null)
            {
                return;
            }

            Ship commonShip = (Ship)ship.RequiredCommonObject;
            PhysicsSystem.IController.Register(this, commonShip);
            commonShip.EnableCollisions(false);
            if (commonShip.ControlExclusion.Any)
            {
                commonShip.SetControlExclusion(ControlExclusion.None);
            }
            commonShip.SetControlExclusion(ControlExclusion.All);

            DockTarget = target.DockTarget;
            Vector position = default;
            target.GetLaunchPoint(ref position, ref ReversedLaunchOrientation, 0);
            ReversedLaunchOrientation.SetI(-ReversedLaunchOrientation.GetI());
            ReversedLaunchOrientation.SetK(-ReversedLaunchOrientation.GetK());

            StartSpeed = ship.GetVelocity().Magnitude();
            Instant = !((Archetype.EquippedObject)target.GetArchetype()).DockingCamera;
            commonShip.SetThrottle(0.0f);
        }

        protected override void Destruct()
        {
            ControllerState.Delete();
            base.Destruct();
        }

        public override bool Update(float delta)
        {
            Elapsed += delta;
            if (Ship != null && (Instant || Elapsed >= LandTime))
            {
                if (Ship == Space.GetPlayer())
                {
                    Space.SetPendingBase(DockTarget);
                }
                else
                {
                    Ship.SetVanished(true);
                }
            }
            return true;
        }

        public virtual void Simulate(float delta)
        {
            if (Ship == null || Instant || Elapsed >= LandTime)
            {
                return;
            }

            GameObject commonObject = Ship.RequiredCommonObject;
            float velocity = Elapsed * 50.0f + StartSpeed;
            if (velocity > 100.0f)
            {
                velocity = 100.0f;
            }
            Vector step = -ReversedLaunchOrientation.GetK() * velocity * delta;
            Vector position = Ship.GetPosition() + step;
            commonObject.BeamObject(position, commonObject.GetOrientation(), false);
        }
    }

    public class JumpOutAction : ObjectAction, PhysicsSystem.IController
    {
        public override string? GetId()
        {
            return "JumpOut";
        }

        public ObjectType GateType;
        public float Elapsed = 0.0f;
        public float Duration;
        public ClientGameObject? Ship;
        public Quaternion StartOrientation;
        public Vector StartPosition;
        public Quaternion EndOrientation;
        public Vector EndPosition;
        public bool Done = false;

        public PhysicsSystem.ControllerState ControllerState { get; } = new();

        public JumpOutAction(ClientGameObject? ship, float duration, ObjectType gateType)
        {
            this.GateType = gateType;
            this.Duration = duration;
            this.Ship = ship;
            if (ship == null)
            {
                return;
            }
            EquippedObject? equippedObject = EquippedObject.Cast(ship);
            if (equippedObject == null)
            {
                return;
            }

            equippedObject.EnableCollisions(false);
            ship.SetThrottle(1.0f);
            ship.SetAxisThrottle(new Vector(0.0f, 0.0f, 0.0f));

            Transform start = ship.GetTransform();
            Transform end = start;
            JumpEffect? effect = ((ClientShip)ship).JumpEffect;
            if (effect != null)
            {
                end = effect.JumpOutTransform;
            }
            StartOrientation = new Quaternion(start.Orientation);
            EndOrientation = new Quaternion(end.Orientation);
            StartPosition = start.Translation;
            EndPosition = end.Translation;
            PhysicsSystem.IController.Register(this, equippedObject);
        }

        protected override void Destruct()
        {
            ControllerState.Delete();
            base.Destruct();
        }

        public override bool Update(float delta)
        {
            if (!Done)
            {
                ((PhysicsSystem.IController)this).Wakeup();
            }
            return !Done;
        }

        public virtual void Simulate(float delta)
        {
            Elapsed += delta;
            if (Elapsed > Duration)
            {
                Done = true;
                return;
            }

            float progress = Elapsed / Duration;
            progress = progress * progress;
            if (progress > 1.0f)
            {
                progress = 1.0f;
            }

            Quaternion rotation;
            if (GateType == ObjectType.JumpHole)
            {
                rotation = StartOrientation;
            }
            else
            {
                rotation = Quaternion.Slerp(StartOrientation, EndOrientation, progress);
            }

            Vector position = default;
            position.X = Lerp(StartPosition.X, EndPosition.X, progress);
            position.Y = Lerp(StartPosition.Y, EndPosition.Y, progress);
            position.Z = Lerp(StartPosition.Z, EndPosition.Z, progress);

            Ship? commonShip = Liberty.Game.Common.Ship.Cast(Ship);
            if (commonShip != null)
            {
                Matrix3 orientation = new(rotation);
                commonShip.BeamObject(position, orientation, false);
            }
        }
    }
}
