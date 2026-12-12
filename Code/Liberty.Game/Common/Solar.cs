using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;

public class Solar : EquippedObject
{
    public new class CreateParameters : EquippedObject.CreateParameters
    {
        public CreateParameters()
        {
            Visit = 0;
            Destructible = false;
            Dynamic = false;
            DestinationSystem = 0;
            PreviousRing = 0;
            NextRing = 0;
            TradelaneSpaceName = 0;
            AtmosphereRange = 0.0f;
            DockBase = 0;
        }

        public IdString Nickname = new();
        public VisitFlags Visit;
        public IdString Parent = new();
        public bool Destructible;
        public bool Dynamic;
        public uint DestinationSystem;
        public IdString DestinationGate = new();
        public uint PreviousRing;
        public uint NextRing;
        public uint TradelaneSpaceName;
        public float AtmosphereRange;
        public uint DockBase;
        public List<CacheString> ContinualAnimations = [];
    }

    public bool IsPlanetary()
    {
        return (Type & (ObjectType.Moon | ObjectType.Planet | ObjectType.Sun)) != 0;
    }

    public bool IsSystemGate()
    {
        return Type == (Type & ObjectType.Gates);
    }

    public bool IsWaypoint()
    {
        return (Type & ObjectType.Waypoint) != 0;
    }

    public bool IsLaneRing()
    {
        return (Type & ObjectType.TradelaneRing) != 0;
    }

    public Archetype.Solar? SolarArchetype()
    {
        return (Archetype.Solar?)archetype;
    }

    public uint GetDestinationSystem()
    {
        return JumpSystem;
    }

    public float GetAtmosphereRange()
    {
        return AtmosphereRange;
    }

    public uint GetPreviousTradeRing()
    {
        return PreviousRing;
    }

    public uint GetNextTradeRing()
    {
        return NextRing;
    }

    public new static Solar? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.Solar) == GameObject.Class.Solar ? (Solar)@object : null;
    }

    public new static Solar? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public uint Nickname;
    public bool Destructible;
    public bool Dynamic;
    public float AtmosphereRange;
    public uint JumpSystem;
    public uint JumpDestinationObject;
    public bool Activated;
    public ContinualAnimHandle GateAnimation = new();
    public int CurrentGateState;
    public float GateTimer;
    public List<ContinualAnimHandle> ContinualAnimations = [];
    public uint PreviousRing;
    public uint NextRing;
    public uint TradelaneSpaceName;
    public VisitFlags VisitValue;
    public IdString ParentNickname = new();

    public Solar(GameObject.Class objectClass = GameObject.Class.Solar) : base(objectClass)
    {
        Destructible = false;
        Dynamic = false;
        JumpSystem = 0;
        Activated = false;
        VisitValue = 0;

        AtmosphereRange = 0.0f;
        GateTimer = 0.0f;
        PreviousRing = 0;
        NextRing = 0;
        TradelaneSpaceName = 0;
        CurrentGateState = (int)GateState.Closed;
    }

    protected override void Destruct()
    {
        FlushAnimations();
        if (IsWaypoint())
        {
            Reputation.Vibe.Free(GetVibe());
        }

        foreach (ref ContinualAnimHandle animation in CollectionsMarshal.AsSpan(ContinualAnimations))
        {
            animation.Destruct();
        }
        GateAnimation.Destruct();
        base.Destruct();
    }

    public void Initialize(Solar.CreateParameters parameters)
    {
        base.Initialize(parameters);
        Nickname = parameters.Nickname.Id;
        Destructible = parameters.Destructible;
        Dynamic = parameters.Dynamic;
        if (!GameMode.IsSinglePlayer() && !Dynamic)
        {
            Recovers = true;
        }
        JumpSystem = parameters.DestinationSystem;
        JumpDestinationObject = parameters.DestinationGate.Id;
        PreviousRing = parameters.PreviousRing;
        NextRing = parameters.NextRing;
        TradelaneSpaceName = parameters.TradelaneSpaceName;
        AtmosphereRange = parameters.AtmosphereRange;
        VisitValue = parameters.Visit;
        ParentNickname = parameters.Parent;
        if (JumpSystem != 0)
        {
            ConfigureSystemGate(SolarArchetype().OpenAnimation.GetString());
        }

        Base = parameters.Base;
        DockTarget = parameters.DockBase;
        if ((GetObjectType() & DockableTypes) != 0 && (GetObjectType() & ObjectType.Planet) == 0 && (parameters.DockBase & 0x3FFFFFFF) == 0 &&
            (GetDestinationSystem() & 0x3FFFFFFF) == 0)
        {
            GameLog.Error($"{parameters.Nickname.GetString()} is dockable, but doesn't have a valid base or system to go to ");
        }
        if ((GetObjectType() & VisitedTypes) != 0)
        {
            SetVisitValue(VisitFlags.Seen);
        }
        InitializeDockingPoints(parameters.DockBase);
        foreach (CacheString animation in parameters.ContinualAnimations)
        {
            InitializeContinualAnimation(animation.GetString());
        }
        UpdateZones();
    }

    public override void InitializePhysics(in Vector velocity, in Vector angularVelocity)
    {
        PhysicsSystem.CreateParameters parameters = new();
        parameters.CollisionGroup = PhysicsSystem.CollisionGroupOf(Id);
        if (angularVelocity.MagnitudeSquared() > 0.0f)
        {
            parameters.Unmovable = false;
            parameters.LinearDamping = 1.0e12f;
            parameters.AngularDamping = default;
        }
        else
        {
            parameters.Unmovable = true;
            parameters.LinearDamping = 1000000.0f;
            parameters.AngularDamping = new Vector(1000000.0f, 1000000.0f, 1000000.0f);
        }
        parameters.Mass = SolarArchetype().Mass;
        parameters.AnimTechnique = GameObject.AnimGolem;
        parameters.System = ObjectDatabase.GetSystem().GetId();

        if (string.Equals(Path.GetExtension(SolarArchetype().ArchetypeFile.Value), ".sph", StringComparison.OrdinalIgnoreCase))
        {
            float radius = SolarArchetype().SolarRadius;
            if (radius > 0.0f)
            {
                PhysicsSystem.MakePhysicalBall(this, radius, parameters);
            }
        }
        else
        {
            PhysicsSystem.MakePhysical(this, parameters);
        }
        if (!parameters.Unmovable)
        {
            PhysicsSystem.AddToLocalAngularVelocity(this, angularVelocity);
        }
    }

    public override void CachePhysicalProperties()
    {
        if (Physical != null)
        {
            PhysicalRadius = PhysicsSystem.GetBoundingRadius(this, true, ref PhysicalCenter);
        }
        else
        {
            GameLog.Error("Missing physics object in Solar.CachePhysicalProperties");
            base.CachePhysicalProperties();
        }
    }

    public float GetAtmosphereImmersion(in Vector position)
    {
        if (AtmosphereRange > 0.0f && (position - GetPosition()).MagnitudeSquared() < AtmosphereRange * AtmosphereRange)
        {
            return 1.0f;
        }
        return 0.0f;
    }

    public override Vector GetAngularVelocity()
    {
        if (IsPlanetary() && Physical != null)
        {
            return GetOrientation() * PhysicsSystem.GetLocalAngularVelocity(this);
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override Vector GetVelocity()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public override float GetMass()
    {
        return archetype.Mass;
    }

    protected void ConfigureSystemGate(string? animation)
    {
        if (animation.Length == 0)
        {
            return;
        }
        GateAnimation.Handle = EngineHost.Animation.CreateScriptInstance(archetype.GetScriptSet(), GetIndex(), animation);
        if (GateAnimation.Handle == -1)
        {
            GameLog.Error($"failed to find animation ({animation}) in object ({archetype.Nickname.GetString()})");
        }
    }

    public override int Update(float delta, UpdateFlags flags)
    {
        base.Update(delta, flags);
        if (IsSystemGate())
        {
            UpdateSystemGate(delta);
        }
        return 0;
    }

    protected void UpdateSystemGate(float delta)
    {
        if (CurrentGateState == (int)GateState.Opening)
        {
            GateTimer += delta;
        }
        else if (CurrentGateState == (int)GateState.AboutToClose)
        {
            GateTimer -= delta;
        }
        else
        {
            GateTimer = 0.0f;
        }

        int notice;
        if (Activated)
        {
            switch (CurrentGateState)
            {
                case (int)GateState.Closing:
                case (int)GateState.Closed:
                    notice = (int)GateNotice.Opening;
                    Notify(INotify.Event.SystemGate, notice);
                    CurrentGateState = (int)GateState.Opening;
                    GateTimer = 0.0f;
                    break;
                case (int)GateState.Opening:
                    if (GateTimer > GateOpenTime)
                    {
                        CurrentGateState = (int)GateState.Open;
                        notice = (int)GateNotice.Open;
                        Notify(INotify.Event.SystemGate, notice);
                    }
                    else if (GateAnimation.Handle != -1)
                    {
                        EngineHost.Animation.ScriptStart(GateAnimation.Handle);
                        AnimationDatabase.Add(GateAnimation.Handle);
                    }
                    break;
                case (int)GateState.AboutToClose:
                    CurrentGateState = (int)GateState.Open;
                    notice = (int)GateNotice.Open;
                    Notify(INotify.Event.SystemGate, notice);
                    break;
                default:
                    break;
            }
        }
        else
        {
            switch (CurrentGateState)
            {
                case (int)GateState.Opening:
                case (int)GateState.Open:
                    CurrentGateState = (int)GateState.AboutToClose;
                    GateTimer = GateCloseDelay;
                    break;
                case (int)GateState.AboutToClose:
                    if (GateTimer <= 0.0f)
                    {
                        if (GateAnimation.Handle != -1)
                        {
                            EngineHost.Animation.ScriptStart(GateAnimation.Handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Backwards);
                            AnimationDatabase.Add(GateAnimation.Handle);
                        }
                        notice = (int)GateNotice.Closing;
                        Notify(INotify.Event.SystemGate, notice);
                        CurrentGateState = (int)GateState.Closing;
                    }
                    break;
                case (int)GateState.Closing:
                    if (EngineHost.Animation.ScriptIsDone(GateAnimation.Handle))
                    {
                        CurrentGateState = (int)GateState.Closed;
                        notice = (int)GateNotice.Closed;
                        Notify(INotify.Event.SystemGate, notice);
                    }
                    break;
                default:
                    break;
            }
        }
    }

    public override ActivateResult Activate(bool activate, uint index)
    {
        if (IsSystemGate())
        {
            if (index != 0)
            {
                GameLog.Error("Solar.Activate: system gate index not 0");
            }
            bool changed = activate != Activated;
            Activated = activate;
            return changed ? ActivateResult.Changed : ActivateResult.Unchanged;
        }
        if (IsLaneRing())
        {
            return ActivateResult.Changed;
        }
        return base.Activate(activate, index);
    }

    public override bool GetActivateState(List<bool> states)
    {
        if (IsSystemGate())
        {
            states.Add(Activated);
            return Activated;
        }
        if (IsLaneRing())
        {
            return false;
        }
        return base.GetActivateState(states);
    }

    protected void InitializeContinualAnimation(string? name)
    {
        ContinualAnimHandle animation = new();
        animation.Handle = EngineHost.Animation.CreateScriptInstance(SolarArchetype().GetScriptSet(), Index, name);
        if (animation.Handle == -1)
        {
            GameLog.Error($"failed to find animation ({name}) in object ({archetype.Nickname.GetString()})");
        }
        else
        {
            ContinualAnimations.Insert(0, animation);
            EngineHost.Animation.ScriptStart(animation.Handle, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop);
            AnimationDatabase.Add(animation.Handle);
        }
    }

    protected override Equip? AllocEquip(ushort id, Archetype.Equipment? equipmentArchetype, bool temporary)
    {
        if (equipmentArchetype.GetClassType() == Archetype.ClassType.TradeLaneEquip)
        {
            return new TradeLaneEquip(this, id, (Archetype.TradeLaneEquip?)equipmentArchetype, temporary);
        }
        return base.AllocEquip(id, equipmentArchetype, temporary);
    }

    public override void FlushAnimations()
    {
        foreach (ContinualAnimHandle animation in ContinualAnimations)
        {
            if (animation.Handle != -1)
            {
                AnimationDatabase.Remove(animation.Handle);
            }
        }
        AnimationDatabase.Remove(GateAnimation.Handle);
        base.FlushAnimations();
    }

    public static void ReadObject(IniFileReader ini, ref Archetype.Solar? solarArchetype, Solar.CreateParameters parameters)
    {
        solarArchetype = null;
        IdString loadout = new();
        bool destructibleRead = false;
        bool atmosphereRead = false;

        while (ini.ReadValue())
        {
            if (ini.IsValue("archetype"))
            {
                IdString archetypeName = new(ini.GetValueString());
                solarArchetype = Archetype.GetSolar(Archetype.GetSolarId(archetypeName));
                if (solarArchetype == null)
                {
                    GameLog.Warning($"Archetype \"{archetypeName.GetString()}\" not found while reading Solar object \"{parameters.Nickname.GetString()}\"");
                    return;
                }
                solarArchetype.GetUndamagedCollisionGroupList(parameters.CollisionGroups);
            }
            else if (ini.IsValue("nickname"))
            {
                parameters.Nickname = ini.GetValueString();
                parameters.Id = parameters.Nickname.Id;
            }
            else if (ini.IsValue("pos"))
            {
                parameters.Position = ini.GetVector();
            }
            else if (ini.IsValue("rotate"))
            {
                parameters.Orientation = OrientationMatrices.FromEulerAngles(ini.GetVector());
            }
            else if (ini.IsValue("spin"))
            {
                parameters.AngularVelocity = ini.GetVector();
            }
            else if (ini.IsValue("visit"))
            {
                parameters.Visit = (VisitFlags)(byte)ini.GetValueInt(0);
            }
            else if (ini.IsValue("parent"))
            {
                parameters.Parent = ini.GetValueString();
            }
            else if (ini.IsValue("goto"))
            {
                parameters.DestinationSystem = Universe.GetSystemId(ini.GetValueString(0));
                if ((parameters.DestinationSystem & 0x3FFFFFFF) == 0)
                {
                    GameLog.Error($"Jumpgate has invalid destination: {ini.GetValueString(0)}");
                }
                parameters.DestinationGate = ini.GetValueString(1);
            }
            else if (ini.IsValue("base"))
            {
                string? name = ini.GetValueString();
                parameters.Base = Universe.GetBaseId(name);
                if (parameters.Base == 0)
                {
                    GameLog.Error($"Could not find base {name} for solar object.");
                }
            }
            else if (ini.IsValue("dock_with"))
            {
                string? name = ini.GetValueString();
                parameters.DockBase = Universe.GetBaseId(name);
                if (parameters.DockBase == 0)
                {
                    GameLog.Error($"Could not find docking target {name} for solar object.");
                }
            }
            else if (ini.IsValue("loadout"))
            {
                loadout = ini.GetValueString();
            }
            else if (ini.IsValue("atmosphere_range"))
            {
                parameters.AtmosphereRange = ini.GetValueFloat(0);
                atmosphereRead = true;
            }
            else if (ini.IsValue("anim"))
            {
                parameters.ContinualAnimations.Add(new CacheString(ini.GetValueString()));
            }
            else if (ini.IsValue("prev_ring"))
            {
                parameters.PreviousRing = NicknameId.Create(ini.GetValueText());
            }
            else if (ini.IsValue("next_ring"))
            {
                parameters.NextRing = NicknameId.Create(ini.GetValueText());
            }
            else if (ini.IsValue("tradelane_space_name"))
            {
                parameters.TradelaneSpaceName = (uint)ini.GetValueInt(0);
            }
            else if (ini.IsValue("destructible"))
            {
                destructibleRead = true;
                parameters.Destructible = ini.GetValueBool(0);
            }
            else if (ini.IsValue("space_costume"))
            {
                CostumeDescriptions? costumes = CostumeDescriptions.Get();
                if (!ini.IsValueEmpty(0) && ini.GetValueString(0).Length != 0)
                {
                    Bodypart? head = costumes.FindBodypart(HeadPart, ini.GetValueString(0));
                    if (head != null)
                    {
                        parameters.Costume.Head = head.GetNameCrc();
                    }
                    else
                    {
                        GameLog.Error($"space costume head {ini.GetValueString(0)} does not exist");
                    }
                }
                if (!ini.IsValueEmpty(1) && ini.GetValueString(1).Length != 0)
                {
                    Bodypart? body = costumes.FindBodypart(BodyPart, ini.GetValueString(1));
                    if (body != null)
                    {
                        parameters.Costume.Body = body.GetNameCrc();
                    }
                    else
                    {
                        GameLog.Error($"space costume body {ini.GetValueString(1)} does not exist");
                    }
                }
                for (uint valueIndex = 2; !ini.IsValueEmpty(valueIndex) && parameters.Costume.AccessoryCount < Costume.MaxAccessories; valueIndex++)
                {
                    AccessoryDescription? found = costumes.FindAccessory(ini.GetValueString(valueIndex));
                    if (found != null)
                    {
                        parameters.Costume.AddAccessory(found.GetNameCrc());
                    }
                    else
                    {
                        GameLog.Error($"space costume accessory {ini.GetValueString(valueIndex)} does not exist");
                    }
                }
                if (parameters.Costume.Body == 0)
                {
                    GameLog.Error($"space costume malformed {ini.GetValueString()}");
                }
            }
            else if (ini.IsValue("voice"))
            {
                parameters.VoiceId = NicknameId.Create(ini.GetValueText());
            }
            else if (ini.IsValue("comm_appr"))
            {
                CostumeDescriptions.Get().GetCostume(ini.GetValueString(), ref parameters.Costume);
            }
        }

        if (atmosphereRead && solarArchetype != null && solarArchetype.SolarRadius > parameters.AtmosphereRange)
        {
            GameLog.Error($"Solar with Archetype({solarArchetype.Nickname.GetString()}) is larger than atmosphere {FloatToInt(parameters.AtmosphereRange)}f in INI File({ini.GetFileName()})!");
        }
        if (solarArchetype == null)
        {
            GameLog.Error($"Solar with Nickname({parameters.Nickname.GetString()}) missing archetype in INI File({ini.GetFileName()})!");
            return;
        }
        if (parameters.Nickname.IsEmpty())
        {
            GameLog.Error($"Solar with Archetype({solarArchetype.Nickname.GetString()}) missing nickname in INI File({ini.GetFileName()})!");
            return;
        }
        parameters.Vibe = SolarReputations.Find(parameters.Nickname);
        if (parameters.Vibe == -1)
        {
            GameLog.Error($"Failed to read reputation information for solar({parameters.Nickname.GetString()})!");
            return;
        }
        if (loadout.IsEmpty())
        {
            loadout = solarArchetype.LoadoutId;
        }
        if (!loadout.IsEmpty() && loadout.GetId() != 0)
        {
            Loadout.Map? map = Loadout.Get(loadout.GetId());
            if (map != null)
            {
                parameters.Equipment.CopyFrom(map.Equipment);
            }
            else
            {
                GameLog.Error($"{parameters.Nickname.GetString()}: Unable to find [Loadout] {loadout.GetString()}.");
            }
        }
        if (!destructibleRead)
        {
            parameters.Destructible = solarArchetype.Destructible;
        }
    }

    public VisitFlags GetVisitValue()
    {
        return VisitValue;
    }

    public void SetVisitValue(VisitFlags visit)
    {
        VisitValue = visit;
    }

    public uint GetTradelaneSpaceName()
    {
        return TradelaneSpaceName;
    }

    public ref readonly IdString GetParentNickname()
    {
        return ref ParentNickname;
    }

    internal enum GateState
    {
        Opening = 0,
        Open = 1,
        AboutToClose = 2,
        Closing = 3,
        Closed = 4,
    }

    internal enum GateNotice
    {
        Opening = 0,
        Open = 1,
        Closing = 2,
        Closed = 3,
    }

    internal const float GateOpenTime = 10.0f;

    internal const float GateCloseDelay = 5.0f;

    internal const ObjectType DockableTypes = ObjectType.DockingRing | ObjectType.JumpGate | ObjectType.Station | ObjectType.AirlockGate | ObjectType.JumpHole | ObjectType.Capital | ObjectType.Mining;

    internal const ObjectType VisitedTypes = ObjectType.Sun | ObjectType.TradelaneRing;

    internal const int BodyPart = 0;

    internal const int HeadPart = 1;
}
