using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

internal abstract class MotionNode
{
    protected MotionNode(MotionNodeType type)
    {
        Type = type;
    }

    public MotionNodeType Type { get; }

    public MotionNode? Previous { get; set; }

    public MotionNode? Next { get; set; }

    public MotionNode RequiredPrevious => Previous ?? throw new InvalidOperationException("No motion is in front of the node.");

    public MotionNode RequiredNext => Next ?? throw new InvalidOperationException("No motion is after the node.");

    public bool DeleteMe { get; set; }

    public abstract int Update(float seconds);

    public abstract void Evaluate(Span<float> destination, MotionStack stack);

    public bool IsTransitionSource => Next?.Next?.Type == MotionNodeType.Transition;

    [MemberNotNullWhen(true, nameof(Next))]
    public bool IsTransitionDestination => Next?.Type == MotionNodeType.Transition;

    public abstract Vector GetTranslation(float interval);
}
