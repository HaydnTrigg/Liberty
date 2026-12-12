namespace Liberty.Game.Common;

public class EngineObject : global::Liberty.Engine.Scene.IInstanceHandler
{
    void global::Liberty.Engine.Scene.IInstanceHandler.InitializeInstance(int instance) => InitializeInstance(instance);

    void global::Liberty.Engine.Scene.IInstanceHandler.CreateInstance(int instance) => CreateInstance();

    void global::Liberty.Engine.Scene.IInstanceHandler.DestroyInstance(int instance) => DestroyInstance();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetPosition(int instance, in Vector position) => SetPosition(position);

    Vector global::Liberty.Engine.Scene.IInstanceHandler.GetPosition(int instance) => GetPosition();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetOrientation(int instance, in Matrix3 orientation) => SetOrientation(orientation);

    Matrix3 global::Liberty.Engine.Scene.IInstanceHandler.GetOrientation(int instance) => GetOrientation();

    void global::Liberty.Engine.Scene.IInstanceHandler.SetTransform(int instance, in Transform transform) => SetTransform(transform);

    Transform global::Liberty.Engine.Scene.IInstanceHandler.GetTransform(int instance) => GetTransform();

    void global::Liberty.Engine.Scene.IInstanceHandler.GetCenteredRadius(int instance, out float radius, out Vector center)
    {
        radius = 0.0f;
        center = default;
        GetCenteredRadius(ref radius, ref center);
    }

    void global::Liberty.Engine.Scene.IInstanceHandler.SetCenteredRadius(int instance, float radius, in Vector center) => SetCenteredRadius(radius, center);

    void global::Liberty.Engine.Scene.IInstanceHandler.SetInstanceFlags(int instance, uint flags) => SetInstanceFlags(flags);

    uint global::Liberty.Engine.Scene.IInstanceHandler.GetInstanceFlags(int instance) => GetInstanceFlags();

    bool global::Liberty.Engine.Scene.IInstanceHandler.JointChanged(int instance) => JointChanged();

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public int GetIndex()
    {
        return Index;
    }

    public float GetRadius()
    {
        return Radius;
    }

    public int Index;
    public Transform Transform = Transform.Identity;
    public float Radius;
    public Vector Center;
    public uint Flags;

    public EngineObject()
    {
        Index = -1;
        Transform = Transform.Identity;
        Radius = 0.0f;
        Center = new Vector(0.0f, 0.0f, 0.0f);
        Flags = 0;
    }

    protected virtual void InitializeInstance(int instance)
    {
        Index = instance;
    }

    protected virtual void CreateInstance()
    {
    }

    protected virtual void DestroyInstance()
    {
        Index = -1;
    }

    public virtual void SetPosition(in Vector position)
    {
        Transform.Translation = position;
    }

    public virtual ref readonly Vector GetPosition()
    {
        return ref Transform.Translation;
    }

    public virtual void SetOrientation(in Matrix3 orientation)
    {
        Transform.Orientation = orientation;
    }

    public virtual ref readonly Matrix3 GetOrientation()
    {
        return ref Transform.Orientation;
    }

    public virtual void SetTransform(in Transform newTransform)
    {
        Transform = newTransform;
    }

    public virtual ref readonly Transform GetTransform()
    {
        return ref Transform;
    }

    protected virtual void GetCenteredRadius(ref float radiusOut, ref Vector centerOut)
    {
        radiusOut = Radius;
        centerOut = Center;
    }

    protected virtual void SetCenteredRadius(float newRadius, in Vector newCenter)
    {
        Radius = newRadius;
        Center = newCenter;
    }

    protected virtual void SetInstanceFlags(uint newFlags)
    {
        Flags = newFlags;
    }

    protected virtual uint GetInstanceFlags()
    {
        return Flags;
    }

    protected virtual bool JointChanged()
    {
        return false;
    }
}
