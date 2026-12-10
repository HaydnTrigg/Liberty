using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Alchemy;

public interface IFxMesh
{
    Transform Transform { get; set; }

    void Update(float seconds);

    void Render(IFxCamera camera);

    void Destroy();
}

public interface IFxMeshFactory
{
    IFxMesh? Create(int id, string? name, Vector position);
}

public sealed class FxRuntime
{
    public FxNodeLibrary? NodeLibrary { get; set; }

    public FxEffectLibrary? EffectLibrary { get; set; }

    public IFxMeshFactory? MeshFactory { get; set; }
}
