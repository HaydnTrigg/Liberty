namespace Liberty.Rendering.Materials;

public interface IMeshEdges
{
    bool TryGetEdges(int faceGroup, out MeshEdges? edges);
}
