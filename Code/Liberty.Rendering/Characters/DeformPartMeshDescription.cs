using Liberty.Files.FileSystems;

namespace Liberty.Rendering.Characters;

public sealed class DeformPartMeshDescription
{
    public FileSystem? MeshParent { get; set; }

    public string? MeshName { get; set; }

    public float LodFraction { get; set; }
}
