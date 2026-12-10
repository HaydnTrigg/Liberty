
namespace Liberty.Game.Common;

public partial class CEGun : CELauncher
{
    public partial class JointChannel : AnimDB.VChannel
    {
        public JointChannel()
        {
            gun = null;
            joint = -1;
            limited = true;
            target = 0.0f;
            current = 0.0f;
            settled = true;
        }

        public override int GetInstance()
        {
            return joint;
        }

        public void Lose()
        {
            if (joint != -1)
            {
                AnimDB.Rem(this);
            }

            gun = null;
            joint = -1;
            limited = true;
            target = 0.0f;
            current = 0.0f;
            settled = true;
        }

        public bool IsAligned(float tolerance)
        {
            if (joint != -1)
            {
                float difference = global::System.MathF.Abs(current - target);
                if (!limited && difference > MathConstants.Pi)
                {
                    difference = 2.0f * MathConstants.Pi - difference;
                }

                return difference < tolerance;
            }

            return true;
        }

        public CEGun? gun;
        public int joint;
        public bool limited;
        public float target;
        public float current;
        public bool settled;
    }

    public bool is_guided()
    {
        return MunitionArch()!.is_guided();
    }

    protected const float TARGET_POINT_VALID_TIME = 2.0f;
    public CEGun.JointChannel joint1 = new();
    public CEGun.JointChannel joint2 = new();
    public Matrix3 turretFrame;
    public Watcher<CSimple> target = new();
    public ushort targetSubObj;
    public Vector targetPoint;
    public float targetPointAge;
    public float timeOnTarget;
}
