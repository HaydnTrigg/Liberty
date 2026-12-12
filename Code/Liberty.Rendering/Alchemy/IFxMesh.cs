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
