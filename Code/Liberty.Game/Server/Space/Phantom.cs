using System.Collections.Generic;

namespace Liberty.Game.Server.Space;

public static class Phantom
{
    public class Listener : PhysicsSystem.IPhantomCallback
    {
        public List<ObjectId> Entered = new();
        public List<ObjectId> Left = new();
        public ObjectTypeSet Types;
        public PhysicsSystem.Phantom? PhysicsHandle;
        public SystemId System;

        public virtual void Enter(GameObject @object)
        {
            SimpleObject? simple = @object as SimpleObject;
            if (simple != null && Types.Contains(simple.GetObjectType()))
            {
                Entered.Add(simple.GetId());
            }
        }

        public virtual void Leave(GameObject @object)
        {
            SimpleObject? simple = @object as SimpleObject;
            if (simple != null && Types.Contains(simple.GetObjectType()))
            {
                Left.Add(simple.GetId());
            }
        }
    }

    public static void Create(SystemId system, float radius, in Vector position, ObjectTypeSet types, ref Listener? phantom)
    {
        if (ServerModule.Current._phantomsUpdating)
        {
            return;
        }
        if (radius <= 0.0f || !system.IsValid)
        {
            return;
        }

        Phantom.Listener listener = new();
        PhysicsSystem.PhantomParameters parameters = new();
        parameters.Position = position;
        parameters.System = system;
        parameters.Unmovable = true;
        parameters.Callback = listener;
        listener.Types = types;
        listener.System = system;
        PhysicsSystem.CreatePhantom(parameters, radius, ref listener.PhysicsHandle);
        phantom = listener;
        ServerModule.Current._phantoms.Add(listener);
    }

    public static void Destroy(Listener? phantom)
    {
        if (ServerModule.Current._phantomsUpdating)
        {
            return;
        }

        int index = SpaceObjects.FindPhantom(phantom);
        if (index < 0)
        {
            return;
        }

        PhysicsSystem.DestroyPhantom(ServerModule.Current._phantoms[index].PhysicsHandle);
        ServerModule.Current._phantoms.RemoveAt(index);
    }

    public static void SetActive(Listener? phantom, bool active)
    {
        if (ServerModule.Current._phantomsUpdating)
        {
            return;
        }

        int index = SpaceObjects.FindPhantom(phantom);
        if (index < 0)
        {
            return;
        }
        PhysicsSystem.SetPhantomCollisionState(ServerModule.Current._phantoms[index].PhysicsHandle, active);
    }
}
