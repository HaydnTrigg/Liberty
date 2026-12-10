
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
        }

        public uint asteroidID;
        public uint cubeID;
        public bool mine;
        public bool instantKill;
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

    public void set_system(uint sys)
    {
        asteroidSystem = sys;
    }

    public uint asteroidID;
    public bool mine;
    public bool instantKill;
    public uint asteroidSystem;
}
