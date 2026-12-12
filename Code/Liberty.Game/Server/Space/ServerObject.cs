using System.Collections.Generic;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public abstract class ServerObject : LinkedSpaceObject
{
    public abstract void CreateCommonObject(Archetype.Root? archetype);

    public abstract void LinkCommonObject(uint id);

    public virtual bool IsApplyingDamage()
    {
        return ApplyingDamage;
    }

    public virtual bool IsPlayerProof()
    {
        return PlayerProof;
    }

    public virtual bool IsInvulnerable()
    {
        return Invulnerable;
    }

    public virtual float GetMaxHitPointsLoss()
    {
        return MaxHitPointsLoss;
    }

    public SimpleObject? CommonSimpleObject()
    {
        return ObjectCast.To<SimpleObject>(Link.CommonObject);
    }

    public StarSystem? GetSystem()
    {
        return StarSystem;
    }

    public global::System.Collections.Generic.List<uint> FlaggedFor = new();
    public double LastDamageTime;
    public StarSystem? StarSystem;
    public global::System.Collections.Generic.List<Invulnerability> Invulnerabilities = new();
    public bool Invulnerable;
    public bool PlayerProof;
    public float MaxHitPointsLoss;
    public bool Dead;
    public bool ApplyingDamage;
    public DamageList PendingDamage = new();

    public ServerObject()
    {
        LastDamageTime = 0.0;
        StarSystem = null;
        Invulnerable = false;
        PlayerProof = false;
        MaxHitPointsLoss = 1.0f;
        Dead = false;
        ApplyingDamage = false;
        PendingDamage.SetCause(DamageCause.Admin);
    }

    protected override void Destruct()
    {
        Link.CommonObject.Release();
        base.Destruct();
    }

    public virtual bool ObjectDestroyed(DestroyType type, uint killer)
    {
        CommonSimpleObject().SetHitPoints(0.0f);
        StarSystem.ObjectDestroyed(this, type);
        Kill();
        return true;
    }

    public virtual void Kill()
    {
        Dead = true;

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            CommonSimpleObject().Disconnect(StarSystem);
        }
    }

    public virtual bool IsDead()
    {
        return Dead;
    }

    public virtual void Connect(StarSystem? system, PhysicsSystem.CreateParameters? parameters)
    {
        StarSystem = system;
        if (parameters != null)
        {
            Link.CommonObject.RemakePhysical(parameters, 0.0f);
        }

        if (!GameMode.IsSinglePlayer() && CommonSimpleObject().GetOwnerPlayer() != 0)
        {
            PhysicsSystem.BeginRemoteControl(CommonSimpleObject(), Link.CommonObject.GetPosition(), Link.CommonObject.GetVelocity(),
                new Quaternion(Link.CommonObject.GetOrientation()));
        }

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            CommonSimpleObject().Connect(system);
        }
    }

    public virtual void Disconnect(PhysicsSystem.CreateParameters? parameters)
    {
        GameObject? @object = Link.CommonObject;
        StarSystem.RemoveObject(ObjectCast.To<SimpleObject>(@object).GetId());

        if (!GameMode.IsSinglePlayer() && CommonSimpleObject().GetOwnerPlayer() != 0)
        {
            PhysicsSystem.EndRemoteControl(CommonSimpleObject());
        }

        if (parameters != null)
        {
            parameters.Mass = @object.GetMass();
            parameters.HasInertia = true;
            parameters.MomentOfInertia = @object.GetMomentOfInertia();
            parameters.CollisionState = PhysicsSystem.GetCollisionState(@object);
            PhysicsSystem.GetDamping(@object, ref parameters.LinearDamping, ref parameters.AngularDamping);

            parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(@object)!;
        }

        @object.UnmakePhysical();

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == 0)
        {
            CommonSimpleObject().Disconnect(StarSystem);
        }

        StarSystem = null;
    }

    public virtual void NotifyBehavior(int id)
    {
        EquippedObject? equippedObject = ObjectCast.To<EquippedObject>(Link.CommonObject);
        if (equippedObject == null)
        {
            return;
        }

        BehaviorManager? behavior = equippedObject.GetBehaviorInterface();
        if (behavior != null)
        {
            ObjectGoneEvent data = new ObjectGoneEvent();
            data.Gate = 0;
            data.GateType = 0;
            data.Ship = (uint)id;

            BehaviorEvent message = new BehaviorEvent();
            message.Type = BehaviorMessage.ObjectGone;
            message.Data = data;
            behavior.Receive(message);
        }
    }

    public virtual bool Update(float delta)
    {
        return !IsDead();
    }

    public virtual void ProcessCollision(ObjectCollision collision)
    {
        if (collision.Other.GetId() == 0 || collision.Other.CommonSimpleObject().GetOwnerPlayer() != 0)
        {
            return;
        }

        Vector velocity = GetVelocity() - collision.Other.GetVelocity();
        float damage = Collision.ComputeDamage(velocity.Magnitude(), collision.Other.GetMass(), GetMass());

        ObjectCollisionInfo collisionInfo = default;
        collisionInfo.Attacker = GetId();
        collisionInfo.Target = collision.Other.GetId();
        collisionInfo.TargetSubObject = collision.OtherSubObject;
        collisionInfo.Damage = damage;
        StarSystem.ObjectCollision(collisionInfo, collision.Other);
    }

    public virtual void ProcessDamageHit(in DamageHit hit, DamageList damage)
    {
        if (hit.SubObject == SubObjectIds.Root || hit.SubObject == SubObjectIds.None)
        {
            DamageHull(hit.Damage, damage);
        }
    }

    public virtual void ProcessMunitionImpact(MunitionImpact impact, DamageList damage)
    {
        if (impact.SubObject == SubObjectIds.Root || impact.SubObject == SubObjectIds.None)
        {
            DamageHull(impact.Munition.HullDamage, damage);
        }
    }

    public virtual void ProcessExplosionDamage(ExplosionDamageEvent explosion, DamageList damage)
    {
        Vector center = default;
        float radius = Link.CommonObject.GetPhysicalRadius(ref center);
        int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
        if (thirds == 0)
        {
            return;
        }

        float resistance = Link.CommonObject.GetArchetype().ExplosionResistance;
        DamageHull(explosion.Explosion.HullDamage * resistance * (thirds / 3.0f), damage);
    }

    public virtual bool DamageHull(float damage, DamageList damageList)
    {
        if (damage == 0.0f)
        {
            return false;
        }

        float hitPoints = damageList.GetHitPointsLeft(SubObjectIds.Root);
        if (hitPoints < 0.0f)
        {
            hitPoints = CommonSimpleObject().GetHitPoints();
        }

        float newHitPoints = hitPoints;
        if (damage > 0.0f)
        {
            newHitPoints = hitPoints - damage > 0.0f ? hitPoints - damage : 0.0f;
        }
        else if (damage < 0.0f)
        {
            newHitPoints = 0.0f;
        }

        if (IgnoresDamage(damageList))
        {
            float maxHitPoints = CommonSimpleObject().GetMaxHitPoints();
            float minRelative = 1.0f - GetMaxHitPointsLoss();
            float scale = 1.0f / maxHitPoints;
            if (hitPoints * scale < minRelative)
            {
                newHitPoints = hitPoints;
            }
            else if (newHitPoints * scale < minRelative)
            {
                newHitPoints = minRelative * maxHitPoints;
            }
        }

        if (newHitPoints == hitPoints)
        {
            return false;
        }

        damageList.AddDamageEntry(SubObjectIds.Root, newHitPoints, DamageEntry.SubObjectFate.Alive);
        if (newHitPoints <= 0.0f)
        {
            damageList.SetDestroyed(true);
            return true;
        }
        return false;
    }

    public virtual void LimitDamage(DamageList damage, float relativeHealth)
    {
        SimpleObject? simple = CommonSimpleObject();
        if (simple != null && simple.GetRelativeHealth() < relativeHealth)
        {
            damage.AddDamageEntry(SubObjectIds.Root, simple.GetHitPoints(), DamageEntry.SubObjectFate.Alive);
        }
    }

    public virtual void ApplyDamageList(DamageList damage)
    {
        if (IsApplyingDamage())
        {
            GameLog.Error($"ID(0x{GetId():X}) Arch({Link.CommonObject.GetArchetype().Nickname.GetString()}): Tried to apply damage of type {DamageList.DamageCauseToString()} within another damage callback.");
        }

        SetApplyingDamage(true);

        if (damage.DamageEntries.Count != 0)
        {
            foreach (DamageEntry entry in damage.DamageEntries)
            {
                if (entry.SubObjectId == SubObjectIds.Root)
                {
                    ApplyDamageEntry(entry);
                }
            }
            StarSystem.DamageApplied(this, damage);
        }

        if (damage.IsDestroyed() && !IsDead() && !IgnoresDamage(damage))
        {
            ObjectDestroyed(DestroyType.Fuse, damage.GetInflictorId());
        }

        SetApplyingDamage(false);
    }

    public virtual void ApplyDamageEntry(in DamageEntry entry)
    {
        CommonSimpleObject().SetHitPoints(entry.Health);
    }

    public virtual void SetApplyingDamage(bool enable)
    {
        ApplyingDamage = enable;
        if (!enable && PendingDamage.DamageEntries.Count != 0)
        {
            DamageList damage = PendingDamage.Clone();
            PendingDamage.DamageEntries.Clear();
            ApplyDamageList(damage);
        }
    }

    public virtual bool IgnoresDamage(DamageList damage)
    {
        if (damage.GetCause() >= DamageCause.NonCombat)
        {
            return false;
        }
        return damage.IsInflictorAPlayer() ? IsPlayerProof() : IsInvulnerable();
    }

    public virtual void SetInvulnerability(in Invulnerability invulnerability)
    {
        Invulnerable = invulnerability.Invulnerable;
        PlayerProof = invulnerability.PlayerProof;
        MaxHitPointsLoss = invulnerability.MaxHitPointsLoss;

        bool add = true;
        foreach (ref Invulnerability entry in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(Invulnerabilities))
        {
            if (entry.Id == invulnerability.Id)
            {
                entry = invulnerability;
                add = false;
            }
            else
            {
                Invulnerable = Invulnerable || entry.Invulnerable;
                PlayerProof = PlayerProof || entry.PlayerProof;
                MaxHitPointsLoss = entry.MaxHitPointsLoss < MaxHitPointsLoss ? entry.MaxHitPointsLoss : MaxHitPointsLoss;
            }
        }

        if (add)
        {
            Invulnerabilities.Add(invulnerability);
        }
    }

    public virtual ObjectType GetObjectType()
    {
        return CommonSimpleObject().GetObjectType();
    }

    public virtual void SetRelativeHealth(float health)
    {
        PendingDamage.AddDamageEntry(SubObjectIds.Root, CommonSimpleObject().GetMaxHitPoints() * health, DamageEntry.SubObjectFate.Alive);
        if (health <= 0.0f)
        {
            PendingDamage.SetDestroyed(true);
        }

        if (!IsApplyingDamage())
        {
            DamageList damage = PendingDamage.Clone();
            PendingDamage.DamageEntries.Clear();
            ApplyDamageList(damage);
        }
    }

    public void SetFlag(uint client, int value)
    {
        if (value == 1)
        {
            if (!FlaggedFor.Contains(client))
            {
                FlaggedFor.Add(client);
            }
        }
        else if (value == 0)
        {
            FlaggedFor.Remove(client);
        }
    }

    public bool HasFlag(uint client)
    {
        return FlaggedFor.Contains(client);
    }

    public override void SetThrottle(float throttle)
    {
    }

    public override void SetAxisThrottle(in Vector throttle)
    {
    }

    public override void SetNudgeVector(in Vector nudge)
    {
    }

    public override void SetStrafeDirection(StrafeDirection direction)
    {
    }

    public override void SetFormationLeader(SpaceObject? leader)
    {
    }

    public override void SetFormationOffset(in Vector offset)
    {
    }

    public override void AddFormationFollower(SpaceObject? follower)
    {
    }

    public override void RemoveFormationFollower(SpaceObject? follower)
    {
    }

    public override int GetFormationFollowerCount()
    {
        return 0;
    }

    public override void SetFollowLeader(SpaceObject? leader)
    {
    }

    public override void SetFollowOffset(in Vector offset)
    {
    }

    public override void AddFollowFollower(SpaceObject? follower)
    {
    }

    public override void RemoveFollowFollower(SpaceObject? follower)
    {
    }

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, int client)
    {
    }

    public override void JettisonCargo(ushort id, uint count, uint client)
    {
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, int client)
    {
    }

    public override int TractorSingle(ushort tractor, SpaceObject? @object, int client)
    {
        return NotSupported;
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, int client)
    {
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, int client)
    {
    }

    public override void ToggleItem(ushort id, bool active, int client)
    {
    }

    public override void ToggleCruise(bool active, bool disrupted, int client)
    {
    }

    public override void ToggleThrusters(bool active, int client)
    {
    }

    public override int UseItem(ushort id, uint count, int client)
    {
        return NotSupported;
    }

    public override void RequestEvent(uint type, uint target, uint parameter, bool noTimeout, IRequestCallback? callback)
    {
    }

    public override void RequestCancel(uint type, uint target, uint parameter)
    {
    }

    public override int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        return NotSupported;
    }

    public override void StopTradelane()
    {
    }

    public override void RequestDockCancel(uint target)
    {
    }

    public override void ReportLaunchComplete(uint target)
    {
    }

    public override void ReportJumpInComplete(uint message)
    {
    }

    public static int ExplosionThirds(Archetype.Explosion explosion, in Vector position, in Vector center, float radius)
    {
        float rangeSquared = explosion.Radius * explosion.Radius;
        float distanceSquared = (position - center).MagnitudeSquared() - radius * radius;
        if (distanceSquared < 0.0f)
        {
            distanceSquared = 0.0f;
        }

        if (distanceSquared < rangeSquared * (1.0f / 9.0f))
        {
            return 3;
        }
        if (distanceSquared < rangeSquared * (4.0f / 9.0f))
        {
            return 2;
        }
        if (distanceSquared < rangeSquared)
        {
            return 1;
        }
        return 0;
    }

    public static bool IsDamagingExplosion(Archetype.Explosion? explosion)
    {
        return explosion != null && explosion.Radius > 0.0001 &&
            (explosion.Impulse > 0.0001 || explosion.HullDamage > 0.0001 || explosion.EnergyDamage > 0.0001);
    }

    internal const int NotSupported = -3;
}
