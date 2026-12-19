using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

internal sealed class PoseNode : MotionNode
{
    public PoseNode(in Target target) : base(MotionNodeType.Pose)
    {
        switch (target.Type)
        {
            case TargetType.Joint:
                if (target.Instance?.JointInfo is JointInfo info)
                {
                    DataSize = info.StateVectorSize;
                    target.Instance.GetJointState(Data);
                }
                break;
            case TargetType.Object:
                DataSize = Pose.FloatCount;
                (target.LiveInstance?.Position ?? default).CopyTo(Data);
                new Quaternion(target.LiveInstance?.Orientation ?? Matrix3.Identity).CopyTo(Data.AsSpan(Pose.OrientationOffset));
                break;
            default:
                break;
        }
    }

    public int DataSize { get; }

    public float[] Data { get; } = new float[Pose.FloatCount];

    public override int Update(float seconds) => 0;

    public override void Evaluate(Span<float> destination, MotionStack stack)
    {
        if (DataSize != 0)
        {
            Data.AsSpan(0, DataSize).CopyTo(destination);
        }
    }

    public override Vector GetTranslation(float interval) => new(0, 0, 0);
}
