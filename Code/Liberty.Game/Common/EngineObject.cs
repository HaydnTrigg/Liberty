using System;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class EngineObject : IInstanceHandler
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public float GetRadius() => Radius;

    public EngineInstance? Instance;
    public EngineInstance RequiredInstance => Instance ?? throw new InvalidOperationException("The object has no engine instance.");
    public Transform Transform = Transform.Identity;
    public float Radius;
    public Vector Center;

    public EngineObject()
    {
        Transform = Transform.Identity;
        Radius = 0.0f;
        Center = new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual void InitializeInstance(EngineInstance instance) => Instance = instance;

    public virtual void CreateInstance()
    {
    }

    public virtual void DestroyInstance() => Instance = null;

    public virtual void SetPosition(in Vector position) => Transform.Translation = position;

    public virtual ref readonly Vector GetPosition() => ref Transform.Translation;

    public virtual void SetOrientation(in Matrix3 orientation) => Transform.Orientation = orientation;

    public virtual ref readonly Matrix3 GetOrientation() => ref Transform.Orientation;

    public virtual void SetTransform(in Transform newTransform) => Transform = newTransform;

    public virtual ref readonly Transform GetTransform() => ref Transform;

    public BoundingSphere Bounds
    {
        get => new(Radius, Center);
        set
        {
            Radius = value.Radius;
            Center = value.Center;
        }
    }

    public virtual bool JointChanged() => false;
}
