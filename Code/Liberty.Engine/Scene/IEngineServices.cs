using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public interface IEngineServices
{
    Transform GetTransform(nint instance);

    void GetBoundingSphere(nint instance, out float radius, out Vector center, bool recurse = true);

    void SetBoundingSphere(nint instance, float radius, Vector center, bool recurse = true);

    nint GetArchetype(nint instance);

    nint GetRoot(nint instance);

    nint GetParent(nint instance);

    nint GetChildNext(nint parent, nint previous, bool recurse = true);

    IInstanceUserObject? GetUserObject(nint instance);
}
