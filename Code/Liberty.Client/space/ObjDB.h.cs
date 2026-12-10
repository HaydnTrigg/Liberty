global using static Liberty.Client.ObjDBKind;

namespace Liberty.Client;

public enum ObjDBKind
{
    OBJDB_ANY = 0,
    OBJDB_SHIP = 1,
    OBJDB_SOLAR = 2,
    OBJDB_BEAM = 3,
    OBJDB_GUIDED = 4,
    OBJDB_MINE = 5,
    OBJDB_COUNTERMEASURE = 6,
    OBJDB_LOOT = 7,
    OBJDB_ASTEROID = 8,
    OBJDB_DYNAMIC_ASTEROID = 9,
    OBJDB_OBJECT = 10,
}

public partial class ObjDB_LargeObjects
{
    public StdVector<GameObject?>.Iterator it = new();
}

public static partial class Globals
{
    public static IObjDB? clientObjDB = ObjDB_cpp.objDB;
    public static float objectRange = 10000.0f;
}
