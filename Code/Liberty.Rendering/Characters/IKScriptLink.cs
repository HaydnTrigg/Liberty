using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Rendering.Characters;

internal sealed class IKScriptLink : IVirtualChannel
{
    public const int MaximumJoints = 4;

    private static readonly Vector[] P = new Vector[MaximumJoints + 1];
    private static readonly Vector[] PTemp = new Vector[MaximumJoints + 1];
    private static readonly Matrix3[] R = new Matrix3[MaximumJoints + 1];
    private static readonly Matrix3[] RTemp = new Matrix3[MaximumJoints + 1];

    private readonly SceneEngine engine;
    private readonly AnimationComponent animation;
    private readonly Func<Vector> point;
    private readonly Func<Matrix3> orient;
    private readonly uint flags;
    private readonly float dampingFactor;
    private readonly int numLockedJoints;
    private readonly bool childOffset;

    private int numBonesCalculated;

    public IKScriptLink(SceneEngine engine, AnimationComponent animation, AimDesc desc, int[] chain, bool childOffset)
    {
        this.engine = engine;
        this.animation = animation;
        Root = desc.Root;
        EndEffector = desc.EndEffector;
        Joints = chain;
        Data = new Quaternion[chain.Length];
        Rmid = new Matrix3[chain.Length];
        Locked = new bool[chain.Length];
        numLockedJoints = desc.LockedChildren.Length;
        point = desc.Target;
        orient = desc.Orientation;
        flags = desc.Flags;
        dampingFactor = desc.DampingFactor;
        this.childOffset = childOffset;
    }

    public int Root { get; }

    public int EndEffector { get; }

    public int[] Joints { get; }

    public List<ChannelObject?> Channels { get; } = [];

    public Quaternion[] Data { get; }

    public Matrix3[] Rmid { get; }

    public bool[] Locked { get; }

    public bool Done { get; set; }

    private int NumJoints => Joints.Length;

    public void Release()
    {
        foreach (ChannelObject? channel in Channels)
        {
            animation.DestroyChannelInstance(channel);
        }
    }

    public int Update(Span<float> destination, ChannelObject channel, in Target target, float time)
    {
        if (Done)
        {
            for (int i = 0; i < Channels.Count; i++)
            {
                if (Channels[i] == channel)
                {
                    Span<float> state = stackalloc float[7];
                    destination.CopyTo(state);
                    engine.GetJointState(Joints[i], JointStateType.Basic, state);
                    state[..destination.Length].CopyTo(destination);
                    break;
                }
            }
            return 1;
        }

        if (numBonesCalculated++ == 0)
        {
            if (target.Type == TargetType.Joint)
            {
                if (NumJoints == 1)
                {
                    AimJoint(target.Instance);
                }
                else
                {
                    SolveSR();
                }
            }
        }

        if (numBonesCalculated == NumJoints)
        {
            numBonesCalculated = 0;
        }

        for (int i = 0; i < Channels.Count; i++)
        {
            if (Channels[i] == channel)
            {
                Data[i].CopyTo(destination);
                break;
            }
        }
        return 0;
    }

    private static float Square(float f) => f * f;

    private static int CheckLimits(in JointInfo joint, float x, float y, float z)
    {
        int result = 0;
        if (x < joint.Min0 || x > joint.Max0)
        {
            result++;
        }
        if (y < joint.Min1 || y > joint.Max1)
        {
            result++;
        }
        if (z < joint.Min2 || z > joint.Max2)
        {
            result++;
        }
        return result;
    }

    private static Matrix3 MatrixFromEulerAngles(float x, float y, float z)
    {
        double sinx = Math.Sin(x);
        double cosx = Math.Cos(x);
        double siny = Math.Sin(y);
        double cosy = Math.Cos(y);
        double sinz = Math.Sin(z);
        double cosz = Math.Cos(z);

        float sysx = (float)(siny * sinx);
        float cxsz = (float)(cosx * sinz);
        float cxcz = (float)(cosx * cosz);

        return new Matrix3(
            (float)(cosy * cosz), (float)(sysx * cosz - cxsz), (float)(siny * cxcz + sinx * sinz),
            (float)(cosy * sinz), (float)(sysx * sinz + cxcz), (float)(siny * cxsz - sinx * cosz),
            (float)-siny, (float)(cosy * sinx), (float)(cosy * cosx));
    }

    private static Matrix3 EnforceLimits(in JointInfo joint, in Matrix3 r)
    {
        EulerAngles.FromMatrix(out float x, out float y, out float z, r, false);

        int v0 = CheckLimits(joint, x, y, z);
        if (v0 != 0)
        {
            EulerAngles.FromMatrix(out float x0, out float y0, out float z0, r, true);
            if (CheckLimits(joint, x0, y0, z0) <= v0)
            {
                x = x0;
                y = y0;
                z = z0;
            }
        }

        bool limit = false;
        if (x < joint.Min0)
        {
            x = joint.Min0;
            limit = true;
        }
        if (x > joint.Max0)
        {
            x = joint.Max0;
            limit = true;
        }
        if (y < joint.Min1)
        {
            y = joint.Min1;
            limit = true;
        }
        if (y > joint.Max1)
        {
            y = joint.Max1;
            limit = true;
        }
        if (z < joint.Min2)
        {
            z = joint.Min2;
            limit = true;
        }
        if (z > joint.Max2)
        {
            z = joint.Max2;
            limit = true;
        }

        return limit ? MatrixFromEulerAngles(x, y, z) : r;
    }

    private static Matrix3 ComputeGoalOrientation(in Vector look, in Matrix3 r, uint aimFlags)
    {
        Vector i, j, k;

        if ((aimFlags & AimDesc.AimI) != 0)
        {
            i = look;
            k = r.GetK();
            j = Vector.Cross(k, i);
            j.Normalize();
            k = Vector.Cross(i, j);
        }
        else if ((aimFlags & AimDesc.AimJ) != 0)
        {
            j = look;
            i = r.GetI();
            k = Vector.Cross(i, j);
            k.Normalize();
            i = Vector.Cross(j, k);
        }
        else if ((aimFlags & AimDesc.AimK) != 0)
        {
            k = look;
            j = r.GetJ();
            i = Vector.Cross(j, k);
            i.Normalize();
            j = Vector.Cross(k, i);
        }
        else
        {
            return r;
        }

        Matrix3 result = default;
        result.SetI(i);
        result.SetJ(j);
        result.SetK(k);
        return result;
    }

    private static Vector QLog(in Quaternion q)
    {
        if (Math.Abs((double)(1.0f - q.W)) < 1e-5)
        {
            return new Vector(0, 0, 0);
        }
        float s = (float)(Math.Acos(q.W) / Math.Sqrt(1 - Square(q.W)));
        return s * new Vector(q.X, q.Y, q.Z);
    }

    private static Quaternion QExp(in Vector v)
    {
        float magnitude = v.Magnitude();
        if (magnitude > 1e-5)
        {
            float s = (float)(Math.Sin(magnitude) / magnitude);
            Vector vector = s * v;
            return new Quaternion((float)Math.Cos(magnitude), vector.X, vector.Y, vector.Z);
        }
        return Quaternion.Identity;
    }

    private static Vector QRel(in Quaternion q1, in Quaternion other)
    {
        Quaternion q2 = q1.W * other.W + q1.X * other.X + q1.Y * other.Y + q1.Z * other.Z >= 0
            ? other
            : new Quaternion(-other.W, -other.X, -other.Y, -other.Z);

        return 2.0f * QLog(q2 * q1.Conjugate());
    }

    private void AimJoint(int effector)
    {
        JointInfo? joint = engine.GetJointInfo(effector);
        int parent = engine.GetInstanceParent(effector);

        Matrix3 rrel;
        Matrix3 rp = engine.GetOrientation(parent);

        if ((flags & AimDesc.EndEffectorOrientation) != 0)
        {
            rrel = rp.Transpose() * orient();
        }
        else
        {
            Vector eePosition = engine.GetPosition(effector);
            Vector aim = (flags & AimDesc.Point) != 0 ? point() - eePosition : point();
            aim.Normalize();

            rrel = rp.Transpose() * ComputeGoalOrientation(aim, rp, flags);
        }

        if ((flags & AimDesc.IgnoreLimits) == 0 && joint is JointInfo info)
        {
            rrel = EnforceLimits(info, rrel);
        }

        Data[0] = new Quaternion(rrel);
    }

    private void SolveSR()
    {
        bool computePosition = (flags & AimDesc.EndEffectorPosition) != 0;
        bool computeOrientation = (flags & AimDesc.EndEffectorOrientation) != 0;

        int lastJoint = computeOrientation || childOffset ? NumJoints : NumJoints - 1;

        int numDofs = lastJoint * 3;
        int numCoords = (computeOrientation ? 3 : 0) + (computePosition ? 3 : 0);

        if (computeOrientation || (computePosition && childOffset))
        {
            numDofs -= numLockedJoints * 3;
        }
        else if (computePosition)
        {
            int lockedThatMatter = numLockedJoints;
            if (numLockedJoints > 0 && Locked[NumJoints - 1])
            {
                lockedThatMatter--;
            }
            numDofs -= lockedThatMatter * 3;
        }

        P[0] = PTemp[0] = engine.GetPosition(Root);
        R[0] = RTemp[0] = engine.GetOrientation(Root);

        int i;
        Span<float> state = stackalloc float[7];
        for (i = 0; i < NumJoints; i++)
        {
            Data[i].CopyTo(state);
            engine.GetJointState(Joints[i], JointStateType.Basic, state);
            Data[i] = Quaternion.From(state);

            P[i + 1] = engine.GetPosition(Joints[i]);
            R[i + 1] = engine.GetOrientation(Joints[i]);
        }

        int effector = NumJoints;

        Vector pGoal = new(0, 0, 0);
        Matrix3 rGoal = default;

        if (computePosition)
        {
            pGoal = point();
        }
        if (computeOrientation)
        {
            rGoal = orient();
        }

        bool outOfWhack = false;
        if (computePosition)
        {
            Vector total = pGoal - P[effector];
            outOfWhack = total.Magnitude() > 1e-3;
        }

        Quaternion qGoal = new(rGoal);

        if (!outOfWhack && computeOrientation)
        {
            Vector turn = QRel(new Quaternion(R[effector]), qGoal);
            outOfWhack = turn.Magnitude() > 1e-2;
        }

        if (!outOfWhack)
        {
            return;
        }

        if (numDofs <= 0)
        {
            return;
        }

        int rRow = computePosition ? 3 : 0;

        int numSteps = 1;
        float stepSize = (float)(1.0 / numSteps);
        float percentGoal = 0.0f;

        IKMatrix jacobian = new(numCoords, numDofs);
        IKMatrix jacobianTransposed = new(numDofs, numCoords);
        IKMatrix damped = new(numCoords + numDofs, numDofs);

        IKVector dTheta = new(numDofs);
        IKVector deltaX = new(numCoords);

        bool finished = false;
        while (!finished)
        {
            float t = 2.0f;
            float error;
            float lastError = float.MaxValue;
            float deltaError = 100;

            int x = 0;
            for (i = 1; i < lastJoint + 1; i++)
            {
                if (computePosition)
                {
                    Vector r = i == NumJoints ? new Vector(0, 0, 0) : R[i] * engine.GetJointInfo(Joints[i])!.Value.ParentPoint;

                    if (Locked[i - 1])
                    {
                        if (x >= 3)
                        {
                            int y = x - 3;
                            jacobian.D[0, y + 1] += r.Z;
                            jacobian.D[0, y + 2] += -r.Y;
                            jacobian.D[1, y + 0] += -r.Z;
                            jacobian.D[1, y + 2] += r.X;
                            jacobian.D[2, y + 0] += r.Y;
                            jacobian.D[2, y + 1] += -r.X;
                        }
                    }
                    else
                    {
                        jacobian.D[0, x + 0] = jacobian.D[1, x + 1] = jacobian.D[2, x + 2] = 0;
                        jacobian.D[0, x + 1] = r.Z;
                        jacobian.D[0, x + 2] = -r.Y;
                        jacobian.D[1, x + 0] = -r.Z;
                        jacobian.D[1, x + 2] = r.X;
                        jacobian.D[2, x + 0] = r.Y;
                        jacobian.D[2, x + 1] = -r.X;
                    }
                }

                if (computeOrientation && !Locked[i - 1])
                {
                    for (int row = 0; row < 3; row++)
                    {
                        for (int column = 0; column < 3; column++)
                        {
                            jacobian.D[rRow + row, x + column] = row == column ? 1.0f : 0.0f;
                        }
                    }
                }

                if (!Locked[i - 1])
                {
                    x += 3;
                }
            }

            jacobian.GetTranspose(jacobianTransposed);

            IKMatrix.Multiply(jacobianTransposed, jacobian, damped);

            float dampingSquared = Square(dampingFactor);
            for (i = 0; i < damped.M; i++)
            {
                for (int j = 0; j < damped.N; j++)
                {
                    if (i == j)
                    {
                        damped.D[i, j] += dampingSquared;
                    }
                }
            }

            IKMatrix dampedInverse = new(damped.N, damped.M);
            damped.GetPseudoInverse(dampedInverse);

            IKVector secondaryTask = new(numDofs);
            bool secondary = (flags & AimDesc.IgnoreLimits) == 0;
            if (secondary)
            {
                int index = 0;
                for (i = 0; i < lastJoint; i++)
                {
                    if (!Locked[i])
                    {
                        Matrix3 rSecondary = R[i] * Rmid[i];
                        Vector omega = QRel(new Quaternion(R[i + 1]), new Quaternion(rSecondary));

                        secondaryTask.D[index + 0] = omega.X;
                        secondaryTask.D[index + 1] = omega.Y;
                        secondaryTask.D[index + 2] = omega.Z;
                        index += 3;
                    }
                }
            }

            do
            {
                t = (float)(t * 0.5);

                Vector dPosition = pGoal - P[effector];
                dPosition /= Math.Max(numSteps, 1);
                numSteps--;

                IKVector dx = new(numCoords);

                if (computePosition)
                {
                    dx.D[0] = dPosition.X;
                    dx.D[1] = dPosition.Y;
                    dx.D[2] = dPosition.Z;
                }

                if (computeOrientation)
                {
                    Vector omega = QRel(new Quaternion(R[effector]), qGoal);
                    dx.D[rRow + 0] = omega.X;
                    dx.D[rRow + 1] = omega.Y;
                    dx.D[rRow + 2] = omega.Z;
                }

                IKVector jtdx = new(dx.Length);
                jacobianTransposed.Multiply(dx, jtdx);

                if (secondary)
                {
                    const float Alpha = 0.25f;
                    float dampAlpha = dampingFactor * Alpha;
                    for (i = 0; i < jtdx.Length; i++)
                    {
                        jtdx.D[i] += dampAlpha * secondaryTask.D[i];
                    }
                }

                dampedInverse.Multiply(jtdx, dTheta);

                Vector p0 = P[effector];

                int th = 0;
                Vector turn = new(0, 0, 0);
                for (i = 0; i < lastJoint; i++)
                {
                    JointInfo joint = engine.GetJointInfo(Joints[i])!.Value;

                    if (!Locked[i])
                    {
                        turn = new Vector(dTheta[th], dTheta[th + 1], dTheta[th + 2]);
                        th += 3;
                    }

                    RTemp[i + 1] = new Matrix3(QExp(0.5f * turn)) * R[i + 1];
                    PTemp[i + 1] = PTemp[i] + RTemp[i] * joint.ParentPoint;
                }

                if (computePosition)
                {
                    Vector dp = PTemp[effector] - p0;
                    deltaX.D[0] = dp.X;
                    deltaX.D[1] = dp.Y;
                    deltaX.D[2] = dp.Z;
                }

                if (computeOrientation)
                {
                    Vector dr = QRel(new Quaternion(RTemp[effector]), qGoal);
                    deltaX.D[rRow + 0] = dr.X;
                    deltaX.D[rRow + 1] = dr.Y;
                    deltaX.D[rRow + 2] = dr.Z;
                }

                error = 0;
                for (i = 0; i < numCoords; i++)
                {
                    error += Square(dx[i] - deltaX[i]);
                }

                deltaError = error - lastError;
                lastError = error;

            }
            while (error > 1e-2 && deltaError < -1e-5);

            percentGoal += t * stepSize;

            float left = 1.0f - percentGoal;
            stepSize = left < stepSize ? left : stepSize;
            finished = Math.Abs(percentGoal - 1.0) <= 1e-2 || deltaError >= 0;
        }

        for (i = 0; i < lastJoint; i++)
        {
            if (!Locked[i])
            {
                Data[i] = new Quaternion(RTemp[i].Transpose() * RTemp[i + 1]);
            }
        }
    }
}
