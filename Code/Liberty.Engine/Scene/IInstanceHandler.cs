using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public readonly record struct BoundingSphere(float Radius, Vector Center);

public interface IInstanceHandler
{
    BoundingSphere Bounds { get; set; }

    void InitializeInstance(EngineInstance instance);

    void CreateInstance();

    void DestroyInstance();

    void SetPosition(in Vector position);

    ref readonly Vector GetPosition();

    void SetOrientation(in Matrix3 orientation);

    ref readonly Matrix3 GetOrientation();

    void SetTransform(in Transform transform);

    ref readonly Transform GetTransform();

    bool JointChanged();
}
