using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene.Animation;
using Liberty.Files.FileSystems;

namespace Liberty.Rendering.Characters;

public sealed class DeformPartMeshDesc
{
    public FileSystem? MeshParent { get; set; }

    public string? MeshName { get; set; }

    public float LodFraction { get; set; }
}

public class DeformDesc
{
    public int NumParts { get; set; }

    public DeformPartDesc[] Parts { get; set; } = [];
}

[Flags]
public enum DeformPartFlags : uint
{
    None = 0,

    SkipHighLods = 0x0001,

    SkipFirstLod = 0x0002,
}

public class DeformPartDesc
{
    public int NumMeshes { get; set; }

    public DeformPartMeshDesc[] Meshes { get; set; } = [];

    public string? FileName { get; set; }

    public DeformPartFlags Flags { get; set; }

    public uint NumDynamicLods { get; set; }
}

[Flags]
public enum AimFlags : uint
{
    None = 0,

    Point = 0x01,

    AimI = 0x04,

    AimJ = 0x08,

    AimK = 0x10,

    EndEffectorPosition = 0x20,

    EndEffectorOrientation = 0x40,

    IgnoreLimits = 0x80,

    Overlay = 0x100,
}

public sealed class AimDesc
{
    public int Root { get; set; }

    public int EndEffector { get; set; }

    public AimFlags Flags { get; set; }

    public required Func<Vector> Target { get; init; }

    public required Func<Matrix3> Orientation { get; init; }

    public float DampingFactor { get; set; } = 1.0f;
}
