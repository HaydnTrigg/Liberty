
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ContentIni_cpp;

public static partial class Globals
{
    public static bool OpenDataIni(string? file, INI_Reader ini)
    {
        string directory;
        string path;

        directory = Text.Fit(Pub.GetDataPath()!.GetFileName(), CRuntime.MAX_PATH - 1);
        path = CRuntime._makepath(null, directory, file, null);
        return ini.open(path, false);
    }

    public static float GetDistanceSquared(uint a, uint b)
    {
        Vector position_a = default;
        Vector position_b = default;
        Matrix3 orientation = default;

        if (Pub.SpaceObj.GetLocation(a, ref position_a, ref orientation) != 0)
        {
            return -1.0f;
        }
        if (Pub.SpaceObj.GetLocation(b, ref position_b, ref orientation) != 0)
        {
            return -1.0f;
        }
        return (position_a - position_b).MagnitudeSquared();
    }

    public static float GetDistanceSquared(uint @object, Vector position)
    {
        Vector location = default;
        Matrix3 orientation = default;

        if (Pub.SpaceObj.GetLocation(@object, ref location, ref orientation) != 0)
        {
            return -1.0f;
        }
        return (location - position).MagnitudeSquared();
    }

    public static void GetRandomPlacement(in Transform origin, float angle, float distance, ref Transform placement)
    {
        Vector offset = new((float)(global::System.Math.Cos(angle) * distance), 0.0f, (float)(-(global::System.Math.Sin(angle) * distance)));
        placement.Translation = origin.RotateTranslate(offset);

        Vector k = placement.Translation - origin.Translation;
        k.Normalize();
        Vector i = Vector.Cross(new Vector(0.0f, 1.0f, 0.0f), k);
        i.Normalize();
        Vector j = -Vector.Cross(i, k);

        placement.Orientation = new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
    }
}

internal static partial class ContentIni_cpp
{
}
