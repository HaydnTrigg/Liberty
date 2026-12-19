using Liberty.Rendering.Characters;

namespace Liberty.Client.Interface;

public class BodyPartDescription : DeformPartDescription
{
    public BodyPartDescription()
    {
        MeshCount = 0;
        Meshes = [];
        FileName = null;
        DynamicLodCount = uint.MaxValue;
    }

    public void CopyFrom(BodyPartDescription other)
    {
        MeshCount = other.MeshCount;
        Meshes = other.Meshes;
        FileName = other.FileName;
        SkipFirstLod = other.SkipFirstLod;
        SkipHighLods = other.SkipHighLods;
        DynamicLodCount = other.DynamicLodCount;
    }
}
