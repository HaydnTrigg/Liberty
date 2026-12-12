using System;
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

    public bool DeleteMe { get; set; }

    public abstract int Update(float seconds);

    public abstract void Evaluate(Span<float> destination, MotionStack stack);

    public bool IsTransitionSource => Next?.Next?.Type == MotionNodeType.Transition;

    public bool IsTransitionDestination => Next?.Type == MotionNodeType.Transition;

    public abstract Vector GetTranslation(float interval);
}
