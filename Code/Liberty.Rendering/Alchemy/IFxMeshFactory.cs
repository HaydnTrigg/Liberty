using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

public interface IFxMeshFactory
{
    IFxMesh? Create(string? name, Vector position);
}
