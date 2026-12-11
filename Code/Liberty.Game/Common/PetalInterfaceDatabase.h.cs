using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class PetalInterfaceDatabase
{
    public partial class petal_record
    {
        public uint id;
        public string name = "";
        public List<UniqueCacheString> hardpoints = [];
    }

    public SortedDictionary<uint, PetalInterfaceDatabase.petal_record> get_records(int category)
    {
        return records[category];
    }

    private SortedDictionary<uint, PetalInterfaceDatabase.petal_record>[] records = Arrays.New(7, () => new SortedDictionary<uint, PetalInterfaceDatabase.petal_record>());
}
