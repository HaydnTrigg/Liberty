
namespace Liberty.Game.Common;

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

        public void update()
        {
            if (cobject.physical != null)
            {
                state.Update(cobject.physical);
            }
        }
    }
}

