global using static Liberty.Game.Server.ServerInternal_h;

namespace Liberty.Game.Server;

public static partial class CObjectClassOf<T> where T : CObject
{
    public static readonly CObject.Class value =
        typeof(T) == typeof(CSimple) ? CObject.Class.CSIMPLE_MASK :
        typeof(T) == typeof(CProjectile) ? CObject.Class.CPROJECTILE_MASK :
        typeof(T) == typeof(CMunition) ? CObject.Class.CMUNITION_MASK :
        typeof(T) == typeof(CEqObj) ? CObject.Class.CEQOBJ_MASK :
        typeof(T) == typeof(CShip) ? CObject.Class.CSHIP_OBJECT :
        typeof(T) == typeof(CSolar) ? CObject.Class.CSOLAR_OBJECT :
        typeof(T) == typeof(CLoot) ? CObject.Class.CLOOT_OBJECT :
        typeof(T) == typeof(CBeam) ? CObject.Class.CBEAM_OBJECT :
        typeof(T) == typeof(CGuided) ? CObject.Class.CGUIDED_OBJECT :
        typeof(T) == typeof(CMine) ? CObject.Class.CMINE_OBJECT :
        typeof(T) == typeof(CCounterMeasure) ? CObject.Class.CCOUNTERMEASURE_OBJECT :
        throw new global::System.InvalidOperationException("CObjectClassOf<" + typeof(T).Name + "> has no specialization");
}

public static partial class Globals
{

    public const uint ID_MASK = 0x3FFFFFFF;

    public static string? CopyTruncated(ref string dest, int size, string? source)
    {
        dest = Text.Fit(source, size - 1);
        return dest;
    }

    public static T? CObjectCast<T>(CObject? @object) where T : CObject
    {
        uint bits = (uint)CObjectClassOf<T>.value;
        return @object != null && ((uint)@object.objectClass & bits) == bits ? (T)@object : null;
    }

    public static T? CObjectCast<T>(CBase? @base) where T : CObject
    {
        return @base != null ? CObjectCast<T>(@base.cobj) : null;
    }

    public static IClient? pClient;
    public static IChatClient? pChatClient;
    public static ServerStats serverStats = new();
    public static string initialWorld { get; set => field = Text.Fit(value, 259); } = "";

    public const ushort CHAT_STYLE_UNIVERSE = 0xD681;

    public static bool allowPvP = true;

    public static GameObject? FindGameObject(uint id)
    {
        GameObject? @object = null;
        StarSystem? system = null;
        if (!FindObject(id, ref @object, ref system))
        {
            @object = null;
        }
        return @object;
    }
}

public static partial class ServerInternal_h
{

    public static int SERVER_ERROR(string file, int line, string format, params object?[] args) =>
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: " + format, [file, line, .. args]);

    public static int SERVER_WARNING(string file, int line, string format, params object?[] args) =>
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: " + format, [file, line, .. args]);

    public static int SERVER_LOG(string format, params object?[] args) =>
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "LOG: " + format, args);
}
