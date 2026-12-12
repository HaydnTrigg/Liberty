using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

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
                    engine.GetJointState(target.Instance, Data);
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
