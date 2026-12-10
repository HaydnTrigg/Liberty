
namespace Liberty.Game.Common;
using static Liberty.Game.Common.EngineObject_cpp;

public partial class EngineObject
{
    public EngineObject()
    {
        index = -1;
        transform = Transform.Identity;
        radius = 0.0f;
        center = new Vector(0.0f, 0.0f, 0.0f);
        flags = 0;
    }

    protected virtual void initialize_instance(int instance)
    {
        index = instance;
    }

    protected virtual void create_instance(int arg0)
    {

    }

    protected virtual void destroy_instance(int arg0)
    {
        index = -1;
    }

    protected virtual void set_position(int arg0, in Vector position)
    {
        transform.Translation = position;
    }

    protected virtual ref readonly Vector get_position(int arg0)
    {
        return ref transform.Translation;
    }

    protected virtual void set_orientation(int arg0, in Matrix3 orientation)
    {
        transform.Orientation = orientation;
    }

    protected virtual ref readonly Matrix3 get_orientation(int arg0)
    {
        return ref transform.Orientation;
    }

    protected virtual void set_transform(int arg0, in Transform new_transform)
    {
        transform = new_transform;
    }

    protected virtual ref readonly Transform get_transform(int arg0)
    {
        return ref transform;
    }

    protected virtual void get_centered_radius(int arg0, ref float radius_out, ref Vector center_out)
    {
        radius_out = radius;
        center_out = center;
    }

    protected virtual void set_centered_radius(int arg0, float new_radius, in Vector new_center)
    {
        radius = new_radius;
        center = new_center;
    }

    protected virtual void set_instance_flags(int arg0, uint new_flags)
    {
        flags = new_flags;
    }

    protected virtual uint get_instance_flags(int arg0)
    {
        return flags;
    }

    protected virtual bool joint_changed(int arg0)
    {
        return false;
    }

    private static Vector get_velocity_velocity = new(0.0f, 0.0f, 0.0f);

    protected virtual ref readonly Vector get_velocity(int arg0)
    {
        return ref get_velocity_velocity;
    }

    private static Vector get_angular_velocity_angular_velocity = new(0.0f, 0.0f, 0.0f);

    protected virtual ref readonly Vector get_angular_velocity(int arg0)
    {
        return ref get_angular_velocity_angular_velocity;
    }

    protected virtual void set_velocity(int arg0, in Vector arg1)
    {

    }

    protected virtual void set_angular_velocity(int arg0, in Vector arg1)
    {

    }
}

internal static partial class EngineObject_cpp
{
}
