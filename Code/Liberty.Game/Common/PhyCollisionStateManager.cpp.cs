
namespace Liberty.Game.Common;
using static Liberty.Game.Common.PhyCollisionStateManager_cpp;

public static partial class PhySys
{
    public partial class PhyCollisionStateManager
    {
        public PhyCollisionStateManager(CObject? @object)
        {
            cobject = @object;
            state = null;
            bool phantomPhysics = false;
            if (@object.get_archetype() is Archetype.Root arch)
            {
                phantomPhysics = arch.phantomPhysics;
            }
            state = new global::Liberty.Physics.PhysicsCollisionState(phantomPhysics);
        }

        protected virtual void Destruct()
        {
            state.Destroy(cobject.physical);
        }

        public void Delete() => Destruct();

        public void enable_collisions(bool enable, bool force)
        {
            if (cobject.physical != null)
            {
                state.Enable(cobject.physical, enable, force);
            }
        }

        public bool get_desired_collision_state()
        {
            return cobject.physical != null && state.Desired(cobject.physical);
        }

        public bool get_actual_collision_state()
        {
            return cobject.physical != null && state.Actual(cobject.physical);
        }

        public void update(float delta)
        {
            if (cobject.physical != null)
            {
                state.Update(cobject.physical, delta);
            }
        }

        public int get_intruding_cobjs(bool recurse, CheapSet<CObject?, object> intruders)
        {
            if (cobject.physical != null)
            {
                StdVector<object?> users = new(16);
                int count = state.Intruders(cobject.physical, users.data());
                if (count > users.size())
                {
                    users.resize(count);
                    count = state.Intruders(cobject.physical, users.data());
                }
                for (int i = 0; i < count; i++)
                {
                    CObject? other = (CObject?)users[i];
                    intruders.insert(recurse ? GetRoot(other) : other);
                }
            }
            return intruders.size();
        }
    }
}

internal static partial class PhyCollisionStateManager_cpp
{
}
