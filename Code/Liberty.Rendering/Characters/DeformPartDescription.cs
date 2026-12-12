namespace Liberty.Rendering.Characters;

public class DeformPartDescription
{
    public int MeshCount { get; set; }

    public DeformPartMeshDescription[] Meshes { get; set; } = [];

    public string? FileName { get; set; }

    public DeformPartFlags Flags { get; set; }

    public uint DynamicLodCount { get; set; }
}
