using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Liberty.Engine.Scene;
using Liberty.Game.Common.Notifications;

namespace Liberty.Game.Common;

public class Solar : EquippedObject
{
    public new class CreateParameters : EquippedObject.CreateParameters
    {
        public IdString Nickname = new();
        public VisitState Visit;
        public IdString Parent = new();
        public bool Destructible;
        public bool Dynamic;
        public SystemId DestinationSystem;
        public IdString DestinationGate = new();
        public ObjectId PreviousRing;
        public ObjectId NextRing;
        public StringId TradelaneSpaceName;
        public float AtmosphereRange;
        public BaseId DockBase;
        public List<CacheString> ContinualAnimations = [];
    }

    public bool IsPlanetary()
    {
        return Type.IsPlanetary;
    }

    public bool IsSystemGate()
    {
        return Type == ObjectType.None || Type.IsGate;
    }

    public bool IsWaypoint()
    {
        return Type == ObjectType.Waypoint;
    }

    public bool IsLaneRing()
    {
        return Type == ObjectType.TradelaneRing;
    }

    public Archetype.Solar SolarArchetype()
    {
        return (Archetype.Solar)GetArchetype();
    }

    public SystemId GetDestinationSystem()
    {
        return JumpSystem;
    }

    public float GetAtmosphereRange()
    {
        return AtmosphereRange;
    }

    public ObjectId GetPreviousTradeRing()
    {
        return PreviousRing;
    }

    public ObjectId GetNextTradeRing()
    {
        return NextRing;
    }

    public new static Solar? Cast(GameObject? @object)
    {
        return @object as Solar;
    }

    public new static Solar? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public uint Nickname;
    public bool Destructible;
    public bool Dynamic;
    public float AtmosphereRange;
    public SystemId JumpSystem;
    public ObjectId JumpDestinationObject;
    public bool Activated;
    public ContinualAnimHandle GateAnimation = new();
    public GateState CurrentGateState;
    public float GateTimer;
    public List<ContinualAnimHandle> ContinualAnimations = [];
    public ObjectId PreviousRing;
    public ObjectId NextRing;
    public StringId TradelaneSpaceName;
    public VisitState VisitValue;
    public IdString ParentNickname = new();

    public Solar(GameObject.Class objectClass = GameObject.Class.Solar) : base(objectClass)
    {
        CurrentGateState = GateState.Closed;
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
        JumpDestinationObject = new ObjectId(parameters.DestinationGate.Id);
        PreviousRing = parameters.PreviousRing;
        NextRing = parameters.NextRing;
        TradelaneSpaceName = parameters.TradelaneSpaceName;
        AtmosphereRange = parameters.AtmosphereRange;
        VisitValue = parameters.Visit;
        ParentNickname = parameters.Parent;
        if (JumpSystem != SystemId.None)
        {
            ConfigureSystemGate(SolarArchetype().OpenAnimation.GetString());
        }

        Base = parameters.Base;
        DockTarget = parameters.DockBase;
        ObjectType type = GetObjectType();
        if (type.IsDockable && type != ObjectType.TradelaneRing && !parameters.DockBase.IsValid &&
            !GetDestinationSystem().IsValid)
        {
            Log.Error($"{parameters.Nickname.GetString()} is dockable, but doesn't have a valid base or system to go to ");
        }
        if (type is ObjectType.Sun or ObjectType.TradelaneRing)
        {
            SetVisitValue(VisitState.Seen);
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
        parameters.System = RequiredObjectDatabase.RequiredSystem.GetId();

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
            Log.Error("Missing physics object in Solar.CachePhysicalProperties");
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
        return GetArchetype().Mass;
    }

    protected void ConfigureSystemGate(string animation)
    {
        if (animation.Length == 0)
        {
            return;
        }
        GateAnimation.Handle = GetArchetype().GetScriptSet()?.CreateInstance(Instance, animation);
        if (GateAnimation.Handle == null)
        {
            Log.Error($"failed to find animation ({animation}) in object ({GetArchetype().Nickname.GetString()})");
        }
    }

    public override int Update(float delta, UpdateLevel level)
    {
        base.Update(delta, level);
        if (IsSystemGate())
        {
            UpdateSystemGate(delta);
        }
        return 0;
    }

    protected void UpdateSystemGate(float delta)
    {
        if (CurrentGateState == GateState.Opening)
        {
            GateTimer += delta;
        }
        else if (CurrentGateState == GateState.AboutToClose)
        {
            GateTimer -= delta;
        }
        else
        {
            GateTimer = 0.0f;
        }

        GateNotice notice;
        if (Activated)
        {
            switch (CurrentGateState)
            {
                case GateState.Closing:
                case GateState.Closed:
                    notice = GateNotice.Opening;
                    Notify(new SystemGateNotification(notice));
                    CurrentGateState = GateState.Opening;
                    GateTimer = 0.0f;
                    break;
                case GateState.Opening:
                    if (GateTimer > GateOpenTime)
                    {
                        CurrentGateState = GateState.Open;
                        notice = GateNotice.Open;
                        Notify(new SystemGateNotification(notice));
                    }
                    else if (GateAnimation.Handle != null)
                    {
                        GateAnimation.Handle?.Start();
                        AnimationDatabase.Add(GateAnimation.Handle);
                    }
                    break;
                case GateState.AboutToClose:
                    CurrentGateState = GateState.Open;
                    notice = GateNotice.Open;
                    Notify(new SystemGateNotification(notice));
                    break;
                default:
                    break;
            }
        }
        else
        {
            switch (CurrentGateState)
            {
                case GateState.Opening:
                case GateState.Open:
                    CurrentGateState = GateState.AboutToClose;
                    GateTimer = GateCloseDelay;
                    break;
                case GateState.AboutToClose:
                    if (GateTimer <= 0.0f)
                    {
                        if (GateAnimation.Handle != null)
                        {
                            GateAnimation.Handle?.Start(new() { Backwards = true });
                            AnimationDatabase.Add(GateAnimation.Handle);
                        }
                        notice = GateNotice.Closing;
                        Notify(new SystemGateNotification(notice));
                        CurrentGateState = GateState.Closing;
                    }
                    break;
                case GateState.Closing:
                    if (GateAnimation.Handle?.IsDone == true)
                    {
                        CurrentGateState = GateState.Closed;
                        notice = GateNotice.Closed;
                        Notify(new SystemGateNotification(notice));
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
                Log.Error("Solar.Activate: system gate index not 0");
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
        animation.Handle = SolarArchetype().GetScriptSet()?.CreateInstance(Instance, name);
        if (animation.Handle == null)
        {
            Log.Error($"failed to find animation ({name}) in object ({GetArchetype().Nickname.GetString()})");
        }
        else
        {
            ContinualAnimations.Insert(0, animation);
            animation.Handle?.Start(new() { Loop = true });
            AnimationDatabase.Add(animation.Handle);
        }
    }

    protected override Equip? AllocEquip(ushort id, Archetype.Equipment equipmentArchetype, bool temporary)
    {
        if (equipmentArchetype.GetClassType() == Archetype.ClassType.TradeLaneEquip)
        {
            return new TradeLaneEquip(this, id, (Archetype.TradeLaneEquip)equipmentArchetype, temporary);
        }
        return base.AllocEquip(id, equipmentArchetype, temporary);
    }

    public override void FlushAnimations()
    {
        foreach (ContinualAnimHandle animation in ContinualAnimations)
        {
            if (animation.Handle != null)
            {
                AnimationDatabase.Remove(animation.Handle);
            }
        }
        AnimationDatabase.Remove(GateAnimation.Handle);
        base.FlushAnimations();
    }

    private static readonly IniFields<Solar.CreateParameters> s_objectFields = new()
    {
        ["nickname"] = (parameters, ini) =>
        {
            parameters.Nickname = ini.GetValueString();
            parameters.Id = new ObjectId(parameters.Nickname.Id);
        },
        ["pos"] = (parameters, ini) => parameters.Position = ini.GetVector(),
        ["rotate"] = (parameters, ini) => parameters.Orientation = OrientationMatrices.FromEulerAngles(ini.GetVector()),
        ["spin"] = (parameters, ini) => parameters.AngularVelocity = ini.GetVector(),
        ["visit"] = (parameters, ini) => parameters.Visit = (VisitState)ini.GetValueInt(0),
        ["parent"] = (parameters, ini) => parameters.Parent = ini.GetValueString(),
        ["goto"] = (parameters, ini) =>
        {
            parameters.DestinationSystem = Universe.GetSystemId(ini.GetValueString(0));
            if (!parameters.DestinationSystem.IsValid)
            {
                Log.Error($"Jumpgate has invalid destination: {ini.GetValueString(0)}");
            }
            parameters.DestinationGate = ini.GetValueString(1);
        },
        ["base"] = (parameters, ini) =>
        {
            string? name = ini.GetValueString();
            parameters.Base = Universe.GetBaseId(name);
            if (parameters.Base == BaseId.None)
            {
                Log.Error($"Could not find base {name} for solar object.");
            }
        },
        ["dock_with"] = (parameters, ini) =>
        {
            string? name = ini.GetValueString();
            parameters.DockBase = Universe.GetBaseId(name);
            if (parameters.DockBase == BaseId.None)
            {
                Log.Error($"Could not find docking target {name} for solar object.");
            }
        },
        ["anim"] = (parameters, ini) => parameters.ContinualAnimations.Add(new CacheString(ini.GetValueString())),
        ["prev_ring"] = (parameters, ini) => parameters.PreviousRing = ObjectId.FromNickname(ini.GetValueText()),
        ["next_ring"] = (parameters, ini) => parameters.NextRing = ObjectId.FromNickname(ini.GetValueText()),
        ["tradelane_space_name"] = (parameters, ini) => parameters.TradelaneSpaceName = (StringId)ini.GetValueInt(0),
        ["space_costume"] = (parameters, ini) =>
        {
            CostumeDescriptions costumes = CostumeDescriptions.Required;
            if (!ini.IsValueEmpty(0) && ini.GetValueString(0).Length != 0)
            {
                Bodypart? head = costumes.FindBodypart(CostumePart.Head, ini.GetValueString(0));
                if (head != null)
                {
                    parameters.Costume.Head = head.GetNameCrc();
                }
                else
                {
                    Log.Error($"space costume head {ini.GetValueString(0)} does not exist");
                }
            }
            if (!ini.IsValueEmpty(1) && ini.GetValueString(1).Length != 0)
            {
                Bodypart? body = costumes.FindBodypart(CostumePart.Body, ini.GetValueString(1));
                if (body != null)
                {
                    parameters.Costume.Body = body.GetNameCrc();
                }
                else
                {
                    Log.Error($"space costume body {ini.GetValueString(1)} does not exist");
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
                    Log.Error($"space costume accessory {ini.GetValueString(valueIndex)} does not exist");
                }
            }
            if (parameters.Costume.Body == 0)
            {
                Log.Error($"space costume malformed {ini.GetValueString()}");
            }
        },
        ["voice"] = (parameters, ini) => parameters.VoiceId = NicknameId.Create(ini.GetValueText()),
        ["comm_appr"] = (parameters, ini) => CostumeDescriptions.Required.GetCostume(ini.GetValueString(), ref parameters.Costume),
    };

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
                    Log.Warning($"Archetype \"{archetypeName.GetString()}\" not found while reading Solar object \"{parameters.Nickname.GetString()}\"");
                    return;
                }
                solarArchetype.GetUndamagedCollisionGroupList(parameters.CollisionGroups);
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
            else if (ini.IsValue("destructible"))
            {
                destructibleRead = true;
                parameters.Destructible = ini.GetValueBool(0);
            }
            else
            {
                s_objectFields.Read(ini, parameters);
            }
        }

        if (atmosphereRead && solarArchetype != null && solarArchetype.SolarRadius > parameters.AtmosphereRange)
        {
            Log.Error($"Solar with Archetype({solarArchetype.Nickname.GetString()}) is larger than atmosphere {FloatToInt(parameters.AtmosphereRange)}f in INI File({ini.FileName})!");
        }
        if (solarArchetype == null)
        {
            Log.Error($"Solar with Nickname({parameters.Nickname.GetString()}) missing archetype in INI File({ini.FileName})!");
            return;
        }
        if (parameters.Nickname.IsEmpty())
        {
            Log.Error($"Solar with Archetype({solarArchetype.Nickname.GetString()}) missing nickname in INI File({ini.FileName})!");
            return;
        }
        parameters.Vibe = SolarReputations.Find(parameters.Nickname);
        if (parameters.Vibe == -1)
        {
            Log.Error($"Failed to read reputation information for solar({parameters.Nickname.GetString()})!");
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
                Log.Error($"{parameters.Nickname.GetString()}: Unable to find [Loadout] {loadout.GetString()}.");
            }
        }
        if (!destructibleRead)
        {
            parameters.Destructible = solarArchetype.Destructible;
        }
    }

    public void SetVisitValue(VisitState visit)
    {
        VisitValue = visit;
    }

    public ref readonly IdString GetParentNickname()
    {
        return ref ParentNickname;
    }

    public enum GateState
    {
        Opening,
        Open,
        AboutToClose,
        Closing,
        Closed,
    }

    public enum GateNotice
    {
        Opening,
        Open,
        Closing,
        Closed,
    }

    internal const float GateOpenTime = 10.0f;

    internal const float GateCloseDelay = 5.0f;
}
