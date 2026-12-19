using System;
using Liberty.Client.Common;
using Liberty.Files;
using Liberty.Rendering.Characters;

namespace Liberty.Client.Bases;

public class DeformableModel
{
    public DeformableObject? Deformable;
    public readonly int[] Lods = new int[PartCount];
    public readonly float[][] Distances = Arrays.Jagged<float>(PartCount, LodCount);
    public readonly DetailSwitchTable?[] Tables = new DetailSwitchTable?[PartCount];

    public void CopyFrom(DeformableModel other)
    {
        Deformable = other.Deformable;
        Array.Copy(other.Lods, Lods, Lods.Length);
        for (int partIndex = 0; partIndex < Distances.Length; partIndex++)
        {
            Array.Copy(other.Distances[partIndex], Distances[partIndex], Distances[partIndex].Length);
        }
        Array.Copy(other.Tables, Tables, Tables.Length);
    }

    public const int PartCount = 4;

    public const int LodCount = 16;

    public static void ReleaseShared() => DeformableModel.Shared().Release();

    internal static DeformableModel? s_shared;

    internal static DeformableModel Shared()
    {
        s_shared ??= new DeformableModel();
        return s_shared;
    }

    public void Load(Bodypart?[] parts)
    {
        int dynamicLods = 2;
        bool skipFirstLod = false;
        if (RtcSlider.IsEnabled("low_character_lod"))
        {
            skipFirstLod = true;
            dynamicLods = 3;
        }

        DeformPartDescription[] partDescriptions = Arrays.New<DeformPartDescription>(PartCount);
        foreach (DeformPartDescription partDescription in partDescriptions)
        {
            partDescription.MeshCount = 0;
            partDescription.Meshes = [];
            partDescription.FileName = null;
            partDescription.SkipFirstLod = false;
            partDescription.SkipHighLods = false;
            partDescription.DynamicLodCount = uint.MaxValue;
        }

        DeformPartMeshDescription[][] meshes = Arrays.Jagged<DeformPartMeshDescription>(PartCount, LodCount);
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            for (int lodIndex = 0; lodIndex < LodCount; lodIndex++)
            {
                meshes[partIndex][lodIndex] = new DeformPartMeshDescription();
            }
        }
        string?[] files = new string?[PartCount];
        int count = 0;
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            Bodypart? part = parts[partIndex];
            if (part == null || part.Mesh.Length == 0)
            {
                continue;
            }

            files[count] = DataFolder.FullPath(part.GetMesh());
            foreach (DeformPartMeshDescription mesh in meshes[count])
            {
                mesh.MeshName = null;
            }
            DeformPartDescription partDescription = partDescriptions[count];
            partDescription.MeshCount = LodCount;
            partDescription.Meshes = meshes[count];
            partDescription.FileName = files[count];
            partDescription.SkipFirstLod = skipFirstLod;
            partDescription.DynamicLodCount = partIndex == 0 ? uint.MaxValue : (uint)dynamicLods;
            count++;
        }

        DeformDescription deformDescription = new DeformDescription();
        deformDescription.Parts = partDescriptions;
        deformDescription.PartCount = count;
        LoadingProgress.Refresh();

        ModelLibraries?[] materialLibraries = new ModelLibraries?[PartCount];
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] is Bodypart part && part.Mesh.Length != 0)
            {
                materialLibraries[partIndex] = ModelLibraryRegister.Load(part.GetMesh(), true, -1);
            }
        }
        LoadingProgress.Refresh();

        Deformable = RenderHost.Deformables.Create(deformDescription.Parts[..deformDescription.PartCount]);
        LoadingProgress.Refresh();

        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            if (parts[partIndex] is Bodypart part && part.Mesh.Length != 0)
            {
                ModelLibraryRegister.Release(ref materialLibraries[partIndex]);
            }
        }
        LoadingProgress.Refresh();

        int index = 0;
        for (int partIndex = 0; partIndex < PartCount; partIndex++)
        {
            Bodypart? part = parts[partIndex];
            if (part == null || part.Mesh.Length == 0)
            {
                Lods[partIndex] = 0;
                Tables[partIndex] = null;
                continue;
            }

            Lods[partIndex] = deformDescription.Parts[index].MeshCount;
            for (int lodIndex = 0; lodIndex < Lods[partIndex]; lodIndex++)
            {
                DetailSwitchTable table = part.RequiredSwitchTable;
                Distances[partIndex][lodIndex] = table.GetSwitchDistance(deformDescription.Parts[index].Meshes[lodIndex].LodFraction * 100.0f);
                Tables[partIndex] = table;
            }
            if (Lods[partIndex] > 0)
            {
                Distances[partIndex][Lods[partIndex] - 1] = part.RequiredSwitchTable.GetSwitchDistance(0.0f);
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
