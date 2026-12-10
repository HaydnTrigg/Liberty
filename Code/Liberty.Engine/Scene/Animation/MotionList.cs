using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

internal enum MotionNodeType
{
    Channel,

    Transition,

    Pose,
}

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

    public abstract int Update(float dt);

    public abstract void Evaluate(Span<float> destination, MotionStack stack);

    public bool IsTransitionSource => Next?.Next?.Type == MotionNodeType.Transition;

    public bool IsTransitionDestination => Next?.Type == MotionNodeType.Transition;

    public abstract Vector GetTranslation(float dt);
}

internal sealed class ChannelNode(ChannelObject channel) : MotionNode(MotionNodeType.Channel)
{
    public ChannelObject Channel { get; } = channel;

    public override int Update(float dt) => Channel.Update(dt);

    public override void Evaluate(Span<float> destination, MotionStack stack) => Channel.GetLastResult(destination);

    public override Vector GetTranslation(float dt) => Channel.GetTranslation(dt);
}

internal sealed class TransitionNode : MotionNode
{
    private static readonly float[] RampTable = MakeRamp();

    private float time;

    public TransitionNode(float duration, bool removeSource = true) : base(MotionNodeType.Transition)
    {
        Duration = duration;
        InverseDuration = (float)(1.0 / duration);
        RemoveSource = removeSource;
    }

    public float Duration { get; }

    public float InverseDuration { get; }

    public bool RemoveSource { get; set; }

    public bool SpecialBlend { get; set; }

    public Vector StartPosition { get; set; }

    public Vector Velocity0 { get; set; }

    public Vector VelocityChange { get; set; }

    public override int Update(float dt)
    {
        time += dt;
        return time >= Duration ? ChannelObject.AnimationComplete : 0;
    }

    public override void Evaluate(Span<float> destination, MotionStack stack)
    {
        MotionNode? m1 = stack.Pop();
        MotionNode? m0 = stack.Pop();

        if (m0 == null || m1 == null)
        {
            return;
        }

        Span<float> u0 = stackalloc float[7];
        Span<float> u1 = stackalloc float[7];

        m0.Evaluate(u0, stack);
        m1.Evaluate(u1, stack);

        int parameter = Duration > 0 ? (int)Math.Floor(time * InverseDuration * 255) : 255;
        float t = Ramp(parameter);

        ChannelNode? channelNode = m1 as ChannelNode ?? m0 as ChannelNode;

        if (channelNode != null)
        {
            ChannelObject channel = channelNode.Channel;

            channel.Blend(destination, u0, u1, t);

            if (SpecialBlend)
            {
                Vector v = Vector.From(destination);
                float height = 0.0f;
                if ((channel.Flags & AnimationFlags.TranslationBlendX) != 0)
                {
                    height = v.X;
                }
                else if ((channel.Flags & AnimationFlags.TranslationBlendY) != 0)
                {
                    height = v.Y;
                }
                else if ((channel.Flags & AnimationFlags.TranslationBlendZ) != 0)
                {
                    height = v.Z;
                }

                Vector offset = time * (Velocity0 + 0.5f * VelocityChange * InverseDuration * time);

                v = StartPosition + offset;

                if ((channel.Flags & AnimationFlags.TranslationBlendX) != 0)
                {
                    v.X = height;
                }
                else if ((channel.Flags & AnimationFlags.TranslationBlendY) != 0)
                {
                    v.Y = height;
                }
                else if ((channel.Flags & AnimationFlags.TranslationBlendZ) != 0)
                {
                    v.Z = height;
                }
                v.CopyTo(destination);
            }
        }
        else if (m0 is PoseNode p0 && m1 is PoseNode p1)
        {
            switch (p0.DataSize)
            {
                case 1:
                    destination[0] = ChannelObject.Interpolate(p0.Data[0], p1.Data[0], t);
                    break;
                case 3:
                    Vector.Lerp(Vector.From(p0.Data), Vector.From(p1.Data), t).CopyTo(destination);
                    break;
                case 4:
                    Quaternion.Slerp(Quaternion.From(p0.Data), Quaternion.From(p1.Data), t).CopyTo(destination);
                    break;
                case 7:
                    Vector.Lerp(Vector.From(p0.Data), Vector.From(p1.Data), t).CopyTo(destination);
                    Quaternion.Slerp(Quaternion.From(p0.Data.AsSpan(3)), Quaternion.From(p1.Data.AsSpan(3)), t).CopyTo(destination[3..]);
                    break;
            }
        }
    }

    public override Vector GetTranslation(float dt) => Previous!.GetTranslation(dt);

    private static float Ramp(int t)
    {
        int index = t < 0 ? 0 : t;
        return RampTable[index > 255 ? 255 : index];
    }

    private static float[] MakeRamp()
    {
        float[] ramp = new float[256];
        for (int i = 0; i < ramp.Length; i++)
        {
            float d = (float)(3.14159 * i / 255);
            ramp[i] = (float)((1.0 - Math.Cos(d)) / 2.0);
        }
        return ramp;
    }
}

internal sealed class PoseNode : MotionNode
{
    public PoseNode(SceneEngine engine, in Target target) : base(MotionNodeType.Pose)
    {
        switch (target.Type)
        {
            case TargetType.Joint:
                if (engine.GetJointInfo(target.Instance) is JointInfo info)
                {
                    DataSize = info.StateVectorSize;
                    engine.GetJointState(target.Instance, JointStateType.Basic, Data);
                }
                break;
            case TargetType.Object:
                DataSize = 7;
                engine.GetPosition(target.Instance).CopyTo(Data);
                new Quaternion(engine.GetOrientation(target.Instance)).CopyTo(Data.AsSpan(3));
                break;
            default:
                break;
        }
    }

    public int DataSize { get; }

    public float[] Data { get; } = new float[7];

    public override int Update(float dt) => 0;

    public override void Evaluate(Span<float> destination, MotionStack stack)
    {
        if (DataSize != 0)
        {
            Data.AsSpan(0, DataSize).CopyTo(destination);
        }
    }

    public override Vector GetTranslation(float dt) => new(0, 0, 0);
}

internal sealed class MotionList
{
    public MotionNode? First { get; private set; }

    public MotionNode? Last { get; private set; }

    public int Count { get; private set; }

    public MotionNode? NextOf(MotionNode? node) => node == null ? First : node.Next;

    public void Link(MotionNode node, MotionNode? next = null)
    {
        MotionNode? previous;
        if (next == null)
        {
            previous = Last;
            Last = node;
        }
        else
        {
            previous = next.Previous;
            next.Previous = node;
        }

        if (previous == null)
        {
            First = node;
        }
        else
        {
            previous.Next = node;
        }

        node.Next = next;
        node.Previous = previous;
        Count++;
    }

    public void Unlink(MotionNode node)
    {
        if (node.Previous == null)
        {
            First = node.Next;
        }
        else
        {
            node.Previous.Next = node.Next;
        }

        if (node.Next == null)
        {
            Last = node.Previous;
        }
        else
        {
            node.Next.Previous = node.Previous;
        }
        Count--;
    }

    public void Free(MotionNode node) => Unlink(node);

    public void Free()
    {
        MotionNode? node = First;
        while (Count != 0)
        {
            MotionNode? next = node!.Next;
            Free(node);
            node = next;
        }
    }

    public void RemoveTransition(MotionNode node, bool removeDestination)
    {
        MotionNode? destination = node.Previous;
        MotionNode? source = destination?.Previous;

        if (source != null)
        {
            if (source.Type == MotionNodeType.Transition)
            {
                RemoveTransition(source, true);
            }
            else
            {
                (source as ChannelNode)?.Channel.Finish();
                Free(source);
            }
        }

        if (destination != null && removeDestination)
        {
            (destination as ChannelNode)?.Channel.Finish();
            Free(destination);
        }

        Free(node);
    }
}

internal sealed class MotionStack
{
    private const int MaximumEntries = 256;

    private readonly MotionNode[] list = new MotionNode[MaximumEntries];
    private int index;

    public bool IsEmpty => index == 0;

    public void Push(MotionNode node)
    {
        if (index < MaximumEntries)
        {
            list[index++] = node;
        }
    }

    public MotionNode? Pop() => index != 0 ? list[--index] : null;

    public void Evaluate(Span<float> destination) => Pop()?.Evaluate(destination, this);
}
