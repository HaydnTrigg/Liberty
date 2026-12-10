
namespace Liberty.Game.Common;

public partial class CAsteroid : CSimple
{
    public new partial class CreateParms : CSimple.CreateParms
    {
        public CreateParms()
        {
            asteroidID = 0;
            cubeID = 0;
            mine = false;
            instantKill = false;
            ownerField = null;
        }

        public uint asteroidID;
        public uint cubeID;
        public bool mine;
        public bool instantKill;
        public CmnAsteroid.CAsteroidField? ownerField;
    }

    public uint get_asteroid_id()
    {
        return asteroidID;
    }

    public bool is_mine()
    {
        return mine;
    }

    public bool is_instant_kill()
    {
        return instantKill;
    }

    public CmnAsteroid.CAsteroidField? get_owner_field()
    {
        return ownerField;
    }

    public void set_system(uint sys)
    {
        asteroidSystem = sys;
    }

    public new static CAsteroid? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CASTEROID_OBJECT) == CObject.Class.CASTEROID_OBJECT ? (CAsteroid)@object : null;
    }

    public new static CAsteroid? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public uint unknownE4;
    public uint asteroidID;
    public uint cubeID;
    public bool mine;
    public bool instantKill;
    public uint asteroidSystem;
    public CmnAsteroid.CAsteroidField? ownerField;
}
