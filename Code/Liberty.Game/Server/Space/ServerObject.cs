using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public abstract class ServerObject : LinkedSpaceObject
{
    public abstract void CreateCommonObject(Archetype.Root archetype);

    public abstract void LinkCommonObject(ObjectId id);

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

    public SimpleObject CommonSimpleObject()
    {
        return Link.CommonObject as SimpleObject ?? throw new InvalidOperationException("The server object is linked to no simple object.");
    }

    public StarSystem? GetSystem()
    {
        return StarSystem;
    }

    public StarSystem RequiredSystem => StarSystem ?? throw new InvalidOperationException("The server object is in no star system.");

    public global::System.Collections.Generic.List<ClientId> FlaggedFor = new();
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
        CommonSimpleObject().Release();
        base.Destruct();
    }

    public virtual bool ObjectDestroyed(DestroyType type, ObjectId killer)
    {
        CommonSimpleObject().SetHitPoints(0.0f);
        RequiredSystem.ObjectDestroyed(this, type);
        Kill();
        return true;
    }

    public virtual void Kill()
    {
        Dead = true;

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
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
            CommonSimpleObject().RemakePhysical(parameters, 0.0f);
        }

        if (!GameMode.IsSinglePlayer() && CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
        {
            PhysicsSystem.BeginRemoteControl(CommonSimpleObject(), CommonSimpleObject().GetPosition(), CommonSimpleObject().GetVelocity(),
                new Quaternion(CommonSimpleObject().GetOrientation()));
        }

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            CommonSimpleObject().Connect(system);
        }
    }

    public virtual void Disconnect(PhysicsSystem.CreateParameters? parameters)
    {
        SimpleObject @object = CommonSimpleObject();
        RequiredSystem.RemoveObject(@object.GetId());

        if (!GameMode.IsSinglePlayer() && CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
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

            parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(@object);
        }

        @object.UnmakePhysical();

        if (!GameMode.IsSinglePlayer() || CommonSimpleObject().GetOwnerPlayer() == ClientId.None)
        {
            CommonSimpleObject().Disconnect(StarSystem);
        }

        StarSystem = null;
    }

    public virtual void NotifyBehavior(ObjectId id)
    {
        EquippedObject? equippedObject = Link.CommonObject as EquippedObject;
        if (equippedObject == null)
        {
            return;
        }

        BehaviorManager? behavior = equippedObject.GetBehaviorInterface();
        if (behavior != null)
        {
            ObjectGoneEvent gone = new ObjectGoneEvent();
            gone.Gate = ObjectId.None;
            gone.GateType = ObjectType.None;
            gone.Ship = id;

            behavior.Receive(gone);
        }
    }

    public virtual bool Update(float delta)
    {
        return !IsDead();
    }

    public virtual void ProcessCollision(ObjectCollision collision)
    {
        if (collision.Other.GetId() == ObjectId.None || collision.Other.CommonSimpleObject().GetOwnerPlayer() != ClientId.None)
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
        RequiredSystem.ObjectCollision(collisionInfo, collision.Other);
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
        float radius = CommonSimpleObject().GetPhysicalRadius(ref center);
        int thirds = ExplosionThirds(explosion.Explosion, explosion.Position, center, radius);
        if (thirds == 0)
        {
            return;
        }

        float resistance = CommonSimpleObject().GetArchetype().ExplosionResistance;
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
        if (Link.CommonObject is SimpleObject simple && simple.GetRelativeHealth() < relativeHealth)
        {
            damage.AddDamageEntry(SubObjectIds.Root, simple.GetHitPoints(), DamageEntry.SubObjectFate.Alive);
        }
    }

    public virtual void ApplyDamageList(DamageList damage)
    {
        if (IsApplyingDamage())
        {
            GameLog.Error($"ID(0x{GetId():X}) Arch({CommonSimpleObject().GetArchetype().Nickname.GetString()}): Tried to apply damage of type {DamageList.DamageCauseToString()} within another damage callback.");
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
            RequiredSystem.DamageApplied(this, damage);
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

    public void SetFlag(ClientId client, bool flagged)
    {
        if (!flagged)
        {
            FlaggedFor.Remove(client);
        }
        else if (!FlaggedFor.Contains(client))
        {
            FlaggedFor.Add(client);
        }
    }

    public bool HasFlag(ClientId client)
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

    public override void AddFollowFollower(SpaceObject follower)
    {
    }

    public override void RemoveFollowFollower(SpaceObject? follower)
    {
    }

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, ClientId client)
    {
    }

    public override void JettisonCargo(ushort id, uint count, ClientId client)
    {
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, ClientId client)
    {
    }

    public override ObjectResult TractorSingle(ushort tractor, SpaceObject? @object, ClientId client)
    {
        return ObjectResult.NotSupported;
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, ClientId client)
    {
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, ClientId client)
    {
    }

    public override void ToggleItem(ushort id, bool active, ClientId client)
    {
    }

    public override void ToggleCruise(bool active, bool disrupted, ClientId client)
    {
    }

    public override void ToggleThrusters(bool active, ClientId client)
    {
    }

    public override ObjectResult UseItem(ushort id, uint count, ClientId client)
    {
        return ObjectResult.NotSupported;
    }

    public override void RequestEvent(ShipRequest type, ObjectId target, ObjectId nextRing, bool noTimeout, IRequestCallback? callback)
    {
    }

    public override void RequestCancel(ShipRequest type, ObjectId target)
    {
    }

    public override ObjectResult GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        return ObjectResult.NotSupported;
    }

    public override void StopTradelane()
    {
    }

    public override void RequestDockCancel(DockCancelReason reason)
    {
    }

    public override void ReportLaunchComplete(ObjectId from)
    {
    }

    public override void ReportJumpInComplete(SystemId system)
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

    public static bool IsDamagingExplosion([NotNullWhen(true)] Archetype.Explosion? explosion)
    {
        return explosion != null && explosion.Radius > 0.0001 &&
            (explosion.Impulse > 0.0001 || explosion.HullDamage > 0.0001 || explosion.EnergyDamage > 0.0001);
    }
}
