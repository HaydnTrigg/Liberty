namespace Liberty.Client.Interface;

public class BodyPartDescription : global::Liberty.Rendering.Characters.DeformPartDescription
{
    public BodyPartDescription()
    {
        MeshCount = 0;
        Meshes = [];
        FileName = null;
        Flags = 0;
        DynamicLodCount = uint.MaxValue;
    }

    public void CopyFrom(BodyPartDescription other)
    {
        MeshCount = other.MeshCount;
        Meshes = other.Meshes;
        FileName = other.FileName;
        Flags = other.Flags;
        DynamicLodCount = other.DynamicLodCount;
    }
}
