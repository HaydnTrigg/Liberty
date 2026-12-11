
namespace Liberty.Game.Server;

public partial class NewSolarInfo
{
    public NewSolarInfo()
    {
        visit = VisitFlags.SEEN;
        flaggedClient = 0;
    }

    public CSolarCreateInfo info = new();
    public VisitFlags visit;
    public ID_String nickname = new();
    public uint flaggedClient;
}

public partial class NewShipInfo
{
    public NewShipInfo()
    {
        flaggedClient = 0;
    }

    public CShipCreateInfo info = new();
    public SubObjectID.EquipIdMaker equipIdMaker = new();
    public uint flaggedClient;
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

    public override Universe.ISystem? get_system()
    {
        return system;
    }

    public override ISpatialPartition? get_spatial(ObjectType types)
    {
        return spatial;
    }

    public Universe.ISystem? system;
    public global::System.Collections.Generic.List<Observer> observers = new();
    public global::System.Collections.Generic.List<StarSystem.Pending> pending = new();
    public ISpatialPartition? spatial;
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
