using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Rendering.Characters;

internal sealed class IKScriptLink : IVirtualChannel
{
    public const int MaximumJoints = 4;

    private static readonly Vector[] s_positions = new Vector[MaximumJoints + 1];

    private static readonly Vector[] s_trialPositions = new Vector[MaximumJoints + 1];

    private static readonly Matrix3[] s_orientations = new Matrix3[MaximumJoints + 1];

    private static readonly Matrix3[] s_trialOrientations = new Matrix3[MaximumJoints + 1];

    private readonly SceneEngine _engine;
    private readonly AnimationComponent _animation;
    private readonly Func<Vector> _target;
    private readonly Func<Matrix3> _orientation;
    private readonly bool _aimsAtPoint;
    private readonly AimAxis? _axis;
    private readonly bool _placesEndEffector;
    private readonly bool _orientsEndEffector;
    private readonly bool _ignoresLimits;
    private readonly float _dampingFactor;
    private readonly bool _childOffset;

    private int _calculatedBoneCount;

    public IKScriptLink(SceneEngine engine, AnimationComponent animation, AimDescription description, int[] chain, bool childOffset)
    {
        _engine = engine;
        _animation = animation;
        Root = description.Root;
        EndEffector = description.EndEffector;
        Joints = chain;
        Rotations = new Quaternion[chain.Length];
        PreferredOrientations = new Matrix3[chain.Length];
        _target = description.Target;
        _orientation = description.Orientation;
        _aimsAtPoint = description.AimsAtPoint;
        _axis = description.Axis;
        _placesEndEffector = description.PlacesEndEffector;
        _orientsEndEffector = description.OrientsEndEffector;
        _ignoresLimits = description.IgnoresLimits;
        _dampingFactor = description.DampingFactor;
        _childOffset = childOffset;
    }

    public int Root { get; }

    public int EndEffector { get; }

    public int[] Joints { get; }

    public List<ChannelObject?> Channels { get; } = [];

    public Quaternion[] Rotations { get; }

    public Matrix3[] PreferredOrientations { get; }

    public bool Done { get; set; }

    private int JointCount => Joints.Length;

    public void Release()
    {
        foreach (ChannelObject? channel in Channels)
        {
            _animation.DestroyChannelInstance(channel);
        }
    }

    public int Update(Span<float> destination, ChannelObject channel, in Target target, float time)
    {
        if (Done)
        {
            for (int channelIndex = 0; channelIndex < Channels.Count; channelIndex++)
            {
                if (Channels[channelIndex] == channel)
                {
                    Span<float> state = new float[Pose.FloatCount];
                    destination.CopyTo(state);
                    _engine.GetJointState(Joints[channelIndex], state);
                    state[..destination.Length].CopyTo(destination);
                    break;
                }
            }
            return 1;
        }

        if (_calculatedBoneCount++ == 0)
        {
            if (target.Type == TargetType.Joint)
            {
                if (JointCount == 1)
                {
                    AimJoint(target.Instance);
                }
                else
                {
                    SolveSingularityRobust();
                }
            }
        }

        if (_calculatedBoneCount == JointCount)
        {
            _calculatedBoneCount = 0;
        }

        for (int channelIndex = 0; channelIndex < Channels.Count; channelIndex++)
        {
            if (Channels[channelIndex] == channel)
            {
                Rotations[channelIndex].CopyTo(destination);
                break;
            }
        }
        return 0;
    }

    private static float Square(float value) => value * value;

    private JointInfo JointAbove(int element) =>
        _engine.GetJointInfo(Joints[element]) ?? throw new InvalidOperationException("The joint of the chain is not connected.");

    private static int CheckLimits(in JointInfo joint, float angleX, float angleY, float angleZ)
    {
        int result = 0;
        if (angleX < joint.Min0 || angleX > joint.Max0)
        {
            result++;
        }
        if (angleY < joint.Min1 || angleY > joint.Max1)
        {
            result++;
        }
        if (angleZ < joint.Min2 || angleZ > joint.Max2)
        {
            result++;
        }
        return result;
    }

    private static Matrix3 MatrixFromEulerAngles(float angleX, float angleY, float angleZ)
    {
        double sinx = Math.Sin(angleX);
        double cosx = Math.Cos(angleX);
        double siny = Math.Sin(angleY);
        double cosy = Math.Cos(angleY);
        double sinz = Math.Sin(angleZ);
        double cosz = Math.Cos(angleZ);

        float sysx = (float)(siny * sinx);
        float cxsz = (float)(cosx * sinz);
        float cxcz = (float)(cosx * cosz);

        return new Matrix3(
            (float)(cosy * cosz), (float)(sysx * cosz - cxsz), (float)(siny * cxcz + sinx * sinz),
            (float)(cosy * sinz), (float)(sysx * sinz + cxcz), (float)(siny * cxsz - sinx * cosz),
            (float)-siny, (float)(cosy * sinx), (float)(cosy * cosx));
    }

    private static Matrix3 EnforceLimits(in JointInfo joint, in Matrix3 orientation)
    {
        EulerAngles.FromMatrix(out float angleX, out float angleY, out float angleZ, orientation, false);

        int violations = CheckLimits(joint, angleX, angleY, angleZ);
        if (violations != 0)
        {
            EulerAngles.FromMatrix(out float alternateX, out float alternateY, out float alternateZ, orientation, true);
            if (CheckLimits(joint, alternateX, alternateY, alternateZ) <= violations)
            {
                angleX = alternateX;
                angleY = alternateY;
                angleZ = alternateZ;
            }
        }

        bool limit = false;
        if (angleX < joint.Min0)
        {
            angleX = joint.Min0;
            limit = true;
        }
        if (angleX > joint.Max0)
        {
            angleX = joint.Max0;
            limit = true;
        }
        if (angleY < joint.Min1)
        {
            angleY = joint.Min1;
            limit = true;
        }
        if (angleY > joint.Max1)
        {
            angleY = joint.Max1;
            limit = true;
        }
        if (angleZ < joint.Min2)
        {
            angleZ = joint.Min2;
            limit = true;
        }
        if (angleZ > joint.Max2)
        {
            angleZ = joint.Max2;
            limit = true;
        }

        return limit ? MatrixFromEulerAngles(angleX, angleY, angleZ) : orientation;
    }

    private static Matrix3 ComputeGoalOrientation(in Vector look, in Matrix3 orientation, AimAxis? axis)
    {
        Vector axisI, axisJ, axisK;

        if (axis == AimAxis.I)
        {
            axisI = look;
            axisK = orientation.GetK();
            axisJ = Vector.Cross(axisK, axisI);
            axisJ.Normalize();
            axisK = Vector.Cross(axisI, axisJ);
        }
        else if (axis == AimAxis.J)
        {
            axisJ = look;
            axisI = orientation.GetI();
            axisK = Vector.Cross(axisI, axisJ);
            axisK.Normalize();
            axisI = Vector.Cross(axisJ, axisK);
        }
        else if (axis == AimAxis.K)
        {
            axisK = look;
            axisJ = orientation.GetJ();
            axisI = Vector.Cross(axisJ, axisK);
            axisI.Normalize();
            axisJ = Vector.Cross(axisK, axisI);
        }
        else
        {
            return orientation;
        }

        Matrix3 result = default;
        result.SetI(axisI);
        result.SetJ(axisJ);
        result.SetK(axisK);
        return result;
    }

    private static Vector Logarithm(in Quaternion rotation)
    {
        if (Math.Abs((double)(1.0f - rotation.W)) < 1e-5)
        {
            return new Vector(0, 0, 0);
        }
        float scale = (float)(Math.Acos(rotation.W) / Math.Sqrt(1 - Square(rotation.W)));
        return scale * new Vector(rotation.X, rotation.Y, rotation.Z);
    }

    private static Quaternion Exponential(in Vector rotationVector)
    {
        float magnitude = rotationVector.Magnitude();
        if (magnitude > 1e-5)
        {
            float scale = (float)(Math.Sin(magnitude) / magnitude);
            Vector scaled = scale * rotationVector;
            return new Quaternion((float)Math.Cos(magnitude), scaled.X, scaled.Y, scaled.Z);
        }
        return Quaternion.Identity;
    }

    private static Vector RelativeRotation(in Quaternion source, in Quaternion target)
    {
        Quaternion closestTarget = source.W * target.W + source.X * target.X + source.Y * target.Y + source.Z * target.Z >= 0
            ? target
            : new Quaternion(-target.W, -target.X, -target.Y, -target.Z);

        return 2.0f * Logarithm(closestTarget * source.Conjugate());
    }

    private void AimJoint(int effector)
    {
        JointInfo? joint = _engine.GetJointInfo(effector);
        int parent = _engine.GetInstanceParent(effector);

        Matrix3 relative;
        Matrix3 parentOrientation = _engine.GetOrientation(parent);

        if (_orientsEndEffector)
        {
            relative = parentOrientation.Transpose() * _orientation();
        }
        else
        {
            Vector effectorPosition = _engine.GetPosition(effector);
            Vector aim = _aimsAtPoint ? _target() - effectorPosition : _target();
            aim.Normalize();

            relative = parentOrientation.Transpose() * ComputeGoalOrientation(aim, parentOrientation, _axis);
        }

        if (!_ignoresLimits && joint is JointInfo info)
        {
            relative = EnforceLimits(info, relative);
        }

        Rotations[0] = new Quaternion(relative);
    }

    private void SolveSingularityRobust()
    {
        bool computePosition = _placesEndEffector;
        bool computeOrientation = _orientsEndEffector;

        int lastJoint = computeOrientation || _childOffset ? JointCount : JointCount - 1;

        int degreesOfFreedom = lastJoint * 3;
        int coordinateCount = (computeOrientation ? 3 : 0) + (computePosition ? 3 : 0);

        s_positions[0] = s_trialPositions[0] = _engine.GetPosition(Root);
        s_orientations[0] = s_trialOrientations[0] = _engine.GetOrientation(Root);

        int element;
        Span<float> state = new float[Pose.FloatCount];
        for (element = 0; element < JointCount; element++)
        {
            Rotations[element].CopyTo(state);
            _engine.GetJointState(Joints[element], state);
            Rotations[element] = Quaternion.From(state);

            s_positions[element + 1] = _engine.GetPosition(Joints[element]);
            s_orientations[element + 1] = _engine.GetOrientation(Joints[element]);
        }

        int effector = JointCount;

        Vector goal = new(0, 0, 0);
        Matrix3 goalOrientation = default;

        if (computePosition)
        {
            goal = _target();
        }
        if (computeOrientation)
        {
            goalOrientation = _orientation();
        }

        bool outOfWhack = false;
        if (computePosition)
        {
            Vector total = goal - s_positions[effector];
            outOfWhack = total.Magnitude() > 1e-3;
        }

        Quaternion goalRotation = new(goalOrientation);

        if (!outOfWhack && computeOrientation)
        {
            Vector turn = RelativeRotation(new Quaternion(s_orientations[effector]), goalRotation);
            outOfWhack = turn.Magnitude() > 1e-2;
        }

        if (!outOfWhack)
        {
            return;
        }

        if (degreesOfFreedom <= 0)
        {
            return;
        }

        int orientationRow = computePosition ? 3 : 0;

        int stepCount = 1;
        float stepSize = (float)(1.0 / stepCount);
        float percentGoal = 0.0f;

        IKMatrix jacobian = new(coordinateCount, degreesOfFreedom);
        IKMatrix jacobianTransposed = new(degreesOfFreedom, coordinateCount);
        IKMatrix damped = new(coordinateCount + degreesOfFreedom, degreesOfFreedom);

        IKVector dTheta = new(degreesOfFreedom);
        IKVector deltaX = new(coordinateCount);

        bool finished = false;
        while (!finished)
        {
            float stepFraction = 2.0f;
            float error;
            float lastError = float.MaxValue;
            float deltaError = 100;

            int columnOffset = 0;
            for (element = 1; element < lastJoint + 1; element++)
            {
                if (computePosition)
                {
                    Vector leverArm = element == JointCount ? new Vector(0, 0, 0) : s_orientations[element] * JointAbove(element).ParentPoint;

                    jacobian.Elements[0, columnOffset + 0] = jacobian.Elements[1, columnOffset + 1] = jacobian.Elements[2, columnOffset + 2] = 0;
                    jacobian.Elements[0, columnOffset + 1] = leverArm.Z;
                    jacobian.Elements[0, columnOffset + 2] = -leverArm.Y;
                    jacobian.Elements[1, columnOffset + 0] = -leverArm.Z;
                    jacobian.Elements[1, columnOffset + 2] = leverArm.X;
                    jacobian.Elements[2, columnOffset + 0] = leverArm.Y;
                    jacobian.Elements[2, columnOffset + 1] = -leverArm.X;
                }

                if (computeOrientation)
                {
                    for (int row = 0; row < 3; row++)
                    {
                        for (int column = 0; column < 3; column++)
                        {
                            jacobian.Elements[orientationRow + row, columnOffset + column] = row == column ? 1.0f : 0.0f;
                        }
                    }
                }

                columnOffset += 3;
            }

            jacobian.GetTranspose(jacobianTransposed);

            IKMatrix.Multiply(jacobianTransposed, jacobian, damped);

            float dampingSquared = Square(_dampingFactor);
            for (element = 0; element < damped.Rows; element++)
            {
                for (int columnIndex = 0; columnIndex < damped.Columns; columnIndex++)
                {
                    if (element == columnIndex)
                    {
                        damped.Elements[element, columnIndex] += dampingSquared;
                    }
                }
            }

            IKMatrix dampedInverse = new(damped.Columns, damped.Rows);
            damped.GetPseudoInverse(dampedInverse);

            IKVector secondaryTask = new(degreesOfFreedom);
            bool secondary = !_ignoresLimits;
            if (secondary)
            {
                int index = 0;
                for (element = 0; element < lastJoint; element++)
                {
                    Matrix3 secondaryOrientation = s_orientations[element] * PreferredOrientations[element];
                    Vector omega = RelativeRotation(new Quaternion(s_orientations[element + 1]), new Quaternion(secondaryOrientation));

                    secondaryTask.Elements[index + 0] = omega.X;
                    secondaryTask.Elements[index + 1] = omega.Y;
                    secondaryTask.Elements[index + 2] = omega.Z;
                    index += 3;
                }
            }

            do
            {
                stepFraction = (float)(stepFraction * 0.5);

                Vector dPosition = goal - s_positions[effector];
                dPosition /= Math.Max(stepCount, 1);
                stepCount--;

                IKVector goalOffset = new(coordinateCount);

                if (computePosition)
                {
                    goalOffset.Elements[0] = dPosition.X;
                    goalOffset.Elements[1] = dPosition.Y;
                    goalOffset.Elements[2] = dPosition.Z;
                }

                if (computeOrientation)
                {
                    Vector omega = RelativeRotation(new Quaternion(s_orientations[effector]), goalRotation);
                    goalOffset.Elements[orientationRow + 0] = omega.X;
                    goalOffset.Elements[orientationRow + 1] = omega.Y;
                    goalOffset.Elements[orientationRow + 2] = omega.Z;
                }

                IKVector jointSpaceOffset = new(goalOffset.Length);
                jacobianTransposed.Multiply(goalOffset, jointSpaceOffset);

                if (secondary)
                {
                    const float NullSpaceProjectionShare = 0.25f;
                    float dampAlpha = _dampingFactor * NullSpaceProjectionShare;
                    for (element = 0; element < jointSpaceOffset.Length; element++)
                    {
                        jointSpaceOffset.Elements[element] += dampAlpha * secondaryTask.Elements[element];
                    }
                }

                dampedInverse.Multiply(jointSpaceOffset, dTheta);

                Vector startPosition = s_positions[effector];

                int thetaIndex = 0;
                Vector turn = new(0, 0, 0);
                for (element = 0; element < lastJoint; element++)
                {
                    JointInfo joint = JointAbove(element);

                    turn = new Vector(dTheta[thetaIndex], dTheta[thetaIndex + 1], dTheta[thetaIndex + 2]);
                    thetaIndex += 3;

                    s_trialOrientations[element + 1] = new Matrix3(Exponential(0.5f * turn)) * s_orientations[element + 1];
                    s_trialPositions[element + 1] = s_trialPositions[element] + s_trialOrientations[element] * joint.ParentPoint;
                }

                if (computePosition)
                {
                    Vector positionChange = s_trialPositions[effector] - startPosition;
                    deltaX.Elements[0] = positionChange.X;
                    deltaX.Elements[1] = positionChange.Y;
                    deltaX.Elements[2] = positionChange.Z;
                }

                if (computeOrientation)
                {
                    Vector rotationChange = RelativeRotation(new Quaternion(s_trialOrientations[effector]), goalRotation);
                    deltaX.Elements[orientationRow + 0] = rotationChange.X;
                    deltaX.Elements[orientationRow + 1] = rotationChange.Y;
                    deltaX.Elements[orientationRow + 2] = rotationChange.Z;
                }

                error = 0;
                for (element = 0; element < coordinateCount; element++)
                {
                    error += Square(goalOffset[element] - deltaX[element]);
                }

                deltaError = error - lastError;
                lastError = error;
            }
            while (error > 1e-2 && deltaError < -1e-5);

            percentGoal += stepFraction * stepSize;

            float left = 1.0f - percentGoal;
            stepSize = left < stepSize ? left : stepSize;
            finished = Math.Abs(percentGoal - 1.0) <= 1e-2 || deltaError >= 0;
        }

        for (element = 0; element < lastJoint; element++)
        {
            Rotations[element] = new Quaternion(s_trialOrientations[element].Transpose() * s_trialOrientations[element + 1]);
        }
    }
}
