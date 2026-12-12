using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Flight;

public class ClientShip : ClientEquippedObject
{
    public static ClientShip? Cast(ClientGameObject? gameObject)
    {
        return gameObject!.Kind == (int)ObjectKind.Ship ? (ClientShip)gameObject : null;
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
    public int JumpState;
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
        return Ship.Cast(this)!.ShipArchetype();
    }

    public ClientShip() : base((uint)ObjectKind.Ship)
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

        JumpState = 0;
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
                EquippedObject.Cast(Link.CommonObject)!.Disconnect(ObjectDatabase.Instance);
            }
            EquippedObject.Cast(Link.CommonObject)!.Disconnect();
        }

        LaneState.Delete();
        Pilot.Delete();
        AtmosphereBurnEffect.Delete();
        base.Destruct();
    }

    public void JumpOut(ClientGameObject? gate)
    {
        JumpEffect?.Delete();
        JumpEffect = new JumpEffect(this, (ClientSolar?)gate);

        ObjectType type = ObjectType.None;
        if (gate != null)
        {
            gate.QueryObjectType(ref type);
        }
        SetJumpState(1);
        Actions.Add(new JumpOutAction(this, JumpEffect.GetJumpOutTime(), type));
    }

    public void ArriveThroughGate(in Vector position, in Matrix3 orientation)
    {
        ArrivalPointSet = true;
        if (this == Space.GetPlayer())
        {
            JumpEffect!.ArrivalPosition = position;
            JumpEffect.ArrivalOrientation = orientation;
            Space.SetCameraCut();
            return;
        }

        JumpEffect?.Delete();
        JumpEffect = new JumpEffect(this);
        JumpEffect.ArrivalPosition = position;
        JumpEffect.ArrivalOrientation = orientation;
        SetJumpState(4);
    }

    public void LeaveThrough(ClientGameObject? gate)
    {
        uint system = Solar.Cast(gate)!.GetDestinationSystem();
        Space.SetPendingSystem(system);
    }

    public void ArriveFromAirlock(in Vector position, in Matrix3 orientation)
    {
        Ship.Cast(this)!.AirlockIn(position, orientation);
    }

    public void SetJumpState(int state)
    {
        switch (state)
        {
            case 0:
                JumpEffect?.Delete();
                JumpEffect = null;
                if (JumpState == 5 && this == Space.GetPlayer())
                {
                    Ship.Cast(this)!.SetControlExclusion(ControlExclusion.None);
                    WindowManager.NeuroNetDialogOpen = false;
                }
                break;

            case 1:
                if (JumpEffect != null)
                {
                    JumpEffect.JumpOut();
                }
                if (this == Space.GetPlayer())
                {
                    Space.SetView("player");
                    Ship? commonShip = Ship.Cast(this);
                    if (commonShip!.IsControlExcluded(ControlExclusion.All))
                    {
                        commonShip.SetControlExclusion(ControlExclusion.None);
                    }
                    commonShip.SetControlExclusion(ControlExclusion.All);
                    WindowManager.NeuroNetDialogOpen = true;
                }
                Ship.Cast(this)!.SetTarget(null);
                break;

            case 2:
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
                        Ship? commonShip = Ship.Cast(this);
                        commonShip!.LaunchClear = true;
                        commonShip.AddReference();
                        if (commonShip.Release() != 1)
                        {
                            commonShip.SetOwnerPlayer(0);
                            commonShip.SetControlExclusion(ControlExclusion.None);
                        }
                    }
                }
                break;
            }

            case 3:
                if (JumpEffect != null)
                {
                    Space.SetPendingSystem(JumpEffect.DestinationSystem);
                }
                break;

            case 4:
                if (JumpEffect != null)
                {
                    if (GetId() == Player.ShipId)
                    {
                        Ship.Cast(this)!.JumpIn(this, JumpEffect.ArrivalPosition, JumpEffect.ArrivalOrientation,
                            JumpEffect.JumpInTime);
                        JumpEffect.TunnelIn();
                    }
                    else
                    {
                        Ship.Cast(this)!.BeamObject(JumpEffect.ArrivalPosition, JumpEffect.ArrivalOrientation, false);
                    }
                }
                Ship.Cast(this)!.SetTarget(null);
                ArrivalPointSet = false;
                break;

            case 5:
                JumpEffect!.JumpDone();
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

    public void Land(ClientGameObject? target, uint @base)
    {
        Landing = true;
        if (target != null)
        {
            Actions.Add(new LandAction(this, Solar.Cast(target)));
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
            if (@base == 0)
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

        Ship.Cast(this)!.Launch(this, EquippedObject.Cast(from), (int)dock);
        CurrentSystem.SetCollisionDelay(7.0);
        if (this == Space.GetPlayer())
        {
            Transform camera = Transform.Identity;
            bool found = FindDockCamera(from, "HPLaunchCam", dock, ref camera) || FindDockCamera(from, "HPDockCam", dock, ref camera);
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

        PilotArchetype = Archetype.GetSimple(name.Id);
        if (PilotArchetype == null)
        {
            return;
        }
        PilotArchetype.Load();
        ((ArchetypeClient.Root)PilotArchetype.ClientObject!).Load();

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
        SetJumpState(0);

        Ship? commonShip = Ship.Cast(this);
        LoadPilot(((ArchetypeClient.Ship)commonShip!.archetype!.ClientObject!).PilotMesh);

        if (commonShip.OwnerPlayer == Player.ClientId)
        {
            commonShip.CreateBehaviorInterface(this, StateGraphs.GetStateGraph("Player", (StateGraphs.GraphType)0));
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

        Ship? commonShip = Ship.Cast(this);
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
                commonShip!.EnableCollisions(s_disableCollideOption == 0);
            }
        }

        if (OwnerPlayer() == Space.GetClientId())
        {
            commonShip!.Update(delta, UpdateFlags.Default);
        }
        else if (!GameMode.IsSinglePlayer())
        {
            commonShip!.Update(delta, UpdateFlags.Dumb);
        }
        base.Update(delta);

        if (SecondsUntilBaysClose != 0.0f)
        {
            SecondsUntilBaysClose -= delta;
            if (SecondsUntilBaysClose <= 0.0f)
            {
                while (OpenBays > 0)
                {
                    Ship.Cast(this)!.CloseBay();
                    OpenBays--;
                }
                SecondsUntilBaysClose = 0.0f;
            }
        }

        if (JumpState != 0 && JumpEffect != null)
        {
            float step = delta;
            if (delta > 0.1f)
            {
                step = 0.1f;
            }
            JumpEffect.TimeInState += step;
            if (s_jumpFadeOutReady && JumpState == 2 && JumpEffect.JumpOutTunnelTime - JumpEffect.TimeInState <= JumpFadeOutTime)
            {
                s_jumpFadeOutReady = false;
                ScreenFade.FadeOutTo(new Vector(1.0f, 1.0f, 1.0f), JumpFadeOutTime);
            }

            switch (JumpState)
            {
                case 1:
                    if (JumpEffect.JumpOutTime < JumpEffect.TimeInState)
                    {
                        SetJumpState(2);
                    }
                    break;
                case 2:
                    if (JumpEffect.JumpOutTunnelTime < JumpEffect.TimeInState)
                    {
                        s_jumpFadeOutReady = true;
                        SetJumpState(3);
                        ScreenFade.FadeInFrom(new Vector(1.0f, 1.0f, 1.0f), JumpFadeInTime, true);
                    }
                    break;
                case 3:
                    if (JumpEffect.JumpInTunnelTime < JumpEffect.TimeInState && ArrivalPointSet)
                    {
                        SetJumpState(4);
                    }
                    break;
                case 4:
                    if (JumpEffect.JumpInTime < JumpEffect.TimeInState)
                    {
                        SetJumpState(5);
                    }
                    break;
                case 5:
                    if (JumpEffect.TimeInState > 1.0f)
                    {
                        SetJumpState(0);
                    }
                    break;
            }
            if (JumpEffect != null)
            {
                JumpEffect.Update(step);
            }
        }

        bool colliding = PhysicsSystem.GetCollisionState(Link.CommonObject);
        if (!AtmosphereBurnEffect.Alive())
        {
            if (colliding && commonShip!.AtmosphereSolar != null && !Landing)
            {
                CreateEffectFactory.Basic.Create(new IdString("atmosphere_burn"), this, GetIndex(), Transform.Identity, AtmosphereBurnEffect);
                if (this == Space.GetPlayer())
                {
                    if ((commonShip.AtmosphereSolar.Type & ObjectType.Sun) != 0)
                    {
                        Say(s_danger);
                        Say(s_enteringSunCorona);
                    }
                    else if ((commonShip.AtmosphereSolar.Type & ObjectType.Planet) != 0)
                    {
                        Say(s_danger);
                        Say(s_enteringAtmosphere);
                    }
                }
            }
        }
        else if (!colliding || commonShip!.AtmosphereSolar == null || Landing)
        {
            Effects.Remove(AtmosphereBurnEffect);
        }

        if (ThrusterSound == null && commonShip!.EquipManager.FindFirst(EquipType.Thruster) != null)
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
        if (JumpState == 2 || JumpState == 3)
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

    public override void Notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.BayDoors:
            {
                ArchetypeClient.Ship? shipArchetype = (ArchetypeClient.Ship?)CommonShipOf(this)!.ShipArchetype()!.ClientObject;
                IdString sound = (bool)data! ? shipArchetype!.BayDoorsOpenSound : shipArchetype!.BayDoorsCloseSound;
                PlayAtBay(this, ArchetypeClient.IniSound.Find(sound));
                break;
            }

            case INotify.Event.CargoDecayed:
                if (this == Space.GetPlayer())
                {
                    Say(s_cargoExpired);
                }
                break;

            case INotify.Event.EquipDecayed:
                if (this == Space.GetPlayer())
                {
                    Say(s_weaponExpired);
                }
                break;

            case INotify.Event.CollisionGroupDamaged:
                if (this == Space.GetPlayer())
                {
                    CollisionGroupInstance? group = (CollisionGroupInstance?)data;
                    if (group != null && (group.GetCollisionGroupType() & EngineGroupTypes) != 0 && group.GetRelativeHealth() < 0.05)
                    {
                        Say(s_engineCritical);
                    }
                }
                break;

            default:
                break;
        }
        base.Notify(@event, data);
    }

    public override bool LightFuse(uint inflictor, in IdString fuse, ushort subObject, float fuseTime, float lifetime)
    {
        bool lit = base.LightFuse(inflictor, fuse, subObject, fuseTime, lifetime);
        if (lit && fuse.Id == GameConstants.DeathCommFuse.Id)
        {
            Ship? commonShip = Ship.Cast(this);
            foreach (Watcher<SpaceObject> follower in commonShip!.FormationFollowers)
            {
                TellDying(follower, GetId());
            }
            foreach (Watcher<SpaceObject> follower in commonShip.Followers)
            {
                TellDying(follower, GetId());
            }

            ClientGameObject? player = Space.GetPlayer();
            Ship? playerShip = Ship.Cast(player);
            if (playerShip != null)
            {
                SpaceObject? target = playerShip.GetTarget();
                if (target != null && target.GetId() == GetId())
                {
                    player!.SetTarget(null, SubObjectIds.None, (int)Player.ClientId);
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

    public override void HitByObject(CollisionContact contact, ushort subObject, ClientGameObject? other)
    {
        base.HitByObject(contact, subObject, other);
        if (this == Space.GetPlayer() && HudDamageIndicator.Instance != null)
        {
            HudDamageIndicator.Instance.AddCollision(contact.Position);
        }
    }

    public override void HitByMunition(CollisionContact contact, ushort subObject, ClientGameObject? munition)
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
            HudDamageIndicator.Instance.AddMunitionHit(contact.Position, munition!.GetVelocity());
        }
    }

    public override void ApplyDamage(DamageList? damage)
    {
        if (damage!.GetCause() == DamageCause.CruiseDisruptor && this == Space.GetPlayer())
        {
            ToggleCruise(false, true, (int)Player.ClientId);
            BehaviorManager? behavior = CommonShipOf(this)!.GetBehaviorInterface();
            if (behavior != null)
            {
                behavior.UpdateCurrentBehaviorCruise(false);
            }
        }

        base.ApplyDamage(damage);

        if (this == Space.GetPlayer())
        {
            if (CommonShipOf(this)!.GetRelativeHealth() >= HullBreachHealth)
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

    public override ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        if (Space.IsInside() && Space.GetPlayer() == this)
        {
            return new ObjectLod((ushort)global::Liberty.Engine.Cameras.Visibility.Undetermined, -1);
        }

        if (ClientConfig.GetOption(ConfigOption.Ships) > 0 && lod.Visibility >= (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible &&
            lod.Level < 1 && Pilot.IsValid())
        {
            if (EquippedObject.Cast(this)!.CloakPercentage > 0.0f)
            {
                EngineAppearance.GetMaterial((int)global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.Cloak, ref appearance);
                global::Liberty.Rendering.Materials.Appearance.AppearanceValue value = default;
                GetAppearanceValue(GetIndex(), ref value);
                EngineAppearance.SetValue(Pilot.Instance, value);
            }
            SetLights(camera);
            Pilot.SetTransform(GetTransform() * PilotTransform);
            RenderHost.Renderer.RenderInstance(camera!, Pilot.Instance, 1.0f, global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod, null, appearance);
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
        if (!((JumpState == 2 || JumpState == 3) && this == Space.GetPlayer()))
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

    public override void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.Ship, archetype);
        Ship.Cast(this)!.Open(archetype);
        Ship.Cast(this)!.Connect(this);
    }

    public override bool FindCommonObject(uint id)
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
        if (Ship.Cast(this)!.GetTargetLeadFirePosition(ref lead))
        {
            direction *= (lead - GetPosition()).Magnitude();
        }
        else
        {
            direction *= 1.0e10f;
        }
        Vector target = GetPosition() + direction;
        FireWeapons(default, 0, target, (int)Player.ClientId);
    }

    public SpaceObject? FindNearestEnemy()
    {
        SpaceObject? nearest = null;
        float nearestDistance = 1.0e9f;
        SpaceObject? nearestListed = null;
        float nearestListedDistance = 1.0e9f;

        Ship? ship = Ship.Cast(GetCommonObject());
        ScannerEquip? scanner = (ScannerEquip?)ship!.EquipManager.FindFirst(EquipType.Scanner);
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
                ClientGameObject? clientObject = ObjectDatabase.FindById(@object.GetId(), (int)ObjectKind.Any);
                if (clientObject != null)
                {
                    listed = ((ClientSimple)clientObject).Listed;
                }
                if ((simple.Type & ObjectType.Ships) == 0 && !listed)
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
        SetTarget(target, targetSubObject, (int)Player.ClientId);
        EquipTraverser traverser = new(EquipType.Gun);
        Equip? gun;
        while ((gun = Ship.Cast(this)!.EquipManager.Traverse(traverser)) != null)
        {
            base.SetGunTarget(gun.GetId(), target, targetSubObject, (int)Player.ClientId);
        }
    }

    public void TractorObject(SpaceObject? @object)
    {
        Equip? tractor = Ship.Cast(this)!.EquipManager.FindFirst(EquipType.Tractor);
        if (tractor == null)
        {
            return;
        }
        if (@object != null && !tractor.IsActive())
        {
            if (Loot.Cast(@object.GetCommonObject()) != null)
            {
                TractorSingle(tractor.GetId(), @object, (int)Player.ClientId);
            }
        }
        else
        {
            ToggleItem(tractor.GetId(), false, (int)Player.ClientId);
        }
    }

    public void TractorAll(List<SpaceObject> objects)
    {
        Equip? tractor = Ship.Cast(this)!.EquipManager.FindFirst(EquipType.Tractor);
        if (tractor == null)
        {
            return;
        }
        TractorObjects(tractor.GetId(), objects, (int)Player.ClientId);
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
                ClientGameObject? target = ObjectDatabase.FindById(copy.Target, (int)ObjectKind.Any);
                if (target != null)
                {
                    TargetObject(target, (ushort)copy.SubTarget);
                }
                break;
            }
        }
        return true;
    }

    public void PrepareKeyCommand(ShipKeyCommand? command)
    {
        Ship? commonShip = Ship.Cast(this);
        if (commonShip == null)
        {
            return;
        }

        EquipTraverser traverser = new(EquipType.Attached);
        switch (command!.Event)
        {
            case UserCommand.PreviousItem:
                command.Event = UserCommand.ActivateItem;
                command.Target = NextLauncher(() => commonShip.EquipManager.ReverseTraverse(traverser));
                command.SubTarget = ShipKeyCommand.ActivateAlone;
                break;

            case UserCommand.NextItem:
                command.Event = UserCommand.ActivateItem;
                command.Target = NextLauncher(() => commonShip.EquipManager.Traverse(traverser));
                command.SubTarget = ShipKeyCommand.ActivateAlone;
                break;
        }
    }

    public override void SetThrottle(float throttle)
    {
        CommonShipOf(this)!.SetThrottle(throttle);
    }

    public override void SetAxisThrottle(in Vector throttle)
    {
        CommonShipOf(this)!.Steering.SetAxisThrottle(throttle);
    }

    public override void SetNudgeVector(in Vector nudge)
    {
        CommonShipOf(this)!.SetNudgeVector(nudge);
    }

    public override void SetStrafeDirection(StrafeDirection direction)
    {
        if (CommonShipOf(this)!.GetStrafeDirection() != direction)
        {
            EquipTraverser traverser = new(EquipType.Engine);
            while (CommonShipOf(this)!.EquipManager.Traverse(traverser) is Equip engine)
            {
                if (!engine.IsActive())
                {
                    ToggleItem(engine.GetId(), true, (int)Space.GetClientId());
                }
            }
            CommonShipOf(this)!.SetStrafeDirection(direction);
        }
    }

    public override void JettisonCargo(ushort id, uint count, uint client)
    {
        if (client == unchecked((uint)-1) || client == Space.GetClientId())
        {
            JettisonCargoRequest packet = new();
            packet.Ship = GetId();
            packet.Slot = id;
            packet.Count = count;
            ClientMain.Server!.JettisonCargo(Player.ClientId, packet);
            return;
        }

        CargoEquip? cargo = CargoEquip.Cast(CommonShipOf(this)!.EquipManager.FindById(id));
        if (cargo != null)
        {
            cargo.RemoveFromStack(count);
            float open = CommonShipOf(this)!.OpenBay();
            OpenBays++;
            SecondsUntilBaysClose += open + Ship.JettisonClearanceTime;
        }
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, int client)
    {
        bool local = client == -1 || client == (int)Space.GetClientId();
        Ship? ship = CommonShipOf(this);
        if (local)
        {
            if (target != null)
            {
                KeyMap.SendEvent(UserCommand.TargetChanged, false);
            }
            if (ship!.GetTarget() != target)
            {
                subObject = SubObjectIds.None;
            }
        }

        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        if (ship!.GetTarget() != target || ship.GetSubTarget() != subObject)
        {
            ship.SetTarget(target);
            ship.SetSubTarget(subObject);
            if (local)
            {
                SetTargetRequest packet = new();
                packet.Ship = GetId();
                packet.Slot = SubObjectIds.None;
                packet.Target = target != null ? target.GetId() : 0;
                packet.SubObjectId = subObject;
                ClientMain.Server!.SetTarget(Player.ClientId, packet);
            }
        }
    }

    public override void ToggleCruise(bool engage, bool disrupted, int client)
    {
        bool local = client == -1 || client == (int)Space.GetClientId();
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        bool hasEngine = false;
        bool changed = false;
        EquipTraverser traverser = new(EquipType.Engine);
        while (EngineEquip.Cast(CommonShipOf(this)!.EquipManager.Traverse(traverser)) is EngineEquip engine)
        {
            hasEngine = true;

            if (engine.CruiseEngaged != engage)
            {
                changed = true;
                if (engage && local)
                {
                    ToggleThrusters(false, (int)Space.GetClientId());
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
            ClientMain.Server!.ActivateCruise(Player.ClientId, packet);
        }
    }

    public override void ToggleThrusters(bool activate, int client)
    {
        bool local = client == -1 || client == (int)Space.GetClientId();
        if (GameMode.IsSinglePlayer() && !local)
        {
            return;
        }

        bool hasEngine = false;
        EquipTraverser traverser = new(EquipType.Engine);
        while (EngineEquip.Cast(CommonShipOf(this)!.EquipManager.Traverse(traverser)) is EngineEquip engine)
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
            while (CommonShipOf(this)!.EquipManager.Traverse(traverser) is Equip engine)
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
        while ((thruster = CommonShipOf(this)!.EquipManager.Traverse(traverser)) != null)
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
            ClientMain.Server!.ActivateThrusters(Player.ClientId, packet);
        }
    }

    public void RequestReturned(uint type, int response, int eventParameter)
    {
        if (RequestCallback == null)
        {
            GameLog.Warning("stale request detected");
            return;
        }

        if (!RequestCallback.Response(type, (uint)response, (uint)eventParameter))
        {
            RequestCallback = null;
        }

        if (this != Space.GetPlayer())
        {
            return;
        }

        uint line = 0;
        if (type == RequestLane)
        {
            switch (response)
            {
                case 4:
                    line = s_dockGranted;
                    break;
                case 0:
                case 1:
                case 2:
                case 5:
                    line = s_cannotDock;
                    break;
            }
        }
        else if (type == RequestDock)
        {
            switch (response)
            {
                case 0:
                    line = s_dockDeniedHostile;
                    break;
                case 1:
                    line = s_dockDeniedLocked;
                    break;
                case 2:
                case 5:
                    line = s_cannotDock;
                    break;
                case 3:
                    line = s_waitingToDock;
                    break;
                case 4:
                    line = s_dockGranted;
                    break;
            }
        }
        if (line != 0)
        {
            Say(line);
        }
    }

    public override void RequestEvent(uint type, uint target, uint parameter, bool noTimeout, IRequestCallback? callback)
    {
        RequestCallback = callback;
        ClientMain.Server!.RequestEvent((int)type, GetId(), target, parameter, noTimeout);
    }

    public override void RequestCancel(uint type, uint target, uint parameter)
    {
        RequestCallback = null;
        ClientMain.Server!.RequestCancel((int)type, GetId(), target, parameter);
    }

    public override int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        if (exit == null)
        {
            return -4;
        }
        if (CommonShipOf(this)!.GoTradelane(entrance, exit, this, instant) != 0)
        {
            return -5;
        }

        GoTradelaneRequest packet = new();
        packet.Ship = GetId();
        packet.FirstRing = entrance!.GetId();
        packet.SecondRing = exit.GetId();
        packet.Instant = instant;
        ClientMain.Server!.GoTradelane(Player.ClientId, packet);
        ClientGameObject? entranceRing = ObjectDatabase.FindById(entrance.GetId(), (int)ObjectKind.Solar);
        ClientGameObject? exitRing = ObjectDatabase.FindById(exit.GetId(), (int)ObjectKind.Solar);
        TradeLane.StartTravel(entranceRing, exitRing, this, false);
        return 0;
    }

    public override void StopTradelane()
    {
        CommonShipOf(this)!.StopTradelane();
        BehaviorManager? behavior = CommonShipOf(this)!.GetBehaviorInterface();
        if (behavior != null)
        {
            PlayerTradelaneEvent laneEvent = new();
            laneEvent.Ship = GetId();
            laneEvent.EntryRing = CommonShipOf(this)!.GetTradelaneEntranceRing();

            BehaviorEvent message = new();
            message.Type = PlayerTradelaneEvent.EventType;
            message.Data = laneEvent;
            behavior.Receive(message);
        }

        uint exitRing = CommonShipOf(this)!.GetTradelaneExitRing();
        uint entranceRing = CommonShipOf(this)!.GetTradelaneEntranceRing();
        ClientMain.Server!.StopTradelane(Player.ClientId, GetId(), entranceRing, exitRing);
        TradeLane.StopTravel(this);
    }

    public override void SetFormationOffset(in Vector offset)
    {
        CommonShipOf(this)!.FormationOffset = offset;
    }

    public override void SetFormationLeader(SpaceObject? leader)
    {
        CommonShipOf(this)!.FormationLeader.Set(leader);
    }

    public override void AddFormationFollower(SpaceObject? follower)
    {
        CommonShipOf(this)!.AddFormationFollower(follower);
    }

    public override void RemoveFormationFollower(SpaceObject? follower)
    {
        CommonShipOf(this)!.RemoveFormationFollower(follower);
    }

    public override void ReportLaunchComplete(uint @base)
    {
        ClientMain.Server!.LaunchComplete(@base, GetId());
    }

    public override void ReportJumpInComplete(uint system)
    {
        ClientMain.Server!.JumpInComplete(system, GetId());
    }

    public override void RequestDockCancel(uint reason)
    {
        if (Space.GetPlayer() != this)
        {
            return;
        }

        uint line = 0;
        switch (reason)
        {
            case 0:
                line = s_dockTooFar;
                break;
            case 1:
                line = s_tradeLaneDisrupted;
                break;
            case 5:
                line = s_formationLost;
                break;
        }
        if (line != 0)
        {
            Say(line);
        }
    }

    public static bool GetDockCamera(ClientGameObject? @object, uint dock, ref Transform camera)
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
    internal const uint EngineGroupTypes = 0x3F00;
    internal const int BehaviorEventDying = 7;
    internal const uint RequestDock = 0;
    internal const uint RequestLane = 2;

    internal static void Say(uint line)
    {
        Messaging.Say(line);
    }

    internal static void FindBay(ClientShip? ship, ref global::Liberty.Engine.Scene.HardpointInfo bay)
    {
        int part = 0;
        CacheString hardpoint = CommonShipOf(ship)!.ShipArchetype()!.BaySurfaceHardpoint;
        if (hardpoint.Value.Length == 0 || !Hierarchy.FindHardpointInParentSpace(ship!.GetIndex(), hardpoint, ref part, ref bay))
        {
            bay.Point = new Vector(0.0f, 0.0f, 0.0f);
            bay.Orientation = Matrix3.Identity;
        }
    }

    internal static void PlayAtBay(ClientShip? ship, ArchetypeClient.SoundArchetype? sound)
    {
        global::Liberty.Engine.Scene.HardpointInfo bay = default;
        FindBay(ship, ref bay);
        EffectArchetype effect = new();
        effect.SoundEffect = sound;
        Transform transform = new(bay.Orientation, bay.Point);
        CreateEffectFactory.Basic.Create(effect, ship, ship!.GetIndex(), transform, null);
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

    internal static bool FindDockCamera(ClientGameObject? @object, string? kind, uint dock, ref Transform camera)
    {
        string name = $"{kind}{(char)('A' + dock)}";
        return @object!.GetHardpoint(name, ref camera.Translation, ref camera.Orientation) == 0;
    }

    internal static float Lerp(float start, float end, float fraction)
    {
        return (end - start) * fraction + start;
    }

    internal static void TellDying(Watcher<SpaceObject> watcher, uint ship)
    {
        SpaceObject? @object = watcher.Get();
        if (@object == null || !Space.IsPlayerShip(@object.GetId()))
        {
            return;
        }
        BehaviorManager? behavior = Ship.Cast(@object.GetCommonObject())!.GetBehaviorInterface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.Type = BehaviorEventDying;
            message.Data = ship;
            behavior.Receive(message);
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
        public uint DockTarget;
        public float Elapsed = 0.0f;
        public float StartSpeed = 0.0f;
        public bool Instant = false;
        public Matrix3 ReversedLaunchOrientation;

        public PhysicsSystem.ControllerState ControllerState { get; } = new();

        public LandAction(ClientGameObject? ship, EquippedObject? target)
        {
            this.Ship = ship;
            DockTarget = 0;
            if (ship == null)
            {
                return;
            }

            Ship? commonShip = Liberty.Game.Common.Ship.Cast(ship);
            PhysicsSystem.IController.Register(this, commonShip);
            commonShip!.EnableCollisions(false);
            if (commonShip.IsControlExcluded(ControlExclusion.All))
            {
                commonShip.SetControlExclusion(ControlExclusion.None);
            }
            commonShip.SetControlExclusion(ControlExclusion.All);

            DockTarget = target!.DockTarget;
            Vector position = default;
            target.GetLaunchPoint(ref position, ref ReversedLaunchOrientation, 0);
            ReversedLaunchOrientation.SetI(-ReversedLaunchOrientation.GetI());
            ReversedLaunchOrientation.SetK(-ReversedLaunchOrientation.GetK());

            StartSpeed = ship.GetVelocity().Magnitude();
            Instant = !((Archetype.EquippedObject)target.archetype!).DockingCamera;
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

            GameObject? commonObject = Ship.GetCommonObject();
            float velocity = Elapsed * 50.0f + StartSpeed;
            if (velocity > 100.0f)
            {
                velocity = 100.0f;
            }
            Vector step = -ReversedLaunchOrientation.GetK() * velocity * delta;
            Vector position = Ship.GetPosition() + step;
            commonObject!.BeamObject(position, commonObject.GetOrientation(), false);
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
            if ((GateType & ObjectType.JumpHole) != 0)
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
