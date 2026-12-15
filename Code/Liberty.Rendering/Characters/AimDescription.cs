using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Rendering.Characters;

public sealed class AimDescription
{
    public int Root { get; set; }

    public int EndEffector { get; set; }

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
