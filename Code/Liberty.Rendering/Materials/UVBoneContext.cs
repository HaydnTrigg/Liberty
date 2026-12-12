using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Materials;

public sealed class UVBoneContext
{
    public UVBone? UVBone;

    public Transform BoneTransform = Transform.Identity;

    public nint BoneInstance = -1;

    public IEngineServices? Engine;
}
