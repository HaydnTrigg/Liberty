using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class BodyDescription : global::Liberty.Rendering.Characters.DeformDescription
{
    public const int MaxParts = 8;

    public BodyDescription(in Costume costume)
    {
        PartCount = 0;
        Parts = PartDescriptions;
        AddPart(CostumePart.Body, costume.Body);
        AddPart(CostumePart.Head, costume.Head);
        AddPart(CostumePart.LeftHand, costume.LeftHand);
        AddPart(CostumePart.RightHand, costume.RightHand);
    }

    public void AddPart(CostumePart type, uint id)
    {
        if (id != 0)
            Add(type, CostumeDescriptions.Required.GetPartMesh(type, id));
    }

    public void Add(CostumePart type, string? mesh)
    {
        if (PartCount < MaxParts)
        {
            int index = PartCount;
            PartCount++;
            if (type == CostumePart.Body && index != 0)
            {
                Shift();
                index = 0;
            }
            Set(index, mesh);
        }
    }

    public void Set(int index, string? mesh)
    {
        Meshes[index].Name = mesh ?? "";
        Meshes[index].Description.MeshParent = global::Liberty.Files.FileSystems.DataFolder.Files;
        Meshes[index].Description.MeshName = Meshes[index].Name;
        PartDescriptions[index].Meshes = [Meshes[index].Description];
        PartDescriptions[index].MeshCount = 1;
        PartDescriptions[index].FileName = null;
        PartDescriptions[index].SkipFirstLod = false;
        PartDescriptions[index].SkipHighLods = true;
    }

    public void Shift()
    {
        for (int partIndex = MaxParts - 1; partIndex > 0; partIndex--)
        {
            Meshes[partIndex].Name = Meshes[partIndex - 1].Name;
            Meshes[partIndex].Description.MeshParent = Meshes[partIndex - 1].Description.MeshParent;
            Meshes[partIndex].Description.MeshName = Meshes[partIndex - 1].Description.MeshName;
            Meshes[partIndex].Description.LodFraction = Meshes[partIndex - 1].Description.LodFraction;
            PartDescriptions[partIndex].CopyFrom(PartDescriptions[partIndex - 1]);
            PartDescriptions[partIndex].Meshes = [Meshes[partIndex].Description];
            Meshes[partIndex].Description.MeshName = Meshes[partIndex].Name;
        }
    }

    public global::Liberty.Rendering.Characters.DeformableObject? Create()
    {
        global::Liberty.Rendering.Characters.DeformableObject? handle = null;
        if (PartCount != 0)
        {
            ModelLibraries?[] libraries = new ModelLibraries?[MaxParts];
            for (int partIndex = 0; partIndex < PartCount; partIndex++)
                libraries[partIndex] = ModelLibraryRegister.Load(Parts[partIndex].Meshes[0].MeshName, true, -1);
            handle = RenderHost.Deformables.Create(Parts[..PartCount]);
            if (handle == null)
            {
                GameLog.Warning(
                    $"BodyDescription: failed to create deformable with {PartCount} parts");
                handle = null;
            }
            for (int partIndex = 0; partIndex < PartCount; partIndex++)
                ModelLibraryRegister.Release(ref libraries[partIndex]);
        }
        return handle;
    }

    public BodyPartDescription[] PartDescriptions = Arrays.New<BodyPartDescription>(8);

    public BodyPartMesh[] Meshes = Arrays.New<BodyPartMesh>(8);
}
