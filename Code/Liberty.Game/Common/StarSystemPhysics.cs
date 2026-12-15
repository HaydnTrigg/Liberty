using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class StarSystemPhysics : global::Liberty.Physics.World.IPhysicsWorldUser
{
    public SystemId SystemId;
    public readonly global::Liberty.Physics.World.PhysicsWorld World;
    public List<PhysicsSystem.CollisionEvent> Collisions = [];
    public SortedSet<GameObject> MovingObjects = new(GameObject.CreationOrder.Instance);
    public int StartupCount;
    public double UnsteppedTime;

    internal const double MaxTimeStep = 0.0999;

    internal const double MinTimeStep = 0.0051;

    bool global::Liberty.Physics.World.IPhysicsWorldUser.CanCollide(global::Liberty.Physics.World.IPhysicsObjectUser? first, global::Liberty.Physics.World.IPhysicsObjectUser? second)
    {
        return PhysicsSystem.CollisionFilter == null || PhysicsSystem.CollisionFilter((GameObject?)first, (GameObject?)second);
    }

    void global::Liberty.Physics.World.IPhysicsWorldUser.ObjectChanged(global::Liberty.Physics.World.IPhysicsObjectUser? user, global::Liberty.Physics.World.PhysicsObjectEvent objectEvent)
    {
        GameObject? @object = (GameObject?)user;
        switch (objectEvent)
        {
            case global::Liberty.Physics.World.PhysicsObjectEvent.Revived:
                if (@object != null)
                {
                    MovingObjects.Add(@object);
                }
                break;

            case global::Liberty.Physics.World.PhysicsObjectEvent.Frozen:
            case global::Liberty.Physics.World.PhysicsObjectEvent.Deleted:
                if (@object != null)
                {
                    MovingObjects.Remove(@object);
                }
                break;
        }
    }

    void global::Liberty.Physics.World.IPhysicsWorldUser.Collided(in global::Liberty.Physics.World.PhysicsCollision physicsCollision)
    {
        PhysicsSystem.CollisionEvent collision = new();
        collision.ObjectA = (GameObject?)physicsCollision.FirstUser;
        collision.ObjectB = (GameObject?)physicsCollision.SecondUser;
        if (collision.ObjectA != null && collision.ObjectB != null)
        {
            collision.PartA = physicsCollision.FirstPart;
            collision.PartB = physicsCollision.SecondPart;
            collision.Position = physicsCollision.Position;
            collision.Normal = physicsCollision.Normal;
            collision.Impulse = physicsCollision.Speed;
            Collisions.Add(collision);
        }
        if (Projectile.Cast(collision.ObjectA) is { } first)
        {
            first.RequiredPhysical.DisableSimulation();
            first.EnableCollisions(false);
        }
        if (Projectile.Cast(collision.ObjectB) is { } second)
        {
            second.RequiredPhysical.DisableSimulation();
            second.EnableCollisions(false);
        }
    }

    internal static void UpdateObject(GameObject @object)
    {
        Vector position;
        Quaternion rotation;
        @object.RequiredPhysical.GetTransform(out position, out rotation);
        @object.SetPosition(position);
        @object.SetOrientation(new Matrix3(rotation));
        if (@object.Index != -1)
        {
            float radius;
            Vector center;
            EngineHost.Engine.GetInstanceBoundingSphere(@object.Index, out radius, out center, recurse: false);
            EngineHost.Engine.SetInstanceBoundingSphere(@object.Index, radius, center, recurse: false);
            PhysicsSystem.UpdateJoints(@object.Index, @object);
        }
        SimpleObject? simple = SimpleObject.Cast(@object);
        if (simple != null)
        {
            simple.CachePhysicalProperties();
        }
    }

    public StarSystemPhysics(SystemId systemId)
    {
        this.SystemId = systemId;
        StartupCount = 0;
        UnsteppedTime = 0.0;

        global::Liberty.Physics.World.PhysicsWorldParameters worldParameters = new();
        worldParameters.SimulationRate = PhysicsSystem.PhysicalSimulationRate;
        worldParameters.MaxSpawnedMinDistances = PhysicsSystem.MaxSpawnedMinDistanceCount;
        worldParameters.MaxVelocity = PhysicsSystem.AnomalyLimitsMaxVelocity;
        worldParameters.MaxAngularVelocityPerPsi = PhysicsSystem.AnomalyLimitsMaxAngularVelocityPerPsi;
        worldParameters.Friction = PhysicsSystem.MaterialFriction;
        worldParameters.Elasticity = PhysicsSystem.MaterialElasticity;
        worldParameters.MinTimeBetweenCollisions = PhysicsSystem.MinTimeBetweenCollisions;
        worldParameters.LookAheadWorld[0] = PhysicsSystem.RangeManagerLookAheadTimeWorld;
        worldParameters.LookAheadWorld[1] = PhysicsSystem.RangeManagerLookAheadMaxRadiusWorld;
        worldParameters.LookAheadWorld[2] = PhysicsSystem.RangeManagerLookAheadMinDistanceWorld;
        worldParameters.LookAheadWorld[3] = PhysicsSystem.RangeManagerLookAheadMaxDistanceWorld;
        worldParameters.LookAheadWorld[4] = PhysicsSystem.RangeManagerLookAheadMinSecondsWorld;
        worldParameters.LookAheadIntra[0] = PhysicsSystem.RangeManagerLookAheadTimeIntra;
        worldParameters.LookAheadIntra[1] = PhysicsSystem.RangeManagerLookAheadMaxRadiusIntra;
        worldParameters.LookAheadIntra[2] = PhysicsSystem.RangeManagerLookAheadMinDistanceIntra;
        worldParameters.LookAheadIntra[3] = PhysicsSystem.RangeManagerLookAheadMaxDistanceIntra;
        worldParameters.LookAheadIntra[4] = PhysicsSystem.RangeManagerLookAheadMinSecondsIntra;
        World = global::Liberty.Physics.World.PhysicsWorld.Create(worldParameters, this);
    }

    public void CreatePolygon(GameObject @object, in global::Liberty.Physics.World.PhysicsBodyParameters bodyParameters)
    {
        Vector position = @object.GetPosition();
        Quaternion rotation = new Quaternion(@object.GetOrientation());
        @object.Physical = global::Liberty.Physics.World.PhysicsBody.CreatePolygon(World, @object.Multipart ?? throw new InvalidOperationException("The object has no physics shape."), bodyParameters, position, rotation, @object);
        @object.System = SystemId;
    }

    public global::Liberty.Physics.World.PhysicsBody CreateBall(in Vector position, in Matrix3 orientation, float radius, in global::Liberty.Physics.World.PhysicsBodyParameters bodyParameters, GameObject? @object)
    {
        Vector ballPosition = position;
        Quaternion rotation = new Quaternion(orientation);
        return global::Liberty.Physics.World.PhysicsBody.CreateBall(World, radius, bodyParameters, ballPosition, rotation, @object);
    }

    public void Update(float delta)
    {
        Collisions.Clear();
        if (!GameMode.IsSinglePlayer())
        {
            UnsteppedTime += delta;
            if (UnsteppedTime > MinTimeStep)
            {
                while (UnsteppedTime > MaxTimeStep)
                {
                    World.Simulate((float)MaxTimeStep);
                    UnsteppedTime -= MaxTimeStep;
                    foreach (GameObject @object in MovingObjects)
                    {
                        UpdateObject(@object);
                    }
                }
                if (UnsteppedTime > 1e-5f)
                {
                    World.Simulate((float)UnsteppedTime);
                }
                UnsteppedTime = 0.0;
            }
        }
        else
        {
            if (delta > MaxTimeStep)
            {
                delta = (float)MaxTimeStep;
            }
            World.Simulate(delta);
        }

        foreach (GameObject @object in MovingObjects)
        {
            UpdateObject(@object);
        }
    }

    public void GenerateCollisions(Beam beam, in Vector direction, float length)
    {
        string group = beam.CollisionGroup;
        Vector start = beam.GetLastPosition();
        if (PhysicsSystem.BulletLengthFudge * 0.5f < length)
        {
            length += PhysicsSystem.BulletLengthFudge;
            start = start - direction * PhysicsSystem.BulletLengthFudge * 0.5f;
        }

        Vector rayStart = start;
        Vector rayDirection = direction;
        global::Liberty.Physics.World.PhysicsBeamHit hit;
        if (!World.BeamHit(rayStart, rayDirection, length, group, out hit))
        {
            return;
        }

        PhysicsSystem.CollisionEvent collision = new();
        collision.ObjectA = (GameObject?)hit.User;
        collision.PartA = hit.Part;
        collision.ObjectB = beam;
        collision.PartB = 0;
        beam.SetPosition(start + direction * hit.Distance);
        collision.Position = beam.GetPosition();
        collision.Normal = hit.NormalWorldSpace;
        collision.Impulse = beam.GetVelocity() - hit.SurfaceSpeedWorldSpace;
        Collisions.Add(collision);
    }

    public int FindRayCollisions(in Vector rayStart, in Vector rayEnd, PhysicsSystem.RayHit[] hits)
    {
        int maxHits = hits.Length;
        Vector unitDirection = rayEnd - rayStart;
        float length = unitDirection.Magnitude();
        unitDirection = unitDirection / length;

        global::Liberty.Physics.World.PhysicsRayHit[] rayHits = new global::Liberty.Physics.World.PhysicsRayHit[maxHits];
        Vector start = rayStart;
        Vector direction = unitDirection;
        int count = World.RayHits(start, direction, length, rayHits);
        for (int hitIndex = 0; hitIndex < count; hitIndex++)
        {
            GameObject @object = PhysicsSystem.RequireGameObject(rayHits[hitIndex].User);
            hits[hitIndex].Object = @object;
            hits[hitIndex].Position = rayStart + unitDirection * rayHits[hitIndex].Distance;
            hits[hitIndex].Normal = @object.GetOrientation() * rayHits[hitIndex].NormalObjectSpace;
            hits[hitIndex].Part = rayHits[hitIndex].Part;
        }
        return count;
    }

    public int FindSphereCollisions(in Vector center, float radius, GameObject?[] objects)
    {
        int maxObjects = objects.Length;
        global::Liberty.Physics.World.IPhysicsObjectUser?[] users = new global::Liberty.Physics.World.IPhysicsObjectUser?[maxObjects];
        Vector sphereCenter = center;
        int count = World.GetObjectsInSphere(sphereCenter, radius, users);
        for (int objectIndex = 0; objectIndex < count; objectIndex++)
        {
            objects[objectIndex] = (GameObject?)users[objectIndex];
        }
        return count;
    }
}
