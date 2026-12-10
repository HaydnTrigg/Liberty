
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEGun_cpp;

public partial class CEGun
{
    public CEGun(CEqObj? owner, ushort id, Archetype.Gun? archetype, bool temporary) : base(GUN_TYPE, owner, id, archetype, temporary)
    {
        targetSubObj = SUBOBJ_ID_NONE;
        targetPoint = new Vector(0.0f, 0.0f, 0.0f);
        targetPointAge = float.MaxValue;
        turretFrame = Matrix3.Identity;
        timeOnTarget = 0.0f;
    }

    protected override void Destruct()
    {
        Destroy();
        target.Delete();
        base.Destruct();
    }

    public Archetype.Gun? GunArch()
    {
        return (Archetype.Gun?)archetype;
    }

    public Archetype.Munition? MunitionArch()
    {
        return (Archetype.Munition?)projectileArch;
    }

    public new static CEGun? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == GUN_TYPE)
        {
            return (CEGun)equip;
        }
        return null;
    }

    public override bool Activate(bool on)
    {
        bool was_active = IsActive();
        bool result = base.Activate(on);
        if (was_active != result)
        {
            CShip? ship = CShip.cast(owner);
            if (ship != null)
            {
                ship.set_gun_stats_dirty();
            }
        }
        return result;
    }

    public override bool Update(float delta, uint flags)
    {
        if (!base.Update(delta, flags))
        {
            return false;
        }

        if (IsMovable())
        {
            float yaw = 0.0f;
            float pitch = 0.0f;
            targetPointAge += delta;
            if (targetPointAge < TARGET_POINT_VALID_TIME)
            {
                DecomposeJointMotion(targetPoint, ref yaw, ref pitch);
            }
            else if (target.get() != null)
            {
                Vector lead = default;
                ComputeTgtLeadPosition(ref lead);
                DecomposeJointMotion(lead - GetTurretOrigin(), ref yaw, ref pitch);
            }
            else
            {
                yaw = 0.0f;
                pitch = 0.0f;
            }
            joint1.SetTargetAngle(-yaw);
            joint2.SetTargetAngle(pitch);
        }

        if (target.get() != null && MunitionArch()!.timeToLock > 0.0f)
        {
            if (CanSeeTargetObject(AIM_TOLERANCE))
            {
                timeOnTarget += delta;
            }
            else
            {
                timeOnTarget = 0.0f;
            }
        }
        return true;
    }

    public override bool Connect(string? hardpoint)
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
        if (result != FIRE_SUCCESS)
        {
            return result;
        }
        if (!CanSeeTargetPoint(target, MUZZLE_CONE_ANGLE * MathConstants.DegreesToRadians))
        {
            return FIRE_GUN_ANGLE;
        }
        CShip? ship = CShip.cast(owner);
        if (ship != null && ship.is_cruise_active())
        {
            return FIRE_CRUISE_ACTIVE;
        }
        return FIRE_SUCCESS;
    }

    public override void ConsumeFireResources()
    {
        base.ConsumeFireResources();
        timeOnTarget = 0.0f;
    }

    protected override void ComputeLaunchInfo_OneBarrel(ProjLaunchInfo launch, int barrel, in Vector aim)
    {
        if (!is_guided())
        {
            Vector owner_velocity = owner!.get_velocity();
            Vector velocity = default;
            ComputeProjectilePosAndVelocity_OneBarrel(ref launch.position, ref velocity, barrel, aim);
            launch.velocity = owner_velocity + velocity;
            launch.orientation = LookMatrix(launch.velocity);
        }
        else
        {
            base.ComputeLaunchInfo_OneBarrel(launch, barrel, aim);
        }

        if (GunArch()!.dispersionAngle > 0.0f)
        {
            Vector axis = Vector.Cross(RandomVector(1.0f), launch.velocity);
            float dispersion = GunArch()!.dispersionAngle;
            float speed = launch.velocity.Magnitude();
            float length = global::System.MathF.Tan((CRuntime.rand() / 32768.0f) * dispersion) * speed;
            axis.Resize(length);
            launch.velocity += axis;
            launch.velocity.Resize(speed);
            launch.orientation = LookMatrix(launch.velocity);
        }

        if (MunitionArch()!.seeker == Archetype.Munition.SeekerType.Lock && GetSecondsTillLock() <= 0.0f && target.get() != null)
        {
            launch.target = target.get();
            launch.targetSubObj = targetSubObj;
        }
    }

    public bool IsJointInMotion()
    {
        return !joint1.settled || !joint2.settled;
    }

    public Vector GetTurretOrigin()
    {
        if (joint2.joint != -1)
        {
            Matrix3 orientation = DALib.Engine.GetOrientation(joint2.joint);
            Vector position = DALib.Engine.GetPosition(joint2.joint);
            global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(joint2.joint);
            return position - orientation * info!.Value.ChildPoint;
        }
        if (joint1.joint != -1)
        {
            return DALib.Engine.GetPosition(joint1.joint);
        }
        return DALib.Engine.GetPosition(GetRootIndex());
    }

    protected bool IsMovable()
    {
        return joint2.joint != -1 || joint1.joint != -1;
    }

    protected void ComputeTurretFrame()
    {
        int root = GetRootIndex();
        Matrix3 parent = DALib.Engine.GetOrientation(GetParentConnector(false));

        Vector up;
        global::Liberty.Engine.Scene.JointInfo? root_info = DALib.Engine.GetJointInfo(root);
        if (joint1.joint != -1)
        {
            up = parent * root_info!.Value.Axis;
        }
        else
        {
            up = parent * (root_info!.Value.RelativeOrientation * new Vector(0.0f, 1.0f, 0.0f));
        }

        Vector right;
        if (joint2.joint != -1)
        {
            Matrix3 orientation = DALib.Engine.GetOrientation(DALib.Engine.GetInstanceParent(joint2.joint));
            global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(joint2.joint);
            right = orientation * info!.Value.Axis;
        }
        else
        {
            right = DALib.Engine.GetOrientation(root) * new Vector(1.0f, 0.0f, 0.0f);
        }

        Vector k = Vector.Cross(right, up);
        Matrix3 frame = new Matrix3(right.X, up.X, k.X, right.Y, up.Y, k.Y, right.Z, up.Z, k.Z);
        turretFrame = parent.Transpose() * frame;
    }

    protected void DecomposeJointMotion(in Vector direction, ref float yaw, ref float pitch)
    {
        Matrix3 parent = DALib.Engine.GetOrientation(GetParentConnector(false));
        Matrix3 frame = parent * turretFrame;
        Vector local = frame.Transpose() * direction;
        yaw = global::System.MathF.Atan2(local.X, -local.Z);
        pitch = global::System.MathF.Atan(local.Y / global::System.MathF.Sqrt(local.X * local.X + local.Z * local.Z));
    }

    protected void LocateJoints()
    {
        int root = GetRootIndex();
        if (DALib.Engine.GetJointInfo(root)!.Value.Type == global::Liberty.Engine.Scene.JointType.Revolute)
        {
            joint1.Init(this, root);
        }
        for (int child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(child);
            if (info != null && info.Value.Type == global::Liberty.Engine.Scene.JointType.Revolute)
            {
                joint2.Init(this, child);
            }
        }
        ComputeTurretFrame();
    }

    protected void LoseJoints()
    {
        joint1.Lose();
        joint2.Lose();
    }

    public bool SetTarget(CSimple? new_target, ushort sub_obj)
    {
        bool changed = new_target != target.get() || sub_obj != targetSubObj;
        if (changed)
        {
            timeOnTarget = 0.0f;
            target.CopyFrom(new_target);
            targetSubObj = sub_obj;
            if (IsMovable() && target.get() != null && targetPointAge > TARGET_POINT_VALID_TIME)
            {
                Vector lead = default;
                ComputeTgtLeadPosition(ref lead);
                float yaw = 0.0f;
                float pitch = 0.0f;
                DecomposeJointMotion(lead - GetTurretOrigin(), ref yaw, ref pitch);
                joint1.SetTargetAngle(-yaw);
                joint2.SetTargetAngle(pitch);
            }
        }
        return changed;
    }

    public void GetTarget(ref CSimple? current_target, ref ushort sub_obj)
    {
        current_target = target.get();
        sub_obj = targetSubObj;
    }

    public void SetTargetPoint(in Vector point)
    {
        targetPoint = point - GetTurretOrigin();
        targetPointAge = 0.0f;
    }

    public bool CanSeeTargetPoint(in Vector point, float angle)
    {
        Vector direction = point - GetBarrelPosWS(0);
        direction.Normalize();
        return Vector.Dot(GetBarrelDirWS(0), direction) > global::System.MathF.Cos(angle);
    }

    public bool CanSeeTargetObject(float angle)
    {
        if (target.get() == null)
        {
            return false;
        }
        if (IsMovable() && targetPointAge > TARGET_POINT_VALID_TIME)
        {
            return joint1.IsAligned(angle) && joint2.IsAligned(angle);
        }
        Vector lead = default;
        if (ComputeTgtLeadPosition(ref lead))
        {
            return CanSeeTargetPoint(lead, angle);
        }
        return false;
    }

    protected bool GetTargetObjectPos(ref Vector position)
    {
        CSimple? simple = target.get();
        if (simple == null)
        {
            return false;
        }
        CEqObj? @object = CEqObj.cast(simple);
        if (targetSubObj == SUBOBJ_ID_NONE || @object == null || !@object.get_sub_obj_center_of_mass(targetSubObj, ref position))
        {
            position = simple.get_center_of_mass();
        }
        return true;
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
        joint1.AddLimits(ref low, ref high);
        wrap_limits(ref low, ref high);
        if (!(low <= -yaw && -yaw <= high))
        {
            return false;
        }

        low = -tolerance;
        high = tolerance;
        joint2.AddLimits(ref low, ref high);
        wrap_limits(ref low, ref high);
        return low <= pitch && pitch <= high;
    }

    public bool ComputeTgtLeadPosition(ref Vector lead)
    {
        CSimple? simple = target.get();
        if (simple == null || IsDestroyed())
        {
            return false;
        }

        Vector position = default;
        Vector velocity = default;
        CEqObj? @object = CEqObj.cast(simple);
        if (targetSubObj != SUBOBJ_ID_NONE && @object != null)
        {
            if (!@object.get_sub_obj_center_of_mass(targetSubObj, ref position))
            {
                position = simple.get_center_of_mass();
            }
            if (!@object.get_sub_obj_velocity(targetSubObj, ref velocity))
            {
                velocity = simple.get_velocity();
            }
        }
        else
        {
            position = simple.get_center_of_mass();
            velocity = simple.get_velocity();
        }

        CObject? shooter = null;
        if (!barrels.empty())
        {
            shooter = (CObject?)DALib.Engine.GetUserObject(barrels[0].hardpoint);
        }
        if (shooter == null)
        {
            shooter = owner;
        }
        Vector relative_position = position - shooter!.get_position();
        Vector relative_velocity = velocity - shooter.get_velocity();

        float speed = GunArch()!.muzzleVelocity;
        if (MunitionArch()!.seeker == Archetype.Munition.SeekerType.Lock)
        {
            speed = 1000000000.0f;
        }
        float time = 0.0f;
        if (ComputeTimeToTgt(relative_position, relative_velocity, speed, ref time))
        {
            lead = position + relative_velocity * time;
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
        Archetype.Munition? munition = MunitionArch();
        if (munition!.seeker == Archetype.Munition.SeekerType.Lock && munition.seekerRange > 0.0f && munition.seekerFovDeg < 1.0f)
        {
            return munition.seekerRange;
        }
        return GunArch()!.get_munition_range();
    }

    public float GetSecondsTillLock()
    {
        if (MunitionArch()!.seeker != Archetype.Munition.SeekerType.Lock)
        {
            return 0.0f;
        }
        float seconds = MunitionArch()!.timeToLock - timeOnTarget;
        return seconds < 0.0f ? 0.0f : seconds;
    }

    public static bool ComputeTimeToTgt(in Vector position, in Vector velocity, float speed, ref float time)
    {
        float b = Vector.Dot(position, velocity);
        float a = velocity.MagnitudeSquared() - speed * speed;
        float d = b * b - position.MagnitudeSquared() * a;
        if (d < 0.0)
        {
            return false;
        }
        float root = global::System.MathF.Sqrt(d);
        float inverse = 1.0f / a;
        float t1 = (root - b) * inverse;
        float t2 = (-b - root) * inverse;
        if (t1 > 0.0 && t2 > 0.0)
        {
            time = t1 < t2 ? t1 : t2;
        }
        else if (t1 > 0.0)
        {
            time = t1;
        }
        else if (t2 > 0.0)
        {
            time = t2;
        }
        else
        {
            return false;
        }
        return true;
    }
}

public partial class CEGun
{
    public partial class JointChannel
    {
        public void SetTargetAngle(float angle)
        {
            if (joint != -1 && global::System.MathF.Abs(angle - current) > AIM_TOLERANCE * 0.1f)
            {
                AnimDB.Add(this);
            }
            target = angle;
        }

        public void AddLimits(ref float low, ref float high)
        {
            if (joint != -1)
            {
                global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(joint);
                low += info!.Value.Min0;
                high += info.Value.Max0;
            }
        }

        public void Init(CEGun? owner_gun, int instance)
        {
            gun = owner_gun;
            joint = instance;
            global::Liberty.Engine.Scene.JointInfo? info = DALib.Engine.GetJointInfo(joint);
            if (info != null && global::System.MathF.Abs(info.Value.Min0 - info.Value.Max0) >= TWO_PI)
            {
                limited = false;
            }
            if (!DALib.Engine.GetJointState(joint, global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.Span<float>(ref current)))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: ID(0x%X) Failed to get_joint_state() for gun.  Get Scott. ARCH(%s) FILE(%s)",
                    "Common/CEGun.cpp", 603, gun!.GetOwner()!.id, gun.EquipArch()!.archID.get_string(), gun.EquipArch()!.archName.get_string());
            }
        }

        public override void Update(float delta)
        {
            float difference = target - current;
            if (!limited)
            {
                if (difference > MathConstants.Pi)
                {
                    difference -= TWO_PI;
                }
                else if (difference < -MathConstants.Pi)
                {
                    difference += TWO_PI;
                }
            }
            float angle = current;
            float step = (gun != null ? gun.GunArch()!.turnRate : 0.0f) * delta;
            if (global::System.MathF.Abs(difference) < step)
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
                angle -= TWO_PI;
            }
            else if (angle < -MathConstants.Pi)
            {
                angle += TWO_PI;
            }
            DALib.Engine.SetJointState(joint, global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.ReadOnlySpan<float>(in angle));
            DALib.Engine.GetJointState(joint, global::Liberty.Engine.Scene.JointStateType.Basic, new global::System.Span<float>(ref angle));
            settled = global::System.MathF.Abs(current - angle) < 0.0001;
            current = angle;
        }
    }
}

internal static partial class CEGun_cpp
{
    internal const float TWO_PI = 6.2831854820251465f;
    internal const float AIM_TOLERANCE = 0.05235987901687622f;

    internal static void wrap_limits(ref float low, ref float high)
    {
        while (low > 0.0)
        {
            low -= TWO_PI;
        }
        while (high < 0.0)
        {
            high += TWO_PI;
        }
    }
}
