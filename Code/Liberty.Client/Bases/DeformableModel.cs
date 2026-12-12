using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class DeformableModel
{
    public global::Liberty.Rendering.Characters.DeformableObject? Deformable;
    public int[] Lods = new int[4];
    public float[][] Distances = Arrays.Jagged<float>(4, 16);
    public DetailSwitchTable?[] Tables = new DetailSwitchTable?[4];

    public void CopyFrom(DeformableModel other)
    {
        Deformable = other.Deformable;
        global::System.Array.Copy(other.Lods, Lods, Lods.Length);
        for (int partIndex = 0; partIndex < Distances.Length; partIndex++)
        {
            global::System.Array.Copy(other.Distances[partIndex], Distances[partIndex], Distances[partIndex].Length);
        }
        global::System.Array.Copy(other.Tables, Tables, Tables.Length);
    }

    public const int PartCount = 4;

    public const int LodCount = 16;

    public static void ReleaseShared()
    {
        DeformableModel.Shared().Release();
    }

    internal static DeformableModel? s_shared;

    internal static DeformableModel Shared()
    {
        s_shared ??= new DeformableModel();
        return s_shared;
    }

    public void Load(Bodypart?[] parts)
    {
        int dynamicLods = 2;
        global::Liberty.Rendering.Characters.DeformPartFlags flags = 0;
        if (RtcSlider.IsEnabled("low_character_lod"))
        {
            flags = global::Liberty.Rendering.Characters.DeformPartFlags.SkipFirstLod;
            dynamicLods = 3;
        }

        global::Liberty.Rendering.Characters.DeformPartDescription[] partDescriptions = Arrays.New<global::Liberty.Rendering.Characters.DeformPartDescription>(PartCount);
        foreach (global::Liberty.Rendering.Characters.DeformPartDescription partDescription in partDescriptions)
        {
            partDescription.MeshCount = 0;
            partDescription.Meshes = [];
            partDescription.FileName = null;
            partDescription.Flags = 0;
            partDescription.DynamicLodCount = uint.MaxValue;
        }

        global::Liberty.Rendering.Characters.DeformPartMeshDescription[][] meshes = Arrays.Jagged<global::Liberty.Rendering.Characters.DeformPartMeshDescription>(PartCount, LodCount);
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            for (int lodIndex = 0; lodIndex < LodCount; lodIndex++)
            {
                meshes[partIndex][lodIndex] = new global::Liberty.Rendering.Characters.DeformPartMeshDescription();
            }
        }
        string?[] files = new string?[PartCount];
        int count = 0;
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] == null || parts[partIndex].Mesh.Length == 0)
            {
                continue;
            }

            files[count] = GamePaths.GetFullFileName(parts[partIndex].GetMesh());
            foreach (global::Liberty.Rendering.Characters.DeformPartMeshDescription mesh in meshes[count])
            {
                mesh.MeshParent = null;
                mesh.MeshName = null;
            }
            global::Liberty.Rendering.Characters.DeformPartDescription partDescription = partDescriptions[count];
            partDescription.MeshCount = LodCount;
            partDescription.Meshes = meshes[count];
            partDescription.FileName = files[count];
            partDescription.Flags = flags;
            partDescription.DynamicLodCount = partIndex == 0 ? uint.MaxValue : (uint)dynamicLods;
            count++;
        }

        global::Liberty.Rendering.Characters.DeformDescription deformDescription = new global::Liberty.Rendering.Characters.DeformDescription();
        deformDescription.Parts = partDescriptions;
        deformDescription.PartCount = count;
        LoadingProgress.Refresh();

        ModelLibraries?[] materialLibraries = new ModelLibraries?[PartCount];
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] != null && parts[partIndex].Mesh.Length != 0)
            {
                materialLibraries[partIndex] = ModelLibraryRegister.Load(parts[partIndex].GetMesh(), true, -1);
            }
        }
        LoadingProgress.Refresh();

        Deformable = RenderHost.Deformables.Create(deformDescription.Parts[..deformDescription.PartCount]);
        LoadingProgress.Refresh();

        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] != null && parts[partIndex].Mesh.Length != 0)
            {
                ModelLibraryRegister.Release(ref materialLibraries[partIndex]);
            }
        }
        LoadingProgress.Refresh();

        int index = 0;
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] == null || parts[partIndex].Mesh.Length == 0)
            {
                Lods[partIndex] = 0;
                Tables[partIndex] = null;
                continue;
            }

            DetailSwitchTable? table = parts[partIndex].GetSwitchTable();
            Lods[partIndex] = deformDescription.Parts[index].MeshCount;
            for (int lodIndex = 0; lodIndex < Lods[partIndex]; lodIndex++)
            {
                Distances[partIndex][lodIndex] = table.GetSwitchDistance(deformDescription.Parts[index].Meshes[lodIndex].LodFraction * 100.0f);
                Tables[partIndex] = table;
            }
            if (Lods[partIndex] > 0)
            {
                Distances[partIndex][Lods[partIndex] - 1] = table.GetSwitchDistance(0.0f);
            }
            index++;
        }
    }

    public void Release()
    {
        if (Deformable != null)
        {
            RenderHost.Deformables.Destroy(Deformable);
        }
        Deformable = null;
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            Lods[partIndex] = 0;
            Tables[partIndex] = null;
        }
    }
}
