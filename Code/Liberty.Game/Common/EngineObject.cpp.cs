
namespace Liberty.Game.Common;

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

    protected virtual void create_instance()
    {
    }

    protected virtual void destroy_instance()
    {
        index = -1;
    }

    public virtual void set_position(in Vector position)
    {
        transform.Translation = position;
    }

    public virtual ref readonly Vector get_position()
    {
        return ref transform.Translation;
    }

    public virtual void set_orientation(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
    }

    public virtual ref readonly Matrix3 get_orientation()
    {
        return ref transform.Orientation;
    }

    public virtual void set_transform(in Transform new_transform)
    {
        transform = new_transform;
    }

    public virtual ref readonly Transform get_transform()
    {
        return ref transform;
    }

    protected virtual void get_centered_radius(ref float radius_out, ref Vector center_out)
    {
        radius_out = radius;
        center_out = center;
    }

    protected virtual void set_centered_radius(float new_radius, in Vector new_center)
    {
        radius = new_radius;
        center = new_center;
    }

    protected virtual void set_instance_flags(uint new_flags)
    {
        flags = new_flags;
    }

    protected virtual uint get_instance_flags()
    {
        return flags;
    }

    protected virtual bool joint_changed()
    {
        return false;
    }
}

