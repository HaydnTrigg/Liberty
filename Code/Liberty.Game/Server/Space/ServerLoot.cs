namespace Liberty.Game.Server.Space;

public class ServerLoot : ServerObject
{
    public ServerLoot()
    {
        CheckTimer = 0.0f;
        LifeLeft = 0.0f;
        DecayedHitPoints = 0.0f;
    }

    public float CheckTimer;

    public float LifeLeft;

    public float DecayedHitPoints;

    public override ObjectType GetObjectType()
    {
        return ObjectType.Loot;
    }

    public override void CreateCommonObject(Archetype.Root archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Loot);
        CommonSimpleObject().Open(archetype);
        archetype.CreateInstance(CommonSimpleObject());
        EngineHost.Engine.UpdateInstance(CommonSimpleObject().Index, 0.0f);
    }

    public override void LinkCommonObject(ObjectId id)
    {
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        CommonSimpleObject().Update(delta, CommonSimpleObject().GetOwnerPlayer() == ClientId.None ? UpdateLevel.Full : UpdateLevel.Dumb);
        UpdateDecay(delta);
        if (IsDead())
        {
            return false;
        }

        if (!IsInvulnerable())
        {
            CheckTimer += delta;
            LifeLeft -= delta;
            if (CheckTimer > LootCheckTime)
            {
                float radiusSquared = GameConstants.LootUnseenRadius * GameConstants.LootUnseenRadius;
                SpaceObjectDatabase.Iterator iterator = new SpaceObjectDatabase.Iterator();
                iterator.Node = null;
                iterator.List = null;
                iterator.Types = ObjectTypeSet.Ships;
                for (SpaceObject? @object = RequiredSystem.Traverse(iterator); @object != null; @object = RequiredSystem.Traverse(iterator))
                {
                    if (@object.IsPlayer() && (@object.GetPosition() - GetPosition()).MagnitudeSquared() < radiusSquared)
                    {
                        LifeLeft = GameConstants.LootUnseenLifeTime;
                    }
                }

                if (LifeLeft < 0.0f)
                {
                    ObjectDestroyed(DestroyType.Vanish, GetId());
                }
                else
                {
                    CheckTimer = 0.0f;
                }
            }
        }
        return !IsDead();
    }

    public override bool ObjectDestroyed(DestroyType type, ObjectId killer)
    {
        ObjectDestroyedMessage message = new ObjectDestroyedMessage();
        message.Object = GetId();
        message.Killer = killer;
        message.System = RequiredSystem.GetId();
        message.Type = type;
        message.OwnerPlayer = ClientId.None;
        message.Position = GetPosition();
        Controllers.SendToAll(message);

        base.ObjectDestroyed(type, killer);
        if (type == DestroyType.Fuse)
        {
            Explode();
            DropContents();
        }
        return true;
    }

    public override void ApplyDamageList(DamageList damage)
    {
        if (IsApplyingDamage())
        {
            GameLog.Error($"ID(0x{GetId():X}) Arch({CommonSimpleObject().GetArchetype().Nickname.GetString()}): Tried to apply damage of type {DamageList.DamageCauseToString()} within another damage callback.");
        }

        SetApplyingDamage(true);

        if (damage.DamageEntries.Count != 0)
        {
            Loot loot = (Loot)CommonSimpleObject();
            foreach (DamageEntry entry in damage.DamageEntries)
            {
                if (entry.SubObjectId == SubObjectIds.Root)
                {
                    ApplyDamageEntry(entry);
                }
                else if (entry.Health > 0.0f)
                {
                    loot.SetContentsHitPoints(entry.Health);
                }
                else
                {
                    loot.SetUnits(loot.GetUnits() - 1);
                    loot.SetContentsHitPoints(loot.RequiredContents.HitPoints);
                }
            }
            RequiredSystem.DamageApplied(this, damage);
        }

        if (damage.IsDestroyed() && !IgnoresDamage(damage) && !IsDead())
        {
            ObjectDestroyed(DestroyType.Fuse, damage.GetInflictorId());
        }

        SetApplyingDamage(false);
    }

    public void UpdateDecay(float delta)
    {
        Loot loot = (Loot)CommonSimpleObject();
        Archetype.Equipment? contents = loot.RequiredContents;
        if (contents.GetClassType() != Archetype.ClassType.Commodity)
        {
            return;
        }

        float loss = ((Archetype.Commodity)contents).GetDecayPerSecond() * delta;
        if (loss <= 0.0f)
        {
            return;
        }

        DecayedHitPoints += loss;
        if (DecayedHitPoints > contents.HitPoints)
        {
            if (loot.GetUnits() == 1)
            {
                ObjectDestroyed(DestroyType.Fuse, GetId());
                return;
            }

            {
                DamageList damage = new DamageList();
                damage.SetCause(DamageCause.Decay);
                damage.AddDamageEntry(SubObjectIds.Power, 0.0f, DamageEntry.SubObjectFate.Alive);
                ApplyDamageList(damage);
            }
            DecayedHitPoints -= contents.HitPoints;
        }
    }

    public void Explode()
    {
        Archetype.Root? archetype = CommonSimpleObject().GetArchetype();
        if (archetype.ExplosionArchetype.IsEmpty())
        {
            return;
        }

        Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
        if (IsDamagingExplosion(explosion))
        {
            ExplosionDamageEvent @event = new ExplosionDamageEvent { Explosion = explosion };
            @event.SourceId = GetId();
            @event.Cause = DamageCause.Explosion;
            @event.Position = GetPosition();
            RequiredSystem.Explosion(@event);
        }
    }

    public void DropContents()
    {
        Loot loot = (Loot)CommonSimpleObject();
        if (loot.GetArchetype().GetClassType() != Archetype.ClassType.CargoPod)
        {
            return;
        }

        uint units = loot.GetUnits();
        uint perLoot = loot.RequiredContents.UnitsPerContainer;
        if (units <= perLoot)
        {
            return;
        }

        global::System.Collections.Generic.List<LootLaunch> drops = new();
        IdMaker? idMaker = IdMaker.GetInstance();
        for (int count = 0; units > 0 && count < MaxDropped; count++)
        {
            LootLaunch launch = new();
            drops.Add(launch);
            launch.Id = idMaker.AllocateObjectId();
            launch.Contents = loot.RequiredContents;
            launch.ContentsHitPoints = loot.GetContentsHitPoints();
            launch.Units = units > perLoot ? perLoot : units;
            launch.Crate = launch.Contents.GetLootAppearance();
            launch.HitPoints = launch.Crate.HitPoints;
            launch.Position = GetPosition();
            launch.Orientation = GetOrientation();

            launch.Velocity = GetVelocity();
            double speed = GameRandom.NextSingle();
            launch.Velocity += RandomPoints.OnUnitSphere() * (float)(speed + speed) * LootDropSpeed;

            Vector spin = launch.Orientation.GetI() * (float)(GameRandom.NextSingle() * 0.8 - 0.4);
            launch.AngularVelocity = launch.Orientation.GetK() * (float)(GameRandom.NextSingle() * 0.8 - 0.4) + spin;

            units -= launch.Units;
        }

        if (drops.Count != 0)
        {
            RequiredSystem.CreateLoot(GetId(), LootKind.Dropped, global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(drops), (uint)drops.Count);
        }
    }

    internal const float LootCheckTime = 3.0f;

    internal const float LootDropSpeed = 10.0f;

    internal const int MaxDropped = 5;
}
