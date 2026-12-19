using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Characters;

public sealed class AimDescription
{
    public EngineInstance? Root { get; set; }

    public EngineInstance? EndEffector { get; set; }

    public bool AimsAtPoint { get; init; }

    public AimAxis? Axis { get; init; }

    public bool PlacesEndEffector { get; init; }

    public bool OrientsEndEffector { get; init; }

    public bool IgnoresLimits { get; init; }

    public bool Overlay { get; init; }

    public required Func<Vector> Target { get; init; }

    public required Func<Matrix3> Orientation { get; init; }

    public float DampingFactor { get; set; } = 1.0f;
}
