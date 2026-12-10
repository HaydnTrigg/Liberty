using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public interface IEngineServices
{
    Transform GetTransform(nint instance);

    void GetBoundingSphere(nint instance, EngineFlags flags, out float radius, out Vector center);

    void SetBoundingSphere(nint instance, EngineFlags flags, float radius, Vector center);

    nint GetArchetype(nint instance);

    nint GetRoot(nint instance);

    nint GetParent(nint instance);

    nint GetChildNext(nint parent, EngineFlags flags, nint previous);

    uint GetFlags(nint instance);

    object? GetUserObject(nint instance);
}
