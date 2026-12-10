using static Liberty.Game.Common.CmnMisc_cpp;

namespace Liberty.Game.Common;

public partial class MPCritSec
{
    public MPCritSec()
    {
        initialized = false;
    }

    protected virtual void Destruct()
    {
        if (initialized)
        {
            initialized = false;
        }
    }

    public void Delete() => Destruct();

    public void @lock()
    {
        if (!SinglePlayer())
        {
            if (!initialized)
            {
                section = new object();
                initialized = true;
            }
            global::System.Threading.Monitor.Enter(section);
        }
    }

    public void unlock()
    {
        if (!SinglePlayer())
        {
            global::System.Threading.Monitor.Exit(section);
        }
    }
}

public static partial class Globals
{
    public static void DebugPrint(string? arg0, params object?[] args)
    {
    }

    public static void GetFileSysPath(ref string path, string? file_name, global::Liberty.Files.FileSystems.FileSystem? file_system)
    {
        if (file_name == null)
        {
            path = "";
            return;
        }
        bool absolute = CRuntime.CharAt(file_name, 0) == '\\' || (CRuntime.CharAt(file_name, 0) != '\0' && CRuntime.CharAt(file_name, 1) == ':');
        if (absolute)
        {
            path = file_name;
            return;
        }
        if (file_system == null && (file_system = DALib.Data) == null)
        {
            path = "";
            return;
        }
        string directory = Text.Fit(file_system.GetFileName(), CRuntime.MAX_PATH - 1);
        path = CRuntime._makepath(null, directory, file_name, null);
    }

    internal static string GetFullFilename_full_filename = "";

    public static string? GetFullFilename(string? file_name)
    {
        string directory;
        string path;

        directory = Text.Fit(DALib.Data!.GetFileName(), CRuntime.MAX_PATH - 1);
        path = CRuntime._makepath(null, directory, file_name, null);
        GetFullFilename_full_filename = CRuntime._fullpath(path, CRuntime.MAX_PATH) ?? GetFullFilename_full_filename;
        return GetFullFilename_full_filename;
    }

    public static bool GetUserDataPath(ref string path)
    {
        return get_user_folder((int)global::Liberty.Platform.UserFolder.Data, ref path);
    }

    public static bool GetUserLocalDataPath(ref string path)
    {
        return get_user_folder((int)global::Liberty.Platform.UserFolder.LocalData, ref path);
    }

    public static bool GetScreenShotPath(ref string path)
    {
        return get_user_folder((int)global::Liberty.Platform.UserFolder.ScreenShots, ref path);
    }

    public static void DAEngine_create_filesystem(string? path, ref global::Liberty.Files.FileSystems.FileSystem? file_system, string? implementation)
    {
        file_system = null;
        if (path != null && CRuntime.CharAt(path, 0) != '\0')
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(path, implementation);
            DALib.Data!.CreateInstance(desc, out file_system);
            if (file_system == null)
            {
                COMMON_ERROR("Common/CmnMisc.cpp", 169, "Could not load file %s\n", path);
            }
        }
    }

    public static void BuildDirectory(string? path)
    {
        string buffer;
        buffer = Text.Fit(path!, CRuntime.MAX_PATH - 1);

        buffer = buffer.Replace('/', '\\');

        int p = 0;
        while (CRuntime.CharAt(buffer, p) != '\0')
        {
            int slash = buffer.IndexOf('\\', p);
            string directory = slash != -1 ? buffer.Substring(0, slash) : buffer;
            if (CRuntime.CharAt(directory, 0) != '\0' && CRuntime._access(directory, 0) != 0)
            {
                CRuntime._mkdir(directory);
            }
            if (slash == -1)
            {
                break;
            }
            p = slash + 1;
        }
    }

    public static bool PlayerTrailAvailable = false;

    public static void SetMultiPlayer(bool multi_player)
    {
        single_player = !multi_player;
    }

    public static bool SinglePlayer()
    {
        return single_player;
    }

    public static void SetIsMPServer(bool is_server)
    {
        mp_server = is_server;
        if (is_server)
        {
            single_player = false;
        }
    }

    public static bool IsMPServer()
    {
        return mp_server;
    }

    public static void CleanUpDatabases()
    {
        Reputation.Vibe.FreeDynamic();
    }

    public static void WideToHex(string? text, ref string hex)
    {
        string result = "";
        for (int i = 0; CRuntime.CharAt(text!, i) != 0; i++)
        {
            result += CFormat.Sprintf("%04x", (int)text![i]);
        }
        hex = result;
    }

    public static void HexToWide(string? hex, ref string text)
    {
        for (int p = 0; CRuntime.CharAt(hex!, p) != '\0'; p++)
        {
            if (!CRuntime.isxdigit(hex![p]))
            {
                text = hex;
                return;
            }
        }

        string @out = "";
        int at = 0;
        while (CFormat.Sscanf(hex!.Substring(at), "%04x%n", out ScanValues scanned) == 1)
        {
            @out += (char)(ushort)scanned.Int(0);
            at += scanned.Int(1);
        }
        int end = @out.IndexOf('\0');
        text = end < 0 ? @out : @out.Substring(0, end);
    }

    internal static string filetime_to_wstring_text = "";

    public static string? filetime_to_wstring(FILETIME time)
    {
        if (time.dwHighDateTime == 0 && time.dwLowDateTime == 0)
        {
            filetime_to_wstring_text = "";
            return filetime_to_wstring_text;
        }

        global::System.DateTime system_time;
        string date;
        string clock;
        string wide_date;
        string wide_clock;

        system_time = CRuntime.FileTimeToSystemTime(time);
        clock = Text.Fit(CRuntime.GetShortTime24(system_time), 63);
        date = Text.Fit(CRuntime.GetShortDate(system_time), 63);
        wide_clock = clock;
        wide_date = date;
        filetime_to_wstring_text = wide_date;
        filetime_to_wstring_text += " ";
        filetime_to_wstring_text += wide_clock;
        return filetime_to_wstring_text;
    }

    public static string? safe_strcpy(ref string target, int size, string? text)
    {
        target = Text.Fit(text!, size - 1);
        return target;
    }

    public static string? safe_strcat(ref string target, int size, string? text)
    {
        int length = target.Length;
        if (length >= size)
        {
            return null;
        }
        target += Text.Fit(text!, size - length - 1);
        return target;
    }

    public static string? safe_wcscpy(ref string target, int size, string? text)
    {
        int count = size / sizeof(ushort);
        target = Text.Fit(text!, count - 1);
        return target;
    }

    public static uint select_option_from_string(ref string text, option_spec[] specs, int count, string? arg3)
    {
        if (CRuntime.strtok(ref text, ",;/ ") != null)
        {
            for (int i = 0; i < count; i++)
            {
                if (CRuntime.StrICmp(text, specs[i].name) == 0)
                {
                    return specs[i].value;
                }
            }
        }
        return unchecked((uint)(-1));
    }

    public static void CompoundInstanceAnalyze(int instance, global::System.Action<int, object?>? callback, object? context)
    {
        callback!(instance, context);
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, global::Liberty.Engine.Scene.SceneEngine.InvalidIndex);
            child != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
            child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            CompoundInstanceAnalyze(child, callback, context);
        }
    }

    public static int CompoundInstanceCount(int instance)
    {
        int count = 0;
        CompoundInstanceAnalyze(instance, (_, _) => { ++count; }, null);
        return count;
    }

    public static void CompoundInstanceList(int instance, ref int count, ref int[] list)
    {
        count = CompoundInstanceCount(instance);
        list = new int[count];
        int[] array = list;
        int next = 0;
        CompoundInstanceAnalyze(instance, (instance, _) => { array[next++] = instance; }, null);
    }

    public static int CompoundInstanceFindFirstName(int instance, string? name)
    {
        NameSearch search = new() { name = name, found = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex };
        CompoundInstanceAnalyze(instance, find_part_name, search);
        return search.found;
    }

    public static Vector RandomVector(float length)
    {
        Vector v = default;
        v.X = (float)(CRuntime.rand() - CRuntime.RAND_MAX / 2);
        v.Y = (float)(CRuntime.rand() - CRuntime.RAND_MAX / 2);
        v.Z = (float)(CRuntime.rand() - CRuntime.RAND_MAX / 2);
        v *= length / v.Magnitude();
        return v;
    }

    public static Matrix3 LookMatrix(in Vector direction)
    {
        Vector k;
        float length = direction.Magnitude();
        if (length > 0.0001)
        {
            k = direction * (float)(-1.0 / length);
        }
        else
        {
            k = new Vector(1.0f, 0.0f, 0.0f);
        }

        Vector side;
        if (global::System.Math.Abs((double)k.X) < 0.0001 && global::System.Math.Abs((double)k.Y) < 0.0001)
        {
            side = new Vector(1.0f, 0.0f, 0.0f);
        }
        else
        {
            side = new Vector(k.Y, -k.X, 0.0f);
        }

        Vector j = Vector.Cross(k, side);
        j.Normalize();
        Vector i = Vector.Cross(j, k);
        return new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
    }

    public static Matrix3 LookMatrixYup(in Vector direction)
    {
        Vector k;
        float length_squared = direction.MagnitudeSquared();
        if (length_squared > 0.0001)
        {
            k = direction * (float)(-1.0 / global::System.Math.Sqrt(length_squared));
        }
        else
        {
            k = new Vector(0.0f, 0.0f, -1.0f);
        }

        Vector side;
        if (global::System.Math.Abs((double)k.X) < 0.0001 && global::System.Math.Abs((double)k.Z) < 0.0001)
        {
            side = new Vector(1.0f, 0.0f, 0.0f);
        }
        else
        {
            side = new Vector(k.Z, 0.0f, -k.X);
        }

        Vector j = Vector.Cross(k, side);
        j.Normalize();
        Vector i = Vector.Cross(j, k);
        return new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
    }

    public static Matrix3 GetDirectionMatrix(in Transform transform, in Vector target)
    {
        Matrix3 orientation = transform.Orientation;
        Vector k = transform.Translation - target;
        if (k.X == 0.0f && k.Y == 0.0f && k.Z == 0.0f)
        {
            return orientation;
        }

        k *= (float)(1.0 / k.Magnitude());

        Vector i;
        Vector j;
        if (global::System.Math.Abs((double)Vector.Dot(orientation.GetJ(), k)) > 0.98)
        {
            j = orientation.GetI();
            i = j - k * Vector.Dot(j, k);
            i.Normalize();
            j = Vector.Cross(k, i);
        }
        else
        {
            i = orientation.GetJ();
            j = i - k * Vector.Dot(i, k);
            j.Normalize();
            i = Vector.Cross(j, k);
        }
        return new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
    }

    public static Matrix3 RotateMatrix(in Vector angles)
    {
        Matrix3 m = Matrix3.Identity;

        Matrix3 rotation = default;
        if (global::System.Math.Abs(angles.Y) > 0.01)
        {
            rotation.ComposeRotation(YAW, angles.Y);
            m = m * rotation;
        }
        if (global::System.Math.Abs(angles.X) > 0.01)
        {
            rotation.ComposeRotation(PITCH, angles.X);
            m = m * rotation;
        }
        if (global::System.Math.Abs(angles.Z) > 0.01)
        {
            rotation.ComposeRotation(ROLL, angles.Z);
            m = m * rotation;
        }
        return m;
    }

    public static Matrix3 EulerMatrix(in Vector angles)
    {
        Vector r = angles * (MathConstants.Pi / 180.0f);
        double sx = global::System.Math.Sin(r.X);
        double cx = global::System.Math.Cos(r.X);
        double sy = global::System.Math.Sin(r.Y);
        double cy = global::System.Math.Cos(r.Y);
        double sz = global::System.Math.Sin(r.Z);
        double cz = global::System.Math.Cos(r.Z);
        float sxsy = (float)(sx * sy);
        float cxsz = (float)(cx * sz);
        float cxcz = (float)(cx * cz);

        Matrix3 m = new Matrix3();
        m.M00 = (float)(cy * cz);
        m.M01 = (float)(sxsy * cz - cxsz);
        m.M02 = (float)(cxcz * sy + sx * sz);
        m.M10 = (float)(cy * sz);
        m.M11 = (float)(sxsy * sz + cxcz);
        m.M12 = (float)(cxsz * sy - sx * cz);
        m.M20 = (float)(-sy);
        m.M21 = (float)(cy * sx);
        m.M22 = (float)(cy * cx);
        return m;
    }

    public static float GetSphereIntersectVol(float distance, float radius1, float radius2)
    {
        float r = radius1 < radius2 ? radius1 : radius2;
        float R = radius1 < radius2 ? radius2 : radius1;

        if (R - r > distance)
        {
            return r * r * r * (4.0f / 3.0f * MathConstants.Pi);
        }
        if (R + r < distance)
        {
            return 0.0f;
        }

        float x = (distance * distance + r * r - R * R) / (2.0f * distance);
        float y = distance - x;
        return (R * R * R + r * r * r) * (2.0f / 3.0f * MathConstants.Pi) - (y * R * R + x * r * r - x * x * x / 3.0f - y * y * y / 3.0f) * MathConstants.Pi;
    }

    public static int get_projected_bounding_sphere(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector center, float radius, ref float x, ref float y, ref float r, ref float depth)
    {
        Vector view = new Transform(camera!.Orientation, camera.Position).InverseRotateTranslate(center);
        if (view.Z > -camera.ZNear)
        {
            return 0;
        }

        depth = -view.Z;

        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float cx = (pane.X1 - pane.X0) * 0.5f + pane.X0;
        float cy = (pane.Y1 - pane.Y0) * 0.5f + pane.Y0;
        float w = (float)(-1.0 / view.Z);
        float px = view.X * w;

        x = camera.Hpc * camera.ZNear * px + cx;
        y = camera.Vpc * camera.ZNear * (view.Y * w) + cy;

        float distance = global::System.MathF.Sqrt(view.Y * view.Y + (view.X * view.X + view.Z * view.Z));
        if (radius > distance)
        {
            radius = distance;
        }

        float dx = global::System.MathF.Abs(x - cx);
        float dy = global::System.MathF.Abs(y - cy);
        px = global::System.MathF.Abs(px);
        float angle = global::System.MathF.Atan(px);
        float spread = global::System.MathF.Asin(radius / distance);
        float edge = px - global::System.MathF.Tan(angle - spread);

        r = camera.Hpc * edge * camera.ZNear;
        return ((pane.X1 - pane.X0 + 1) >> 1) + r > dx && dy < ((pane.Y1 - pane.Y0 + 1) >> 1) + r ? 1 : 0;
    }

    public static int get_projected_bounding_box(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector center, float radius, ref global::Liberty.Engine.Cameras.ViewPane rect, ref float depth)
    {
        float x = 0;
        float y = 0;
        float r = 0;
        if (get_projected_bounding_sphere(camera, center, radius, ref x, ref y, ref r, ref depth) != 0)
        {
            rect.X0 = FloatToInt(x - r);
            rect.Y0 = FloatToInt(y - r);
            rect.X1 = FloatToInt(x + r);
            rect.Y1 = FloatToInt(y + r);
            return 1;
        }
        return 0;
    }
}

internal static partial class CmnMisc_cpp
{
    internal const uint PITCH = 0;
    internal const uint YAW = 1;
    internal const uint ROLL = 2;

    internal static bool single_player = true;
    internal static bool mp_server = false;

    public partial class NameSearch
    {
        public string? name;
        public int found;
    }

    internal static void find_part_name(int instance, object? context)
    {
        NameSearch search = (NameSearch)context!;
        if (search.found != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            return;
        }
        string? part = DALib.Engine.GetInstancePartName(instance).Name;
        if (part == null)
        {
            part = "";
        }
        if (CRuntime.StrICmp(part, search.name) == 0)
        {
            search.found = instance;
        }
    }

    internal static bool get_user_folder(int folder, ref string path)
    {
        string? wide = global::Liberty.Platform.UserFolders.Get((global::Liberty.Platform.UserFolder)folder);
        if (wide != null && wide.Length < CRuntime.MAX_PATH)
        {
            path = wide;
            return true;
        }
        path = "";
        return false;
    }
}
