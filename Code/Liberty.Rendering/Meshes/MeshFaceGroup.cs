using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Rendering.Meshes;

public readonly record struct MeshFaceGroup(PrimitiveType PrimitiveType, MaterialBase? Material, MeshEdges Edges);
