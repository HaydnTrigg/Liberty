
namespace Liberty.Game.Server;

public static partial class SrvAsteroid
{
    public partial class SrvAsteroidSystem : IClone<SrvAsteroidSystem>
    {
        public CmnAsteroid.CAsteroidSystem? cmnSystem;
        public StdList<SrvAsteroid.SrvAsteroidField?> fields = new();
        public uint sysID;
        public int refCount;

        public SrvAsteroidSystem Clone()
        {
            SrvAsteroidSystem copy = new SrvAsteroidSystem();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(SrvAsteroidSystem other)
        {
            cmnSystem = other.cmnSystem;
            fields.CopyFrom(other.fields);
            sysID = other.sysID;
            refCount = other.refCount;
        }
    }
}
