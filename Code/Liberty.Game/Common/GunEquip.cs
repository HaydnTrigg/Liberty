using System;
using Liberty.Engine.Mathematics;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class GunEquip : LauncherEquip
{
    public class JointChannel : AnimationDatabase.ManualChannel
    {
        public JointChannel()
        {
            Limited = true;
            Settled = true;
        }

        public override EngineInstance? GetInstance()
        {
            return Joint;
        }

        public void Lose()
        {
            if (Joint != null)
            {
                AnimationDatabase.Remove(this);
            }

            Gun = null;
            Joint = null;
            Limited = true;
            Target = 0.0f;
            Current = 0.0f;
            Settled = true;
        }

        public bool IsAligned(float tolerance)
        {
            if (Joint != null)
            {
                float difference = MathF.Abs(Current - Target);
                if (!Limited && difference > MathConstants.Pi)
                {
                    difference = 2.0f * MathConstants.Pi - difference;
                }

                return difference < tolerance;
            }

            return true;
        }

        public GunEquip? Gun;
        public EngineInstance? Joint;
        public bool Limited;
        public float Target;
        public float Current;
        public bool Settled;

        public void SetTargetAngle(float angle)
        {
            if (Joint != null && MathF.Abs(angle - Current) > AimTolerance * 0.1f)
            {
                AnimationDatabase.Add(this);
            }
            Target = angle;
        }

        public void AddLimits(ref float low, ref float high)
        {
            if (Joint != null)
            {
                JointInfo jointInfo = Hierarchy.RequireJoint(Joint);
                low += jointInfo.Min0;
                high += jointInfo.Max0;
            }
        }

        public void Initialize(GunEquip ownerGun, EngineInstance instance)
        {
            Gun = ownerGun;
            Joint = instance;
            JointInfo? jointInfo = instance.JointInfo;
            if (jointInfo != null && MathF.Abs(jointInfo.Value.Min0 - jointInfo.Value.Max0) >= MathConstants.TwoPi)
            {
                Limited = false;
            }
            if (!instance.GetJointState(new Span<float>(ref Current)))
            {
                Log.Error($"ID(0x{Gun.GetOwner().Id:X}) Failed to get the joint state for gun. ARCH({Gun.GetArchetype().Nickname.GetString()}) FILE({Gun.GetArchetype().ArchetypeFile.GetString()})");
            }
        }

        public override void Update(float delta)
        {
            float difference = Target - Current;
            if (!Limited)
            {
                if (difference > MathConstants.Pi)
                {
                    difference -= MathConstants.TwoPi;
                }
                else if (difference < -MathConstants.Pi)
                {
                    difference += MathConstants.TwoPi;
                }
            }
            float angle = Current;
            float step = (Gun != null ? Gun.GunArchetype().TurnRate : 0.0f) * delta;
            if (MathF.Abs(difference) < step)
            {
                angle += difference;
            }
            else if (difference > 0.0)
            {
                angle = step + angle;
            }
            else
            {
                angle = angle - step;
            }
            if (angle > MathConstants.Pi)
            {
                angle -= MathConstants.TwoPi;
            }
            else if (angle < -MathConstants.Pi)
            {
                angle += MathConstants.TwoPi;
            }
            Joint?.SetJointState(new ReadOnlySpan<float>(in angle));
            Joint?.GetJointState(new Span<float>(ref angle));
            Settled = MathF.Abs(Current - angle) < 0.0001;
            Current = angle;
        }
    }

    public bool IsGuided()
    {
        return MunitionArchetype().IsGuided();
    }

    protected const float TargetPointValidTime = 2.0f;
    public GunEquip.JointChannel YawJoint = new();
    public GunEquip.JointChannel PitchJoint = new();
    public Matrix3 TurretFrame;
    public Watcher<SimpleObject> Target = new();
    public ushort TargetSubObjectId;
    public Vector TargetPoint;
    public float TargetPointAge;
    public float TimeOnTarget;

    public GunEquip(EquippedObject owner, ushort id, Archetype.Gun archetype, bool temporary) : base(EquipType.Gun, owner, id, archetype, temporary)
    {
        TargetSubObjectId = SubObjectIds.None;
        TargetPointAge = float.MaxValue;
        TurretFrame = Matrix3.Identity;
    }

    protected override void Destruct()
    {
        Destroy();
        Target.Delete();
        base.Destruct();
    }

    public Archetype.Gun GunArchetype()
    {
        return (Archetype.Gun)archetype;
    }

    public Archetype.Munition MunitionArchetype()
    {
        return (Archetype.Munition)RequiredProjectile;
    }

    public new static GunEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.Gun)
        {
            return (GunEquip)equip;
        }
        return null;
    }

    public override bool Activate(bool activate)
    {
        bool wasActive = IsActive();
        bool result = base.Activate(activate);
        if (wasActive != result)
        {
            Ship? ship = Ship.Cast(Owner);
            if (ship != null)
            {
                ship.SetGunStatsDirty();
            }
        }
        return result;
    }

    public override bool Update(float delta, UpdateLevel level)
    {
        if (!base.Update(delta, level))
        {
            return false;
        }

        if (IsMovable())
        {
            float yaw = 0.0f;
            float pitch = 0.0f;
            TargetPointAge += delta;
            if (TargetPointAge < TargetPointValidTime)
            {
                DecomposeJointMotion(TargetPoint, ref yaw, ref pitch);
            }
            else if (Target.Get() != null)
            {
                Vector lead = default;
                ComputeTargetLeadPosition(ref lead);
                DecomposeJointMotion(lead - GetTurretOrigin(), ref yaw, ref pitch);
            }
            else
            {
                yaw = 0.0f;
                pitch = 0.0f;
            }
            YawJoint.SetTargetAngle(-yaw);
            PitchJoint.SetTargetAngle(pitch);
        }

        if (Target.Get() != null && MunitionArchetype().TimeToLock > 0.0f)
        {
            if (CanSeeTargetObject(AimTolerance))
            {
                TimeOnTarget += delta;
            }
            else
            {
                TimeOnTarget = 0.0f;
            }
        }
        return true;
    }

    public override bool Connect(string hardpoint)
    {
        if (base.Connect(hardpoint))
        {
            LocateJoints();
            return true;
        }
        return false;
    }

    protected override void Disconnect()
    {
        LoseJoints();
        base.Disconnect();
    }

    public override FireResult Fire(in Vector target)
    {
        return base.Fire(target);
    }

    protected override FireResult CanFire(in Vector target)
    {
        FireResult result = base.CanFire(target);
        if (result != FireResult.Success)
        {
            return result;
        }
        if (!CanSeeTargetPoint(target, GameConstants.MuzzleConeAngle * MathConstants.DegreesToRadians))
        {
            return FireResult.GunAngle;
        }
        Ship? ship = Ship.Cast(Owner);
        if (ship != null && ship.IsCruiseActive())
        {
            return FireResult.CruiseActive;
        }
        return FireResult.Success;
    }

    public override void ConsumeFireResources()
    {
        base.ConsumeFireResources();
        TimeOnTarget = 0.0f;
    }

    protected override void ComputeLaunchInfoOneBarrel(ProjectileLaunchInfo launch, int barrel, in Vector aim)
    {
        if (!IsGuided())
        {
            Vector ownerVelocity = Owner.GetVelocity();
            Vector velocity = default;
            ComputeProjectilePositionAndVelocityOneBarrel(ref launch.Position, ref velocity, barrel, aim);
            launch.Velocity = ownerVelocity + velocity;
            launch.Orientation = OrientationMatrices.Look(launch.Velocity);
        }
        else
        {
            base.ComputeLaunchInfoOneBarrel(launch, barrel, aim);
        }

        if (GunArchetype().DispersionAngle > 0.0f)
        {
            Vector axis = Vector.Cross(RandomPoints.VectorOfLength(1.0f), launch.Velocity);
            float dispersion = GunArchetype().DispersionAngle;
            float speed = launch.Velocity.Magnitude();
            float length = MathF.Tan(GameRandom.NextSingle() * dispersion) * speed;
            axis.Resize(length);
            launch.Velocity += axis;
            launch.Velocity.Resize(speed);
            launch.Orientation = OrientationMatrices.Look(launch.Velocity);
        }

        if (MunitionArchetype().Seeker == Archetype.Munition.SeekerType.Lock && GetSecondsTillLock() <= 0.0f && Target.Get() != null)
        {
            launch.Target = Target.Get();
            launch.TargetSubObjectId = TargetSubObjectId;
        }
    }

    public bool IsJointInMotion()
    {
        return !YawJoint.Settled || !PitchJoint.Settled;
    }

    public Vector GetTurretOrigin()
    {
        if (PitchJoint.Joint != null)
        {
            Matrix3 orientation = PitchJoint.Joint.Orientation;
            Vector position = PitchJoint.Joint.Position;
            JointInfo pitchJointInfo = Hierarchy.RequireJoint(PitchJoint.Joint);
            return position - orientation * pitchJointInfo.ChildPoint;
        }
        if (YawJoint.Joint != null)
        {
            return YawJoint.Joint.Position;
        }
        return GetRootInstance()?.Position ?? default;
    }

    protected bool IsMovable()
    {
        return PitchJoint.Joint != null || YawJoint.Joint != null;
    }

    protected void ComputeTurretFrame()
    {
        EngineInstance? root = GetRootInstance();
        Matrix3 parent = GetParentConnector(false)?.Orientation ?? Matrix3.Identity;

        Vector yawAxis;
        JointInfo rootJointInfo = Hierarchy.RequireJoint(root);
        if (YawJoint.Joint != null)
        {
            yawAxis = parent * rootJointInfo.Axis;
        }
        else
        {
            yawAxis = parent * (rootJointInfo.RelativeOrientation * new Vector(0.0f, 1.0f, 0.0f));
        }

        Vector pitchAxis;
        if (PitchJoint.Joint != null)
        {
            Matrix3 orientation = PitchJoint.Joint.Parent?.Orientation ?? Matrix3.Identity;
            JointInfo pitchJointInfo = Hierarchy.RequireJoint(PitchJoint.Joint);
            pitchAxis = orientation * pitchJointInfo.Axis;
        }
        else
        {
            pitchAxis = (root?.Orientation ?? Matrix3.Identity) * new Vector(1.0f, 0.0f, 0.0f);
        }

        Vector crossAxis = Vector.Cross(pitchAxis, yawAxis);
        Matrix3 frame = new Matrix3(pitchAxis.X, yawAxis.X, crossAxis.X, pitchAxis.Y, yawAxis.Y, crossAxis.Y, pitchAxis.Z, yawAxis.Z, crossAxis.Z);
        TurretFrame = parent.Transpose() * frame;
    }

    protected void DecomposeJointMotion(in Vector direction, ref float yaw, ref float pitch)
    {
        Matrix3 parent = GetParentConnector(false)?.Orientation ?? Matrix3.Identity;
        Matrix3 frame = parent * TurretFrame;
        Vector local = frame.Transpose() * direction;
        yaw = MathF.Atan2(local.X, -local.Z);
        pitch = MathF.Atan(local.Y / MathF.Sqrt(local.X * local.X + local.Z * local.Z));
    }

    protected void LocateJoints()
    {
        EngineInstance root = GetRootInstance() ?? throw new InvalidOperationException("The engine instance has no joint.");
        if (Hierarchy.RequireJoint(root).Type == JointType.Revolute)
        {
            YawJoint.Initialize(this, root);
        }
        foreach (EngineInstance child in root.Children)
        {
            JointInfo? childJointInfo = child.JointInfo;
            if (childJointInfo != null && childJointInfo.Value.Type == JointType.Revolute)
            {
                PitchJoint.Initialize(this, child);
            }
        }
        ComputeTurretFrame();
    }

    protected void LoseJoints()
    {
        YawJoint.Lose();
        PitchJoint.Lose();
    }

    public bool SetTarget(SimpleObject? newTarget, ushort subObjectId)
    {
        bool changed = newTarget != Target.Get() || subObjectId != TargetSubObjectId;
        if (changed)
        {
            TimeOnTarget = 0.0f;
            Target.CopyFrom(newTarget);
            TargetSubObjectId = subObjectId;
            if (IsMovable() && Target.Get() != null && TargetPointAge > TargetPointValidTime)
            {
                Vector lead = default;
                ComputeTargetLeadPosition(ref lead);
                float yaw = 0.0f;
                float pitch = 0.0f;
                DecomposeJointMotion(lead - GetTurretOrigin(), ref yaw, ref pitch);
                YawJoint.SetTargetAngle(-yaw);
                PitchJoint.SetTargetAngle(pitch);
            }
        }
        return changed;
    }

    public void GetTarget(ref SimpleObject? currentTarget, ref ushort subObjectId)
    {
        currentTarget = Target.Get();
        subObjectId = TargetSubObjectId;
    }

    public void SetTargetPoint(in Vector point)
    {
        TargetPoint = point - GetTurretOrigin();
        TargetPointAge = 0.0f;
    }

    public bool CanSeeTargetPoint(in Vector point, float angle)
    {
        Vector direction = point - GetBarrelWorldPosition(0);
        direction.Normalize();
        return Vector.Dot(GetBarrelWorldDirection(0), direction) > MathF.Cos(angle);
    }

    public bool CanSeeTargetObject(float angle)
    {
        if (Target.Get() == null)
        {
            return false;
        }
        if (IsMovable() && TargetPointAge > TargetPointValidTime)
        {
            return YawJoint.IsAligned(angle) && PitchJoint.IsAligned(angle);
        }
        Vector lead = default;
        if (ComputeTargetLeadPosition(ref lead))
        {
            return CanSeeTargetPoint(lead, angle);
        }
        return false;
    }

    public bool CanPointAt(in Vector point, float tolerance)
    {
        if (IsDestroyed())
        {
            return false;
        }
        float yaw = 0.0f;
        float pitch = 0.0f;
        DecomposeJointMotion(point - GetTurretOrigin(), ref yaw, ref pitch);

        float low = -tolerance;
        float high = tolerance;
        YawJoint.AddLimits(ref low, ref high);
        WrapLimits(ref low, ref high);
        if (!(low <= -yaw && -yaw <= high))
        {
            return false;
        }

        low = -tolerance;
        high = tolerance;
        PitchJoint.AddLimits(ref low, ref high);
        WrapLimits(ref low, ref high);
        return low <= pitch && pitch <= high;
    }

    public bool ComputeTargetLeadPosition(ref Vector lead)
    {
        SimpleObject? simple = Target.Get();
        if (simple == null || IsDestroyed())
        {
            return false;
        }

        Vector position = default;
        Vector velocity = default;
        EquippedObject? equippedTarget = EquippedObject.Cast(simple);
        if (TargetSubObjectId != SubObjectIds.None && equippedTarget != null)
        {
            if (!equippedTarget.GetSubObjectCenterOfMass(TargetSubObjectId, ref position))
            {
                position = simple.GetCenterOfMass();
            }
            if (!equippedTarget.GetSubObjectVelocity(TargetSubObjectId, ref velocity))
            {
                velocity = simple.GetVelocity();
            }
        }
        else
        {
            position = simple.GetCenterOfMass();
            velocity = simple.GetVelocity();
        }

        GameObject? shooter = null;
        if (Barrels.Count != 0)
        {
            shooter = Barrels[0].Hardpoint.Owner;
        }
        if (shooter == null)
        {
            shooter = Owner;
        }
        Vector relativePosition = position - shooter.GetPosition();
        Vector relativeVelocity = velocity - shooter.GetVelocity();

        float speed = GunArchetype().MuzzleVelocity;
        if (MunitionArchetype().Seeker == Archetype.Munition.SeekerType.Lock)
        {
            speed = 1000000000.0f;
        }
        float time = 0.0f;
        if (ComputeTimeToTarget(relativePosition, relativeVelocity, speed, ref time))
        {
            lead = position + relativeVelocity * time;
        }
        else
        {
            lead = position;
        }
        return true;
    }

    public float GetMunitionRange()
    {
        if (IsDestroyed())
        {
            return 0.0f;
        }
        Archetype.Munition? munition = MunitionArchetype();
        if (munition.Seeker == Archetype.Munition.SeekerType.Lock && munition.SeekerRange > 0.0f && munition.SeekerFovCosine < 1.0f)
        {
            return munition.SeekerRange;
        }
        return GunArchetype().GetMunitionRange();
    }

    public float GetSecondsTillLock()
    {
        if (MunitionArchetype().Seeker != Archetype.Munition.SeekerType.Lock)
        {
            return 0.0f;
        }
        float seconds = MunitionArchetype().TimeToLock - TimeOnTarget;
        return seconds < 0.0f ? 0.0f : seconds;
    }

    public static bool ComputeTimeToTarget(in Vector position, in Vector velocity, float speed, ref float time)
    {
        float linearTerm = Vector.Dot(position, velocity);
        float quadraticTerm = velocity.MagnitudeSquared() - speed * speed;
        float discriminant = linearTerm * linearTerm - position.MagnitudeSquared() * quadraticTerm;
        if (discriminant < 0.0)
        {
            return false;
        }
        float root = MathF.Sqrt(discriminant);
        float inverse = 1.0f / quadraticTerm;
        float timeAddingRoot = (root - linearTerm) * inverse;
        float timeSubtractingRoot = (-linearTerm - root) * inverse;
        if (timeAddingRoot > 0.0 && timeSubtractingRoot > 0.0)
        {
            time = timeAddingRoot < timeSubtractingRoot ? timeAddingRoot : timeSubtractingRoot;
        }
        else if (timeAddingRoot > 0.0)
        {
            time = timeAddingRoot;
        }
        else if (timeSubtractingRoot > 0.0)
        {
            time = timeSubtractingRoot;
        }
        else
        {
            return false;
        }
        return true;
    }

    internal const float AimTolerance = 0.05235987901687622f;

    internal static void WrapLimits(ref float low, ref float high)
    {
        while (low > 0.0)
        {
            low -= MathConstants.TwoPi;
        }
        while (high < 0.0)
        {
            high += MathConstants.TwoPi;
        }
    }
}
