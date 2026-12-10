
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Behavior_cpp;

public partial class Behavior
{
    public Behavior(int type)
    {
        this.type = type;
        status = 2;
        result = 1;
        owner_id = 0;
        owner = null;
        state = null;
        db = null;
        dt = 0.0f;
        unknown29 = false;
        finished = false;
        directed = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual void activate()
    {
        activate_Own();
    }

    protected void activate_Own()
    {
        status = 1;
        result = 1;
        finished = false;
        dt = 0.0f;
    }

    public virtual void deactivate()
    {
        deactivate_Own();
    }

    protected void deactivate_Own()
    {
        if (mgr.pathfindManager is PathfindManager pathfind)
        {
            pathfind.target = 0;
        }
        unknown29 = false;
    }

    public virtual void update_afterburner(bool on)
    {
        bool cruise = false;
        bool charging = false;

        state.ship.get().is_cruise_active(ref cruise, ref charging);
        if (!cruise || charging)
        {
            if (on)
            {
                state.thrust.engage_afterburner(true);
                state.thrust.set_throttle(1.0f, charging ? 2 : 0);
            }
            else
            {
                state.thrust.engage_afterburner(false);
            }
        }
    }

    public virtual int check(float arg0)
    {
        return 2;
    }

    public virtual void update_slide_strafe_burst(StrafeDir dir)
    {
        state.thrust.set_strafe_dir(dir);
    }

    public void finish()
    {
        finished = true;
        directed = false;
    }

    public void set_avoidance(bool enable, int what)
    {
        mgr.pathfindManager.set_avoidance(enable, what);
    }
}

internal static partial class Behavior_cpp
{
}
