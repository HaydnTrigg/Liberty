namespace Liberty.Game.Server.Space;

public static class Phantom
{
    public class Listener : PhysicsSystem.IPhantomCallback
    {
        public global::System.Collections.Generic.List<uint> Entered = new();
        public global::System.Collections.Generic.List<uint> Left = new();
        public ObjectType Types;
        public object? PhysicsHandle;
        public uint System;

        public virtual void Enter(GameObject? @object)
        {
            SimpleObject? simple = ObjectCast.To<SimpleObject>(@object);
            if (simple != null && (simple.GetObjectType() & Types) != 0)
            {
                Entered.Add(simple.GetId());
            }
        }

        public virtual void Leave(GameObject? @object)
        {
            SimpleObject? simple = ObjectCast.To<SimpleObject>(@object);
            if (simple != null && (simple.GetObjectType() & Types) != 0)
            {
                Left.Add(simple.GetId());
            }
        }
    }

    public static void Create(uint system, float radius, in Vector position, ObjectType types, ref object? phantom)
    {
        if (ServerModule.Current._phantomsUpdating)
        {
            return;
        }
        if (radius <= 0.0f || (system & ServerSpace.IdMask) == 0)
        {
            return;
        }

        global::Liberty.Game.Server.Space.Phantom.Listener listener = new();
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

    public static void Destroy(object? phantom)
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

    public static void SetActive(object? phantom, bool active)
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
