using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

internal sealed class TransitionNode : MotionNode
{
    private static readonly float[] s_rampTable = MakeRamp();

    private float _time;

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

    public Vector SourceVelocity { get; set; }

    public Vector VelocityChange { get; set; }

    public override int Update(float seconds)
    {
        _time += seconds;
        return _time >= Duration ? ChannelObject.AnimationComplete : 0;
    }

    public override void Evaluate(Span<float> destination, MotionStack stack)
    {
        MotionNode? destinationNode = stack.Pop();
        MotionNode? sourceNode = stack.Pop();

        if (sourceNode == null || destinationNode == null)
        {
            return;
        }

        Span<float> sourceValue = new float[Pose.FloatCount];
        Span<float> destinationValue = new float[Pose.FloatCount];

        sourceNode.Evaluate(sourceValue, stack);
        destinationNode.Evaluate(destinationValue, stack);

        int parameter = Duration > 0 ? (int)Math.Floor(_time * InverseDuration * 255) : 255;
        float fraction = Ramp(parameter);

        ChannelNode? channelNode = destinationNode as ChannelNode ?? sourceNode as ChannelNode;

        if (channelNode != null)
        {
            ChannelObject channel = channelNode.Channel;

            channel.Blend(destination, sourceValue, destinationValue, fraction);

            if (SpecialBlend)
            {
                Vector position = Vector.From(destination);
                float height = 0.0f;
                if (channel.Options.TranslationBlendX)
                {
                    height = position.X;
                }
                else if (channel.Options.TranslationBlendY)
                {
                    height = position.Y;
                }
                else if (channel.Options.TranslationBlendZ)
                {
                    height = position.Z;
                }

                Vector offset = _time * (SourceVelocity + 0.5f * VelocityChange * InverseDuration * _time);

                position = StartPosition + offset;

                if (channel.Options.TranslationBlendX)
                {
                    position.X = height;
                }
                else if (channel.Options.TranslationBlendY)
                {
                    position.Y = height;
                }
                else if (channel.Options.TranslationBlendZ)
                {
                    position.Z = height;
                }
                position.CopyTo(destination);
            }
        }
        else if (sourceNode is PoseNode sourcePose && destinationNode is PoseNode destinationPose)
        {
            switch (sourcePose.DataSize)
            {
                case 1:
                    destination[0] = ChannelObject.Interpolate(sourcePose.Data[0], destinationPose.Data[0], fraction);
                    break;
                case Vector.FloatCount:
                    Vector.Lerp(Vector.From(sourcePose.Data), Vector.From(destinationPose.Data), fraction).CopyTo(destination);
                    break;
                case Quaternion.FloatCount:
                    Quaternion.Slerp(Quaternion.From(sourcePose.Data), Quaternion.From(destinationPose.Data), fraction).CopyTo(destination);
                    break;
                case Pose.FloatCount:
                    Vector.Lerp(Vector.From(sourcePose.Data), Vector.From(destinationPose.Data), fraction).CopyTo(destination);
                    Quaternion.Slerp(Quaternion.From(sourcePose.Data.AsSpan(Pose.OrientationOffset)), Quaternion.From(destinationPose.Data.AsSpan(Pose.OrientationOffset)), fraction).CopyTo(destination[Pose.OrientationOffset..]);
                    break;
            }
        }
    }

    public override Vector GetTranslation(float interval) => RequiredPrevious.GetTranslation(interval);

    private static float Ramp(int progress)
    {
        int index = progress < 0 ? 0 : progress;
        return s_rampTable[index > 255 ? 255 : index];
    }

    private static float[] MakeRamp()
    {
        float[] ramp = new float[256];
        for (int step = 0; step < ramp.Length; step++)
        {
            float angle = (float)(3.14159 * step / 255);
            ramp[step] = (float)((1.0 - Math.Cos(angle)) / 2.0);
        }
        return ramp;
    }
}
