using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class InstanceJoint
{
    private const int FirstVariable = 0;
    private const int SecondVariable = 1;
    private const int ThirdVariable = 2;

    private readonly float[] _state = new float[Pose.FloatCount];

    public InstanceJoint()
    {
        _state[Pose.OrientationOffset] = 1.0f;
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
                transform.Translation = (Info.ParentPoint + Info.Axis * _state[FirstVariable]) - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Revolute:
                transform.Orientation = new Matrix3(new Quaternion(Info.Axis, _state[FirstVariable])) * Info.RelativeOrientation;
                transform.Translation = Info.ParentPoint - transform.Orientation * Info.ChildPoint;
                break;
            case JointType.Cylindrical:
                transform.Orientation = Info.RelativeOrientation * new Matrix3(new Quaternion(Info.Axis, _state[SecondVariable]));
                transform.Translation = (Info.ParentPoint + Info.Axis * _state[FirstVariable]) - transform.Orientation * Info.ChildPoint;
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
                _state[FirstVariable] = Info.Min0 > values[0] ? Info.Min0 : Info.Max0 < values[0] ? Info.Max0 : values[0];
                break;
            case JointType.Cylindrical:
                _state[FirstVariable] = values[0];
                _state[SecondVariable] = values[1];
                break;
            case JointType.Spherical:
                values[..Quaternion.FloatCount].CopyTo(_state.AsSpan(Pose.OrientationOffset));
                break;
            case JointType.Translational:
                values[..Vector.FloatCount].CopyTo(_state);
                break;
            case JointType.Loose:
                values[..Pose.FloatCount].CopyTo(_state);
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
                values[0] = _state[FirstVariable];
                break;
            case JointType.Cylindrical:
                values[0] = _state[FirstVariable];
                values[1] = _state[SecondVariable];
                break;
            case JointType.Spherical:
                _state.AsSpan(Pose.OrientationOffset, Quaternion.FloatCount).CopyTo(values);
                break;
            case JointType.Translational:
                _state.AsSpan(0, Vector.FloatCount).CopyTo(values);
                break;
            case JointType.Loose:
                _state.AsSpan().CopyTo(values);
                break;
            default:
                break;
        }
    }

    private Quaternion Rotation => new(_state[Pose.OrientationOffset], _state[Pose.OrientationOffset + 1], _state[Pose.OrientationOffset + 2], _state[Pose.OrientationOffset + 3]);

    private Vector Position => new(_state[FirstVariable], _state[SecondVariable], _state[ThirdVariable]);
}
