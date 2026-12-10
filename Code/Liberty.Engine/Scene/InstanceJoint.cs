using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class InstanceJoint
{
    private const int P = 0;
    private const int R = 1;
    private const int Pz = 2;
    private const int W = 3;

    private readonly float[] state = new float[7];

    public InstanceJoint()
    {
        state[W] = 1.0f;
        Dirty = true;
    }

    public JointInfo Info;

    public bool Dirty { get; private set; }

    public void SetInfo(in JointInfo info)
    {
        Dirty = true;
        Info = info;
    }

    public bool GetTransform(ref Transform transform, bool force)
    {
        if (!Dirty && !force)
        {
            return false;
        }
        Dirty = false;

        switch (Info.Type)
        {
            case JointType.Fixed:
                transform.Orientation = Info.RelativeOrientation;
                transform.Translation = Info.ChildPoint;
                break;
            case JointType.Prismatic:
                transform.Orientation = Info.RelativeOrientation;
                transform.Translation = (Info.ParentPoint + Info.Axis * state[P]) - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Revolute:
                transform.Orientation = new Matrix3(new Quaternion(Info.Axis, state[P])) * Info.RelativeOrientation;
                transform.Translation = Info.ParentPoint - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Cylindrical:
                transform.Orientation = Info.RelativeOrientation * new Matrix3(new Quaternion(Info.Axis, state[R]));
                transform.Translation = (Info.ParentPoint + Info.Axis * state[P]) - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Spherical:
                transform.Orientation = new Matrix3(Rotation) * Info.RelativeOrientation;
                transform.Translation = Info.ParentPoint - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Translational:
                transform.Orientation = Info.RelativeOrientation;
                transform.Translation = Info.ChildPoint + Position;
                break;
            case JointType.Loose:
                transform.Orientation = new Matrix3(Rotation) * Info.RelativeOrientation;
                transform.Translation = Info.ChildPoint + Position;
                break;
            default:
                return false;
        }
        return true;
    }

    public void SetStateVector(ReadOnlySpan<float> values)
    {
        Dirty = true;
        switch (Info.Type)
        {
            case JointType.Revolute:
            case JointType.Prismatic:
                state[P] = Info.Min0 > values[0] ? Info.Min0 : Info.Max0 < values[0] ? Info.Max0 : values[0];
                break;
            case JointType.Cylindrical:
                state[P] = values[0];
                state[R] = values[1];
                break;
            case JointType.Spherical:
                values[..4].CopyTo(state.AsSpan(W));
                break;
            case JointType.Translational:
                values[..3].CopyTo(state);
                break;
            case JointType.Loose:
                values[..7].CopyTo(state);
                break;
            default:
                break;
        }
    }

    public void GetStateVector(Span<float> values)
    {
        switch (Info.Type)
        {
            case JointType.Revolute:
            case JointType.Prismatic:
                values[0] = state[P];
                break;
            case JointType.Cylindrical:
                values[0] = state[P];
                values[1] = state[R];
                break;
            case JointType.Spherical:
                state.AsSpan(W, 4).CopyTo(values);
                break;
            case JointType.Translational:
                state.AsSpan(0, 3).CopyTo(values);
                break;
            case JointType.Loose:
                state.AsSpan().CopyTo(values);
                break;
            default:
                break;
        }
    }

    private Quaternion Rotation => new(state[W], state[W + 1], state[W + 2], state[W + 3]);

    private Vector Position => new(state[P], state[R], state[Pz]);
}
