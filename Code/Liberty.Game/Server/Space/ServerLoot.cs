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

    public override void CreateCommonObject(Archetype.Root? archetype)
    {
        Link.CommonObject = GameObject.Alloc(GameObject.Class.Loot);
        Link.CommonObject.Open(archetype);
        archetype.CreateInstance(Link.CommonObject);
        EngineHost.Engine.UpdateInstance(Link.CommonObject.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public override void LinkCommonObject(uint id)
    {
    }

    public override bool Update(float delta)
    {
        if (!base.Update(delta))
        {
            return false;
        }

        Link.CommonObject.Update(delta, CommonSimpleObject().GetOwnerPlayer() == 0 ? UpdateFlags.Default : UpdateFlags.Dumb);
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
                iterator.Types = ObjectType.Ships;
                for (SpaceObject? @object = StarSystem.Traverse(iterator); @object != null; @object = StarSystem.Traverse(iterator))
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

    public override bool ObjectDestroyed(DestroyType type, uint killer)
    {
        ObjectDestroyedMessage message = new ObjectDestroyedMessage();
        message.Object = GetId();
        message.Killer = killer;
        message.System = StarSystem.GetId();
        message.Type = (uint)type;
        message.OwnerPlayer = 0;
        message.Position = GetPosition();
        Controllers.SendToAll((int)ControllerMessage.ObjectDestroyed, message);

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
            GameLog.Error($"ID(0x{GetId():X}) Arch({Link.CommonObject.GetArchetype().Nickname.GetString()}): Tried to apply damage of type {DamageList.DamageCauseToString()} within another damage callback.");
        }

        SetApplyingDamage(true);

        if (damage.DamageEntries.Count != 0)
        {
            Loot? loot = ObjectCast.To<Loot>(Link.CommonObject);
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
                    loot.SetContentsHitPoints(loot.ContentsArchetype().HitPoints);
                }
            }
            StarSystem.DamageApplied(this, damage);
        }

        if (damage.IsDestroyed() && !IgnoresDamage(damage) && !IsDead())
        {
            ObjectDestroyed(DestroyType.Fuse, damage.GetInflictorId());
        }

        SetApplyingDamage(false);
    }

    public void UpdateDecay(float delta)
    {
        Loot? loot = ObjectCast.To<Loot>(Link.CommonObject);
        Archetype.Equipment? contents = loot.ContentsArchetype();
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
        Archetype.Root? archetype = Link.CommonObject.GetArchetype();
        if (archetype.ExplosionArchetype.IsEmpty())
        {
            return;
        }

        Archetype.Explosion? explosion = Archetype.GetExplosion(archetype.ExplosionArchetype);
        if (IsDamagingExplosion(explosion))
        {
            ExplosionDamageEvent @event = new ExplosionDamageEvent();
            @event.SourceId = GetId();
            @event.Cause = DamageCause.Explosion;
            @event.Position = GetPosition();
            @event.Explosion = explosion;
            StarSystem.Explosion(@event);
        }
    }

    public void DropContents()
    {
        Loot? loot = ObjectCast.To<Loot>(Link.CommonObject);
        if (loot.GetArchetype().GetClassType() != Archetype.ClassType.CargoPod)
        {
            return;
        }

        uint units = loot.GetUnits();
        uint perLoot = loot.ContentsArchetype().UnitsPerContainer;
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
            launch.Contents = loot.ContentsArchetype();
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
            StarSystem.CreateLoot(GetId(), LootKind.Dropped, global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(drops), (uint)drops.Count);
        }
    }

    internal const float LootCheckTime = 3.0f;

    internal const float LootDropSpeed = 10.0f;

    internal const int MaxDropped = 5;
}
