using System.Collections.Generic;
using static System.FormattableString;

namespace Liberty.Game.Common;

public abstract class SimpleObject : GameObject, IWatchable
{
    public class CreateParameters
    {
        public CreateParameters()
        {
            Id = 0;
            ObjectDatabase = null;
            OwnerPlayer = 0;
            HitPoints = -1.0f;
            Position = new Vector(0.0f, 0.0f, 0.0f);
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
            AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
            Orientation = Matrix3.Identity;
        }

        public uint Id;
        public SpaceObjectDatabase? ObjectDatabase;
        public uint OwnerPlayer;
        public float HitPoints;
        public Vector Position;
        public Matrix3 Orientation;
        public Vector Velocity;
        public Vector AngularVelocity;
    }

    public ref readonly uint GetId()
    {
        return ref Id;
    }

    public ObjectType GetObjectType()
    {
        return Type;
    }

    public uint GetOwnerPlayer()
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

    public abstract void InitializePhysics(in Vector velocity, in Vector angularVelocity);

    public new static SimpleObject? Cast(GameObject? @object)
    {
        return @object != null && (@object.ObjectClass & GameObject.Class.SimpleMask) == GameObject.Class.SimpleMask ? (SimpleObject)@object : null;
    }

    public new static SimpleObject? Cast(ICommonObjectLink? @base)
    {
        return @base != null ? Cast(@base.CommonObject) : null;
    }

    private byte _flags;
    public bool Targetable { get => ((_flags >> 0) & 0x1) != 0; set => _flags = (byte)((_flags & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public Universe.Zone? CurrentFlightZone;
    public float ZoneImmersionFactor;
    public SpaceObjectDatabase? ObjectDatabase;
    public uint Id;
    public uint OwnerPlayer;
    public float HitPoints;
    public HashSet<string?> DamagedHardpoints = [];
    public Vector PhysicalCenter;
    public float PhysicalRadius;
    public ObjectType Type;

    public WatchableState WatchableState { get; } = new();

    public SimpleObject(GameObject.Class objectClass = GameObject.Class.SimpleMask) : base(objectClass)
    {
        IWatchable.Construct(this);
        Targetable = true;
        CurrentFlightZone = null;
        ZoneImmersionFactor = 0.0f;
        ObjectDatabase = null;
        Id = 0;
        OwnerPlayer = 0;
        HitPoints = 0.0f;
        PhysicalCenter = new Vector(0.0f, 0.0f, 0.0f);
        PhysicalRadius = -1.0f;
        Type = 0;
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
            GameLog.Error(Invariant($"ARCH({GetArchetype()!.Nickname.GetString()}) ID(0x{Id:X}) SimpleObject.Initialize: Negative init_hit_pts ({parameters.HitPoints:F6})"));
            HitPoints = 0.5f;
        }
        else if (parameters.HitPoints > GetMaxHitPoints())
        {
            float maxHitPoints = archetype!.HitPoints;
            GameLog.Error(Invariant($"ARCH({GetArchetype()!.Nickname.GetString()}) ID(0x{Id:X}) SimpleObject.Initialize: init_hit_pts ({parameters.HitPoints:F6}) greater than max ({maxHitPoints:F6})"));
            HitPoints = maxHitPoints;
        }
        else
        {
            HitPoints = parameters.HitPoints;
        }
        SetPosition(parameters.Position);
        SetOrientation(parameters.Orientation);
        EngineHost.Engine.UpdateInstance(Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        InitializePhysics(parameters.Velocity, parameters.AngularVelocity);
    }

    public override void Open(Archetype.Root? root)
    {
        base.Open(root);
        if (Type == 0)
        {
            Type = archetype!.Type;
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
        if (GameMode.IsMultiplayerServer() && OwnerPlayer != 0)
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

        CurrentFlightZone = ObjectDatabase.GetSystem()!.FindFlightZone(position);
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
            EngineHost.Engine.GetInstanceBoundingSphere(Index, global::Liberty.Engine.Scene.EngineFlags.None, out PhysicalRadius, out PhysicalCenter);
            PhysicalCenter = Transform.RotateTranslate(PhysicalCenter);
        }
    }

    public override void UnmakePhysical()
    {
        base.UnmakePhysical();
    }

    public virtual uint GetName()
    {
        return archetype!.IdsName;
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
        return archetype!.HitPoints;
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

    public void SetOwnerPlayer(uint player)
    {
        OwnerPlayer = player;
    }
}
