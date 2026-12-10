
namespace Liberty.Game.Common;

public partial class PetalInterfaceDatabase
{
    public partial class petal_record
    {
        public uint id;
        public string name = "";
        public StdVector<UniqueCacheString> hardpoints = new();
    }

    public StdMap<uint, PetalInterfaceDatabase.petal_record> get_records(int category)
    {
        return records[category];
    }

    private StdMap<uint, PetalInterfaceDatabase.petal_record>[] records = Arrays.New(7, () => new StdMap<uint, PetalInterfaceDatabase.petal_record>(() => new PetalInterfaceDatabase.petal_record()));
}
