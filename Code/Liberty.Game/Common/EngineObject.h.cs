
namespace Liberty.Game.Common;

public partial class EngineObject : global::Liberty.Engine.Scene.IInstanceHandler
{
    void global::Liberty.Engine.Scene.IInstanceHandler.InitializeInstance(int instance) => initialize_instance(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.CreateInstance(int instance) => create_instance();

    void global::Liberty.Engine.Scene.IInstanceHandler.DestroyInstance(int instance) => destroy_instance();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetPosition(int instance, in Vector position) => set_position(position);

    Vector global::Liberty.Engine.Scene.IInstanceHandler.GetPosition(int instance) => get_position();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetOrientation(int instance, in Matrix3 orientation) => set_orientation(orientation);

    Matrix3 global::Liberty.Engine.Scene.IInstanceHandler.GetOrientation(int instance) => get_orientation();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetTransform(int instance, in Transform transform) => set_transform(transform);

    Transform global::Liberty.Engine.Scene.IInstanceHandler.GetTransform(int instance) => get_transform();

    void global::Liberty.Engine.Scene.IInstanceHandler.GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = 0.0f;
        center = default;
        get_centered_radius(ref radius, ref center);
    }

    void global::Liberty.Engine.Scene.IInstanceHandler.SetCenteredRadius(int instance, float radius, in Vector center) => set_centered_radius(radius, center);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetInstanceFlags(int instance, uint flags) => set_instance_flags(flags);

    uint global::Liberty.Engine.Scene.IInstanceHandler.GetInstanceFlags(int instance) => get_instance_flags();

    bool global::Liberty.Engine.Scene.IInstanceHandler.JointChanged(int instance) => joint_changed();

    protected virtual void Destruct()
    {

    }

    public void Delete() => Destruct();

    public int get_index()
    {
        return index;
    }

    public float get_radius()
    {
        return radius;
    }

    public int index;
    public Transform transform = Transform.Identity;
    public float radius;
    public Vector center;
    public uint flags;
}
