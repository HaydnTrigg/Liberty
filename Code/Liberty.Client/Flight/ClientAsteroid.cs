using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public static class ClientAsteroid
{
    public class AsteroidCube
    {
        public SortedDictionary<uint, ClientGameObject> Asteroids = [];

        public AsteroidCube()
        {
        }

        protected virtual void Destruct()
        {
            foreach (ClientGameObject asteroid in Asteroids.Values)
            {
                asteroid.SetVanished(true);
            }
            Asteroids.Clear();
        }

        public void Delete() => Destruct();

        public void Update(CommonAsteroids.AsteroidMarker marker)
        {
            Asteroids.TryGetValue(marker.Id, out ClientGameObject? existing);
            if (marker.Active)
            {
                if (existing == null)
                {
                    MediumAsteroid asteroid = new MediumAsteroid();
                    Asteroids.Add(marker.Id, asteroid);
                    asteroid.FindCommonObject(marker.ObjectId);
                    asteroid.OnCreated();
                    asteroid.Mine = marker.InstantKill;
                    ObjectDatabase.Add(asteroid, false);
                }
                else
                {
                    GameLog.Warning("asteroid cube told to create asteroid that already exists");
                }
            }
            else if (existing != null)
            {
                existing.SetVanished(true);
                Asteroids.Remove(marker.Id);
            }
            else
            {
                GameLog.Warning("asteroid cube told to delete asteroid that does not exist");
            }
        }
    }

    public class MediumAsteroid : ClientGameObject
    {
        public MediumAsteroid() : base(ObjectKind.Asteroid)
        {
        }

        public bool Mine;

        public override bool FindCommonObject(ObjectId id)
        {
            ((ICommonObjectLink)this).SetCommonObject(GameObject.Find(id, GameObject.Class.Asteroid));
            return Link.CommonObject != null;
        }

        public override void HitByObject(CollisionContact collision, ushort subObject, ClientGameObject other)
        {
            if (Mine && Ship.Cast(other) != null)
            {
                Explode(collision.Position);
            }
            else
            {
                base.HitByObject(collision, subObject, other);
            }
        }

        public override void HitObject(ClientGameObject other, ushort otherSubObject)
        {
            if (Mine)
            {
                if (other.GetId() != ObjectId.None && (GameMode.IsSinglePlayer() || other.OwnerPlayer() == Player.ClientId))
                {
                    BadlandsCollisionInfo hit = default;
                    hit.Mine = GetId();
                    hit.Object = other.GetId();
                    ClientMain.Server.BadlandsCollision(hit);
                }
            }
            else
            {
                base.HitObject(other, otherSubObject);
            }
        }

        public override void Explode(Vector? position)
        {
            if (Actions.GetActionCount() != 0)
            {
                return;
            }
            if (Explosion == null)
            {
                GameLog.Warning("asteroid_mine told to explode but has no explosion archetype");
                return;
            }
            if (Explosion.Process != ExplosionProcess.None)
            {
                GameLog.Warning("Explosion process for asteroid should be set to none");
                return;
            }
            Actions.Add(ExplosionAction.Create(Explosion, this,
                position ?? GetPosition()));
        }
    }

    public class DynamicAsteroid : ClientGameObject
    {
        public DynamicAsteroid(DynamicAsteroidManager? owner) : base(ObjectKind.DynamicAsteroid)
        {
            Manager = owner;
            Alive = false;
            HasPosition = false;
            Alpha = 0.0f;
        }

        public override bool FindCommonObject(ObjectId id)
        {
            return false;
        }

        public void SetCollisions(bool enabled)
        {
            if (Link.CommonObject != null)
            {
                PhysicsSystem.SetCollisionState(RequiredCommonObject, enabled);
            }
        }

        public void SetStrength(float strength)
        {
            if (Effect.Effect != null)
            {
                Effect.Effect.SetStrength(strength);
            }
        }

        public DynamicAsteroidManager? Manager;
        public bool Alive;
        public bool HasPosition;
        public float Alpha;
        public EffectInstance Effect = new();

        protected override void Destruct()
        {
            Effect.Delete();
            base.Destruct();
        }

        public override ObjectResult QueryObjectType(ref ObjectType type)
        {
            type = ObjectType.Asteroid;
            return ObjectResult.Ok;
        }

        public override void MakeCommonObject(Archetype.Root archetype)
        {
            CreateCommonObject(GameObject.Class.DynamicAsteroid, archetype);
            RequiredCommonObject.Open(archetype);
        }

        public void Place(in Vector position, float maxVelocity, float maxAngularVelocity)
        {
            Matrix3 orientation = Matrix3.Identity;
            PhysicsSystem.BeamWithChildren(RequiredCommonObject, position, orientation, true);

            float x = (float)(SpaceRandom.NextFraction() * 2.0 - 1.0);
            float y = (float)(SpaceRandom.NextFraction() * 2.0 - 1.0);
            float z = (float)(SpaceRandom.NextFraction() * 2.0 - 1.0);
            Vector direction = default;
            direction.X = x > 0.0f ? x * x : -(x * x);
            direction.Y = y > 0.0f ? y * y : -(y * y);
            direction.Z = z > 0.0f ? z * z : -(z * z);
            direction *= maxVelocity;
            Vector currentVelocity = PhysicsSystem.GetVelocity(RequiredCommonObject);
            PhysicsSystem.AddToVelocity(RequiredCommonObject, direction - currentVelocity);

            Vector spin = PhysicsSystem.GetLocalAngularVelocity(RequiredCommonObject);
            float randomY = (float)SpaceRandom.NextFraction();
            float randomX = (float)SpaceRandom.NextFraction();
            Vector targetSpin = default;
            targetSpin.X = randomX * maxAngularVelocity * 2.0f - maxAngularVelocity;
            targetSpin.Y = randomY * maxAngularVelocity * 2.0f - maxAngularVelocity;
            targetSpin.Z = GameRandom.NextSingle(-maxAngularVelocity, maxAngularVelocity);
            PhysicsSystem.AddToLocalAngularVelocity(RequiredCommonObject, targetSpin - spin);

            SetStrength(0.0f);
        }

        public override void Collide(CollisionContact collision, ClientGameObject other, ushort otherSubObject)
        {
            other.HitByObject(collision, otherSubObject, this);
            if (!Alive)
            {
                return;
            }
            Projectile? projectile = Projectile.Cast(other);
            if (projectile == null)
            {
                return;
            }
            Explode(collision.Position);
            if (projectile.Owner != Player.ShipId || Manager == null)
            {
                return;
            }
            Universe.Zone? lootZone = Require(Manager.CommonField).GetLootableZone(Manager.CameraPosition);
            if (lootZone == null)
            {
                return;
            }
            CommonAsteroids.LootableZone? loot = lootZone.GetLootable();
            if (loot != null && SpaceRandom.NextFraction() < 1.0f / loot.DynamicLootDifficulty)
            {
                float minimum = (float)loot.DynamicLootCountMin;
                float range = loot.DynamicLootCountMax - minimum;
                float scale = Manager.InverseDensity;
                int count = FloatToInt(GameRandom.NextSingle() * scale * range + minimum + 0.5f);
                ClientMain.Server.MineAsteroid(CurrentSystem.GetId(), GetPosition(), new ArchetypeId(loot.DynamicLootContainer.Id),
                    new ArchetypeId(loot.DynamicLootCommodity.Id), (uint)count);
            }
        }

        public override void Explode(Vector? position)
        {
            Alive = false;
            SetCollisions(false);
            Effects.Remove(Effect);
            Vector point = position ?? GetPosition();
            if (Explosion != null)
            {
                if (Explosion.Process != ExplosionProcess.None)
                {
                    GameLog.Warning("Explosion process for dynamic asteroid should be set to NONE");
                    return;
                }
                Actions.Add(ExplosionAction.Create(Explosion, this, point));
            }
        }

        public void StartEffect(Archetype.Root archetype)
        {
            if (Effect.Alive())
            {
                GameLog.Warning("dynamic asteroid effect already created");
                Effects.Remove(Effect);
            }
            ArchetypeClient.DynamicAsteroid? clientArchetype = (ArchetypeClient.DynamicAsteroid?)archetype.ClientObject;
            if (clientArchetype != null && clientArchetype.HasParticleEffect)
            {
                Transform transform = Transform.Identity;
                CreateEffectFactory.Basic.Create(clientArchetype.ParticleEffect, this, GetIndex(), transform, Effect);
            }
        }
    }
}
