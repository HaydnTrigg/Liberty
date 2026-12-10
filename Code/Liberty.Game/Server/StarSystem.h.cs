
namespace Liberty.Game.Server;

public partial class NewSolarInfo
{
    public NewSolarInfo()
    {
        unknownB4 = true;
        flag = 0;
    }

    public CSolarCreateInfo info = new();
    public bool unknownB4;
    public ID_String nickname = new();
    public uint flag;

    protected virtual void Destruct()
    {
        info.Delete();
    }

    public void Delete() => Destruct();
}

public partial class NewShipInfo
{
    public NewShipInfo()
    {
        data = null;
        flag = 0;
    }

    public CShipCreateInfo info = new();
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public object? data;
    public uint flag;

    protected virtual void Destruct()
    {
        info.Delete();
    }

    public void Delete() => Destruct();
}

public partial class StarSystem : IObjDB
{
    public partial class Pending
    {
        public Watcher<GameObject> @object = new();
        public Watcher<GameObject> host = new();
        public uint target;
        public bool lands;

        protected virtual void Destruct()
        {
            host.Delete();
            @object.Delete();
        }

        public void Delete() => Destruct();
    }

    public partial struct Unknown24
    {
        public uint unknown00;
        public uint unknown04;
        public uint unknown08;
    }

    public override Universe.ISystem? get_system()
    {
        return system;
    }

    public override ISpatialPartition? get_spatial(uint arg0)
    {
        return spatial;
    }

    public Universe.ISystem? system;
    public StdList<Observer> observers = new();
    public StdList<StarSystem.Pending> pending = new(() => new StarSystem.Pending());
    public ISpatialPartition? spatial;
    public StdVector<StarSystem.Unknown24> unknown24 = new();
    public ObjectList ships = new();
    public ObjectList loot = new();
    public ObjectList solars = new();
    public ObjectList guided = new();
    public ObjectList bullets = new();
    public ObjectList mines = new();
    public ObjectList counterMeasures = new();
    public ObjectList asteroids = new();
    public ObjectList active = new();
    public ObjectList dead = new();
    public bool started;

    protected virtual void Destruct()
    {
        dead.Delete();
        active.Delete();
        asteroids.Delete();
        counterMeasures.Delete();
        mines.Delete();
        bullets.Delete();
        guided.Delete();
        solars.Delete();
        loot.Delete();
        ships.Delete();
        foreach (var entry in pending)
        {
            entry.Delete();
        }
        foreach (var observer in observers)
        {
            StarSys_cpp.DestructObserver(observer);
        }
    }

    public void Delete() => Destruct();
}
