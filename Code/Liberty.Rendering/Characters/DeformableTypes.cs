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

public class DeformPartDesc
{
    public const uint SkipHighLods = 0x0001;

    public const uint SkipFirstLod = 0x0002;

    public int NumMeshes { get; set; }

    public DeformPartMeshDesc[] Meshes { get; set; } = [];

    public string? FileName { get; set; }

    public uint Flags { get; set; }

    public uint NumDynamicLods { get; set; }
}

public sealed class AimDesc
{
    public const uint Point = 0x01;

    public const uint Direction = 0x02;

    public const uint AimI = 0x04;

    public const uint AimJ = 0x08;

    public const uint AimK = 0x10;

    public const uint EndEffectorPosition = 0x20;

    public const uint EndEffectorOrientation = 0x40;

    public const uint IgnoreLimits = 0x80;

    public const uint Overlay = 0x100;

    public string Name { get; set; } = "";

    public int Root { get; set; }

    public int EndEffector { get; set; }

    public uint Flags { get; set; }

    public required Func<Vector> Target { get; init; }

    public required Func<Matrix3> Orientation { get; init; }

    public float DampingFactor { get; set; } = 1.0f;

    public int[] LockedChildren { get; set; } = [];
}

public interface IDeformableEventHandler
{
    void OnEvent(string? scriptName, nint userData, ReadOnlySpan<AnimationEvent> events);

    void OnLoop(ChannelObject channel, ref Transform transform, nint userData);
}
