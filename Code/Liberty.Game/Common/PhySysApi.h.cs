
namespace Liberty.Game.Common;

public static partial class Globals
{
    public static global::Liberty.Engine.Mathematics.Vector to_phy(in Vector v)
    {
        return v;
    }

    public static global::Liberty.Engine.Mathematics.Quaternion to_phy(in Quaternion q)
    {
        return q;
    }

    public static Vector to_vector(global::Liberty.Engine.Mathematics.Vector v)
    {
        return v;
    }
}
