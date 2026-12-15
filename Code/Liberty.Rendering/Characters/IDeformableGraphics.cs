using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Characters;

public interface IDeformableGraphics
{
    IMaterial? FindMaterial(uint crc);

    bool ViewSpaceLights { get; }

    void SetModelView(in Transform modelView);

    void SetWorld(in Transform world);

    bool SelectVertices(DeformablePart part);

    void UpdateVertices(DeformablePart part, int count);

    bool SelectIndices(DeformablePart part);

    void UpdateIndices(DeformablePart part, int count);

    void ReleaseBuffers(DeformablePart part);

    void DrawFaceGroup(DeformablePart part, IMaterial material, MaterialContext context, int minVertex, int vertexCount, int startIndex,
        int indexCount);

    void DrawRigidPart();

    Visibility RenderInstance(IRenderCamera camera, int instance, float lodFraction, Meshes.RenderOptions options, IMaterial? material);
}
