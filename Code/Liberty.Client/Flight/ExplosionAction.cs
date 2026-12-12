using System.Collections.Generic;
using Liberty.Client.Common;
using static System.FormattableString;

namespace Liberty.Client.Flight;

public class ExplosionAction : ObjectAction
{
    internal const int ProcessShatter = 0;
    internal const int ProcessNone = 2;

    public ExplosionAction(Archetype.Explosion? explosion, ClientGameObject? @object, in Vector position)
    {
        _explosion = explosion;
        _object = @object;
        _position = position;
        _timeLeft = 0.0f;
        _elapsed = -1.0f;
        _lastElapsed = -1.0f;
        _timeLeft = SpaceRandom.Range(_explosion.LifetimeMin, _explosion.LifetimeMax);
        GoOff();
    }

    private bool Due(float time)
    {
        if (time >= 0.0f)
        {
            return _lastElapsed < time && _elapsed >= time;
        }
        return _timeLeft <= 0.0f && (_lastElapsed == -1.0f || _elapsed - _lastElapsed + _timeLeft > 0.0f);
    }

    private Archetype.Explosion? _explosion;
    private ClientGameObject? _object;
    private Vector _position;
    private float _timeLeft;
    private float _elapsed;
    private float _lastElapsed;

    public static ObjectAction? Create(Archetype.Explosion? explosion, ClientGameObject? @object, in Vector position)
    {
        return new ExplosionAction(explosion, @object, position);
    }

    internal static int RandomBelow(int count)
    {
        return GameRandom.Next(count);
    }

    internal static DebrisType? PickDebrisType(IEnumerable<Archetype.Explosion.Debris> types)
    {
        float roll = (float)SpaceRandom.NextFraction();
        float sum = 0.0f;
        Archetype.Explosion.Debris? picked = null;
        foreach (Archetype.Explosion.Debris type in types)
        {
            sum += type.Count;
            if (roll < sum)
            {
                picked = type;
                break;
            }
        }

        if (picked == null)
        {
            return DebrisType.GetDefault();
        }

        DebrisType? debrisType = DebrisType.Find(picked.Type.Id);
        if (debrisType == null)
        {
            GameLog.Warning($"Exploding: Couldn't find debris_type[{picked.Type.GetString()}]. using default.");
            return DebrisType.GetDefault();
        }
        return debrisType;
    }

    private void PushAll()
    {
        if (_explosion.Impulse <= 0.0f)
        {
            return;
        }

        ClientGameObject? player = Space.GetPlayer();
        if (player != null && player.GetId() != _object.GetId())
        {
            Push(player);
        }

        for (ClientGameObject? other = ObjectDatabase.First((int)ObjectKind.Object); other != null; other = other.Next)
        {
            Push(other);
        }
        for (ClientGameObject? other = ObjectDatabase.First((int)ObjectKind.DynamicAsteroid); other != null; other = other.Next)
        {
            Push(other);
        }
    }

    private void GoOff()
    {
        PushAll();

        if (_explosion.HullDamage > 0.0f || _explosion.EnergyDamage > 0.0f)
        {
            ClientGameObject? player = Space.GetPlayer();
            if (player != null && player.GetId() != _object.GetId())
            {
                float radius = 0.0f;
                Vector center = default;
                player.GetPhysicalRadius(ref radius, ref center);

                float reach = radius + _explosion.Radius;
                if ((_position - center).MagnitudeSquared() < reach * reach && HudDamageIndicator.Instance != null)
                {
                    HudDamageIndicator.Instance.AddExplosion(_position);
                }
            }
        }

        Update(0.0f);
    }

    public override bool Update(float seconds)
    {
        if (_object.IsVanished())
        {
            return false;
        }

        _lastElapsed = _elapsed;
        if (_elapsed == -1.0f)
        {
            _elapsed = seconds;
        }
        else
        {
            _elapsed += seconds;
        }
        _timeLeft -= seconds;

        foreach (Archetype.Explosion.Effect effect in _explosion.Effects)
        {
            if (Due(effect.Time))
            {
                Transform transform = new Transform(_object.GetOrientation(), _position);
                CreateEffectFactory.Basic.Create(effect.EffectId, transform, _object.GetVelocity(), null);
            }
        }

        if (_explosion.InnardsDebrisCount > 0.0f && Due(_explosion.InnardsDebrisStartTime))
        {
            ThrowInnards();
        }

        if (Due(-1.0f))
        {
            if (_explosion.Process != ProcessNone)
            {
                _object.SetVanished(true);
            }
            if (_explosion.Process == ProcessShatter)
            {
                BreakUp();
            }
        }

        return _timeLeft > 0.0f;
    }

    private void Push(ClientGameObject? target)
    {
        GameObject? targetObject = GameObject.Cast(target);
        Vector center = targetObject.GetCenterOfMass();

        if ((center - _position).MagnitudeSquared() < _explosion.Radius * _explosion.Radius)
        {
            Vector direction = center - _position;
            if (direction.MagnitudeSquared() != 0.0f)
            {
                direction.Normalize();
            }
            else
            {
                direction = RandomPoints.OnUnitSphere();
            }
            direction *= _explosion.Impulse;
            targetObject.AddImpulse(direction, _position);
        }
    }

    private void BreakUp()
    {
        List<GameObject> parts = [];
        DetachParts(_object.GetIndex(), (uint)_explosion.ChildPieceCount, parts);

        foreach (GameObject part in parts)
        {
            if (part.HierarchyRadius() <= 0.0f)
            {
                part.Release();
                continue;
            }

            DebrisType? type = PickDebrisType(_explosion.DebrisTypes);
            if (type == null)
            {
                continue;
            }

            if (part.Physical == null)
            {
                PhysicsSystem.CreateParameters parameters = new PhysicsSystem.CreateParameters();
                parameters.Mass = part.HierarchyRadius() * 200.0f;
                parameters.System = CurrentSystem.GetId();
                parameters.CollisionGroup = PhysicsSystem.GetCollisionGroup(GameObject.Cast(_object));
                PhysicsSystem.MakePhysicalBall(part, (float)(part.HierarchyRadius() * 0.65), parameters);
            }
            Debris.Create(part, type);

            Vector center = _object.GetCenterOfMass();
            Vector velocity = _object.GetVelocity();
            Vector direction = PhysicsSystem.GetCenterOfMass(part) - center;
            if (direction.Magnitude() < 0.0001)
            {
                direction = RandomPoints.OnUnitSphere();
            }
            float impulse = _explosion.DebrisImpulse;
            direction *= impulse / direction.Magnitude();
            direction += RandomPoints.InsideSphere(impulse * 0.25f);
            PhysicsSystem.AddToVelocity(part, velocity);
            part.AddImpulse(direction);
            PhysicsSystem.AddToLocalAngularVelocity(part, RandomPoints.InsideSphere(2.0f));
        }
    }

    private void DetachParts(int index, uint maxParts, List<GameObject> parts)
    {
        int child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
        if (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            while (child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
            {
                DetachParts(child, maxParts, parts);
                child = EngineHost.Engine.GetInstanceChildNext(index, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            }
            return;
        }

        int parent = EngineHost.Engine.GetInstanceParent(index);
        if (parent == global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }

        GameObject? part = (GameObject?)EngineHost.Engine.GetUserObject(index);
        GameObject? parentObject = (GameObject?)EngineHost.Engine.GetUserObject(parent);

        EngineHost.Engine.DestroyJoint(parent, index);
        if (part == parentObject)
        {
            if ((uint)parts.Count < maxParts)
            {
                part = GameObject.Alloc(GameObject.Class.ObjectMask);
                EngineHost.Engine.SetInstanceHandler(index, part);
                part.Open(parentObject.GetArchetype());
                parts.Add(part);
            }
            else
            {
                EngineHost.Engine.DestroyInstance(index);
            }
        }
        else if ((uint)parts.Count < maxParts)
        {
            if (part.AnimTechnique == GameObject.AnimAttached)
            {
                PhysicsSystem.DetachParameters parameters = new PhysicsSystem.DetachParameters();
                parameters.Mass = part.HierarchyRadius() * 200.0f;
                PhysicsSystem.Detach(part, parameters);
                part.EnableCollisions(true);
            }
            else
            {
                PhysicsSystem.DeactivatePhysics(part);
            }
            parts.Add(part);
        }
        else
        {
            part.Release();
        }
    }

    private void ThrowInnards()
    {
        float radius = GameObject.Cast(_object).HierarchyRadius();
        if (_explosion.InnardsDebrisRadius > 0.0f)
        {
            radius = _explosion.InnardsDebrisRadius;
        }

        int count = _explosion.InnardsDebrisObjects.Count;
        if (count <= 0)
        {
            GameLog.Error(
                Invariant($"[Explosion] {_explosion.Id.GetString()} has innards_debris_num = {(double)_explosion.InnardsDebrisCount:G6}, but has no 'innards_debris_object =' entries"));
            return;
        }

        for (int innardIndex = 0; innardIndex < _explosion.InnardsDebrisCount; innardIndex++)
        {
            IdString name = _explosion.InnardsDebrisObjects[RandomBelow(count)];
            Vector offset = RandomPoints.InsideSphere(radius);
            Vector position = offset + _position;
            Archetype.Root? archetype = Archetype.GetSimple(Archetype.GetSimpleId(name));
            DebrisType? type = PickDebrisType(_explosion.DebrisTypes);
            if (type == null || archetype == null)
            {
                continue;
            }

            GameObject? debris = GameObject.Cast(Debris.Create(archetype, type, position));
            PhysicsSystem.SetCollisionGroup(debris, PhysicsSystem.GetCollisionGroup(GameObject.Cast(_object)));
            MaterialHookups.HookUpInstance(debris.Index);

            Vector velocity = offset;
            velocity.Resize((float)(SpaceRandom.NextFraction() * (_explosion.DebrisImpulse * 2.0f)));
            velocity += _object.GetVelocity();
            PhysicsSystem.AddToVelocity(debris, velocity);
            PhysicsSystem.AddToLocalAngularVelocity(debris, RandomPoints.InsideSphere(5.0f));
        }
    }
}
