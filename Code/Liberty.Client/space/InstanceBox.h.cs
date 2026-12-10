
namespace Liberty.Client;

public partial class InstanceBox
{
    public void set(int instance, in Transform frame, bool shields)
    {
        Vector center = default;
        float radius = get_instance_sphere(instance, ref center);
        min = frame.InverseRotateTranslate(center) - new Vector(radius, radius, radius);
        max = frame.InverseRotateTranslate(center) + new Vector(radius, radius, radius);
        add_children(instance, frame, shields);
    }

    public float get_instance_sphere(int instance, ref Vector center)
    {
        float radius = 0.0f;
        DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = DALib.Engine.GetTransform(instance).RotateTranslate(center);
        return radius;
    }

    public Vector get_center()
    {
        return (min + max) * 0.5f;
    }

    public float get_sphere(ref Vector center)
    {
        center = get_center();
        return (max - center).Magnitude();
    }

    public ref readonly Vector get_max()
    {
        return ref max;
    }

    public ref readonly Vector get_min()
    {
        return ref min;
    }

    public Vector max;
    public Vector min;
}
