using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public interface IInstanceHandler
{
    void InitializeInstance(int instance);

    void CreateInstance(int instance);

    void DestroyInstance(int instance);

    void SetPosition(int instance, in Vector position);

    Vector GetPosition(int instance);

    void SetOrientation(int instance, in Matrix3 orientation);

    Matrix3 GetOrientation(int instance);

    void SetTransform(int instance, in Transform transform);

    Transform GetTransform(int instance);

    void GetCenteredRadius(int instance, out float radius, out Vector center);

    void SetCenteredRadius(int instance, float radius, in Vector center);

    void SetInstanceFlags(int instance, uint flags);

    uint GetInstanceFlags(int instance);

    bool JointChanged(int instance);
}
