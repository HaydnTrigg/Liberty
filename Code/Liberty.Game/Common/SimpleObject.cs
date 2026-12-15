using System;
using System.Collections.Generic;
using static System.FormattableString;

namespace Liberty.Game.Common;

public abstract class SimpleObject : GameObject, IWatchable
{
    public class CreateParameters
    {
        public CreateParameters()
        {
            Id = ObjectId.None;
            ObjectDatabase = null;
            OwnerPlayer = ClientId.None;
            HitPoints = -1.0f;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Orientation = Matrix3.Identity;
        }

        public ObjectId Id;
        public SpaceObjectDatabase? ObjectDatabase;
        public ClientId OwnerPlayer;
        public float HitPoints;
        public Vector Position;
        public Matrix3 Orientation;
        public Vector Velocity;
        public Vector AngularVelocity;
    }

    public ref readonly ObjectId GetId()
    {
        return ref Id;
    }

    public ObjectType GetObjectType()
    {
        return Type;
    }

    public ClientId GetOwnerPlayer()
    {
        return OwnerPlayer;
    }

    public virtual bool IsTargetable()
    {
        return Targetable;
    }

    public SpaceObjectDatabase? GetObjectDatabase()
    {
        return ObjectDatabase;
    }

    public SpaceObjectDatabase RequiredObjectDatabase => ObjectDatabase ?? throw new InvalidOperationException("The object is in no object database.");

    public abstract void InitializePhysics(in Vector velocity, in Vector angularVelocity);

    public static SimpleObject? Cast(GameObject? @object)
    {
        return @object as SimpleObject;
    }

    public static SimpleObject? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    public bool Targetable { get; set; }
    public Universe.Zone? CurrentFlightZone;
    public float ZoneImmersionFactor;
    public SpaceObjectDatabase? ObjectDatabase;
    public ObjectId Id;
    public ClientId OwnerPlayer;
    public float HitPoints;
    public HashSet<string> DamagedHardpoints = [];
    public Vector PhysicalCenter;
    public float PhysicalRadius;
    public ObjectType Type;

    public WatchableState WatchableState { get; } = new();

    public SimpleObject(GameObject.Class objectClass) : base(objectClass)
    {
        IWatchable.Construct(this);
        Targetable = true;
        CurrentFlightZone = null;
        ZoneImmersionFactor = 0.0f;
        ObjectDatabase = null;
        Id = ObjectId.None;
        OwnerPlayer = ClientId.None;
        HitPoints = 0.0f;
        PhysicalCenter = new Vector(0.0f, 0.0f, 0.0f);
        PhysicalRadius = -1.0f;
        Type = ObjectType.None;
    }

    protected override void Destruct()
    {
        PhysicsSystem.SetCollisionState(this, false);
        IWatchable.Destruct(this);
        base.Destruct();
    }

    public virtual void Initialize(SimpleObject.CreateParameters parameters)
    {
        Id = parameters.Id;
        Connect(parameters.ObjectDatabase);
        OwnerPlayer = parameters.OwnerPlayer;
        if (parameters.HitPoints == -1.0f)
        {
            HitPoints = GetMaxHitPoints();
        }
        else if (parameters.HitPoints < 0.0f)
        {
            GameLog.Error(Invariant($"ARCH({GetArchetype().Nickname.GetString()}) ID(0x{Id:X}) SimpleObject.Initialize: Negative init_hit_pts ({parameters.HitPoints:F6})"));
            HitPoints = 0.5f;
        }
        else if (parameters.HitPoints > GetMaxHitPoints())
        {
            float maxHitPoints = GetArchetype().HitPoints;
            GameLog.Error(Invariant($"ARCH({GetArchetype().Nickname.GetString()}) ID(0x{Id:X}) SimpleObject.Initialize: init_hit_pts ({parameters.HitPoints:F6}) greater than max ({maxHitPoints:F6})"));
            HitPoints = maxHitPoints;
        }
        else
        {
            HitPoints = parameters.HitPoints;
        }
        SetPosition(parameters.Position);
        SetOrientation(parameters.Orientation);
        EngineHost.Engine.UpdateInstance(Index, 0.0f);
        InitializePhysics(parameters.Velocity, parameters.AngularVelocity);
    }

    public override void Open(Archetype.Root root)
    {
        base.Open(root);
        if (Type == ObjectType.None)
        {
            Type = GetArchetype().Type;
        }
    }

    protected void UpdateZones()
    {
        if (ObjectDatabase == null)
        {
            ZoneImmersionFactor = 0.0f;
            CurrentFlightZone = null;
            return;
        }

        Vector position = GetPosition();
        if (GameMode.IsMultiplayerServer() && OwnerPlayer != ClientId.None)
        {
            RemotePhysicsController? remote = Controller as RemotePhysicsController;
            if (remote != null)
            {
                if (((IRemotePhysicsSimulation)remote).GetSampleCount() == 0)
                {
                    CurrentFlightZone = null;
                    return;
                }
                position = ((IRemotePhysicsSimulation)remote).GetLatestUpdate();
            }
        }

        CurrentFlightZone = ObjectDatabase.RequiredSystem.FindFlightZone(position);
        if (CurrentFlightZone != null)
        {
            ZoneImmersionFactor = CurrentFlightZone.GetImmersion(position);
        }
        else
        {
            ZoneImmersionFactor = 0.0f;
        }
    }

    public float GetScannerInterference()
    {
        float interference = 0.0f;
        if (CurrentFlightZone != null)
        {
            float zoneInterference = CurrentFlightZone.GetInterference();
            if (zoneInterference > 0.0f)
            {
                interference = zoneInterference * ZoneImmersionFactor;
            }
        }
        return interference < 1.0f ? interference : 1.0f;
    }

    public override float GetPhysicalRadius(ref Vector center)
    {
        if (PhysicalRadius == -1.0f)
        {
            CachePhysicalProperties();
        }
        center = PhysicalCenter;
        return PhysicalRadius;
    }

    public override void BeamObject(in Vector position, in Matrix3 orientation, bool wake)
    {
        base.BeamObject(position, orientation, wake);
        CachePhysicalProperties();
    }

    public virtual void CachePhysicalProperties()
    {
        if (Physical != null)
        {
            PhysicalRadius = PhysicsSystem.GetBoundingRadius(this, false, ref PhysicalCenter);
        }
        else
        {
            EngineHost.Engine.GetInstanceBoundingSphere(Index, out PhysicalRadius, out PhysicalCenter);
            PhysicalCenter = Transform.RotateTranslate(PhysicalCenter);
        }
    }

    public override void UnmakePhysical()
    {
        base.UnmakePhysical();
    }

    public virtual StringId GetName()
    {
        return GetArchetype().IdsName;
    }

    public virtual void Connect(SpaceObjectDatabase? database)
    {
        ObjectDatabase = database;
    }

    public virtual void Disconnect(SpaceObjectDatabase? database)
    {
        if (ObjectDatabase == database)
        {
            ObjectDatabase = null;
        }
    }

    public float GetMaxHitPoints()
    {
        return GetArchetype().HitPoints;
    }

    public float GetHitPoints()
    {
        return HitPoints;
    }

    public virtual void SetHitPoints(float hitPoints)
    {
        HitPoints = hitPoints;
    }

    public float GetRelativeHealth()
    {
        return GetHitPoints() / GetMaxHitPoints();
    }

    public void SetOwnerPlayer(ClientId player)
    {
        OwnerPlayer = player;
    }
}
