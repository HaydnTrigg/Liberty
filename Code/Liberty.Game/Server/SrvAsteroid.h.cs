
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class SrvAsteroidSystem
    {
        public CmnAsteroid.CAsteroidSystem? cmnSystem;
        public global::System.Collections.Generic.List<SrvAsteroid.SrvAsteroidField> fields = new();
        public uint sysID;
        public int refCount;
    }
}
