using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class LocalInstanceHandler : IInstanceHandler
{
    private Transform _transform = Transform.Identity;

    public BoundingSphere Bounds { get; set; }

    public void InitializeInstance(EngineInstance instance)
    {
        _transform = Transform.Identity;
        Bounds = default;
    }

    public void CreateInstance()
    {
    }

    public void DestroyInstance()
    {
    }

    public void SetPosition(in Vector position) => _transform.Translation = position;

    public ref readonly Vector GetPosition() => ref _transform.Translation;

    public void SetOrientation(in Matrix3 orientation) => _transform.Orientation = orientation;

    public ref readonly Matrix3 GetOrientation() => ref _transform.Orientation;

    public void SetTransform(in Transform transform) => _transform = transform;

    public ref readonly Transform GetTransform() => ref _transform;

    public bool JointChanged() => false;
}
