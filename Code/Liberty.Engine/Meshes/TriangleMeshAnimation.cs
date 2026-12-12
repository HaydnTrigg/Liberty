namespace Liberty.Engine.Meshes;

public sealed class TriangleMeshAnimation
{
    public required uint[] Lookup { get; init; }

    public uint FrameCount { get; init; }

    public float[]? Frames { get; init; }

    public float Fps { get; init; }

    public bool Interpolate { get; init; }

    public float Duration { get; init; }
}
