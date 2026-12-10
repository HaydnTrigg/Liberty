
namespace Liberty.Client;
using static Liberty.Client.Mine_cpp;

public partial class Mine
{
    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CMINE_OBJECT, arch);
        CMine.cast(((CBase)this).cobject())!.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        ((CBase)this).cobject(CObject.Find(id, CObject.Class.CMINE_OBJECT));
        ((CBase)this).advise(true);
        return ((CBase)this).cobject() != null;
    }

    public override void update(float dt)
    {
        base.update(dt);
        update_cobject(dt);
    }

    public override void update_zone(float dt)
    {
        find_zone_once();
    }

    public override void hit_by_munition(CollisionInfo info, ushort subObj, GameObject? munition)
    {
        if (munition != null && CBeam.cast(munition) != null)
        {
            base.hit_by_munition(info, subObj, munition);
        }
    }

    public override Vector get_velocity()
    {
        if (fused)
        {
            return new Vector(0.0f, 0.0f, 0.0f);
        }
        return base.get_velocity();
    }
}

public static partial class Globals
{
    public static float HeadingAngle(float x, float y)
    {
        float ax = global::System.MathF.Abs(x);
        float ay = global::System.MathF.Abs(y);
        if (x == 0.0f && y == 0.0f)
        {
            return 0.0f;
        }

        if (ax > ay)
        {
            float a = global::System.MathF.Atan(y / ax);
            if (x > 0.0f)
            {
                return a - 1.5707964f;
            }
            return 1.5707964f - a;
        }

        float a1 = global::System.MathF.Atan(-(x / ay));
        if (y < 0.0f)
        {
            if (a1 > 0.0f)
            {
                return 3.1415927f - a1;
            }
            return -3.1415927f - a1;
        }
        return a1;
    }

    public static float RandomFloat(float max)
    {
        return CRuntime.rand() * max * (1.0f / CRuntime.RAND_MAX);
    }
}

internal static partial class Mine_cpp
{
}
