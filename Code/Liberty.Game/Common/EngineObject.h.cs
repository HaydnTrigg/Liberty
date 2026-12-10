
namespace Liberty.Game.Common;

public partial class EngineObject : global::Liberty.Engine.Scene.IInstanceHandler
{
    void global::Liberty.Engine.Scene.IInstanceHandler.InitializeInstance(int instance) => initialize_instance(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.CreateInstance(int instance) => create_instance(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.DestroyInstance(int instance) => destroy_instance(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetPosition(int instance, in Vector position) => set_position(instance, position);

    Vector global::Liberty.Engine.Scene.IInstanceHandler.GetPosition(int instance) => get_position(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetOrientation(int instance, in Matrix3 orientation) => set_orientation(instance, orientation);

    Matrix3 global::Liberty.Engine.Scene.IInstanceHandler.GetOrientation(int instance) => get_orientation(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetTransform(int instance, in Transform transform) => set_transform(instance, transform);

    Transform global::Liberty.Engine.Scene.IInstanceHandler.GetTransform(int instance) => get_transform(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = 0.0f;
        center = default;
        get_centered_radius(instance, ref radius, ref center);
    }

    void global::Liberty.Engine.Scene.IInstanceHandler.SetCenteredRadius(int instance, float radius, in Vector center) => set_centered_radius(instance, radius, center);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetInstanceFlags(int instance, uint flags) => set_instance_flags(instance, flags);

    uint global::Liberty.Engine.Scene.IInstanceHandler.GetInstanceFlags(int instance) => get_instance_flags(instance);

    bool global::Liberty.Engine.Scene.IInstanceHandler.JointChanged(int instance) => joint_changed(instance);

    protected virtual void Destruct()
    {

    }

    public void Delete() => Destruct();

    public int get_index()
    {
        return index;
    }

    public ref readonly Matrix3 get_orientation()
    {
        return ref transform.Orientation;
    }

    public ref readonly Vector get_position()
    {
        return ref transform.Translation;
    }

    public ref readonly Transform get_transform()
    {
        return ref transform;
    }

    public float get_radius()
    {
        return radius;
    }

    public void update_tree()
    {
        DALib.Engine.UpdateInstance(index, global::Liberty.Engine.Scene.EngineFlags.None, 0);
    }

    public void set_position(in Vector position)
    {
        transform.Translation = position;
    }

    public void set_orientation(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
    }

    public void set_transform(in Transform new_transform)
    {
        transform = new_transform;
    }

    private void set_centered_radius(float new_radius, in Vector new_center)
    {
        set_centered_radius(index, new_radius, new_center);
    }

    public int index;
    public Transform transform = Transform.Identity;
    public float radius;
    public Vector center;
    public uint flags;
}
