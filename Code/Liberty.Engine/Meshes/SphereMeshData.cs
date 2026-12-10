using System;
using System.Runtime.InteropServices;
using Liberty.Engine.Components;
using Liberty.Engine.Mathematics;
using Liberty.Files.Utf;
using Liberty.Platform;

namespace Liberty.Engine.Meshes;

public sealed class SphereMeshData
{
    private SphereMeshData(float radius, uint[] sideMaterialIds)
    {
        Radius = radius;
        SideMaterialIds = sideMaterialIds;
    }

    public float Radius { get; }

    public uint[] SideMaterialIds { get; }

    public float AtmosphereScale { get; set; } = 1.0f;

    public static SphereMeshData? Load(UtfEntry directory)
    {
        if (MeshFile.Directory(directory, "Sphere") is not UtfEntry sphere)
        {
            return null;
        }
        float radius = -1.0f;
        if (MeshFile.Read(sphere, "Radius") is not byte[] radiusFile || !MemoryMarshal.TryRead(radiusFile, out radius))
        {
            radius = -1.0f;
            Log.Warning("SphereMeshArchetype: load: no radius! invalid sphere file?");
        }
        if (MeshFile.Read(sphere, "Sides") is not byte[] sidesFile || !MemoryMarshal.TryRead(sidesFile, out uint sides))
        {
            sides = 0;
            Log.Warning("SphereMeshArchetype: load: no sides! invalid sphere file?");
        }
        uint[] ids = new uint[sides];
        for (int i = 0; i < ids.Length; i++)
        {
            if (MeshFile.Read(sphere, $"M{i}") is byte[] name)
            {
                ids[i] = DacomCrc.Compute(name.AsSpan(0, Math.Min(name.Length, MeshFile.MaterialNameLength - 1)));
            }
            else
            {
                Log.Warning("SphereMeshArchetype: load: material name not found! invalid sphere file?");
            }
        }
        return new SphereMeshData(radius, ids);
    }

    public bool GetBoundingBox(Span<float> box)
    {
        if (!(Radius >= 0.0f))
        {
            box[..6].Clear();
            return false;
        }
        float extent = AtmosphereScale * Radius;
        for (int axis = 0; axis < 6; axis += 2)
        {
            box[axis] = extent;
            box[axis + 1] = -extent;
        }
        return true;
    }

    public void GetBoundingSphere(out Vector center, out float radius)
    {
        center = default;
        radius = !(Radius >= 0.0f) ? Radius : AtmosphereScale * Radius;
    }
}
