
using System.Collections.Generic;
namespace Liberty.Client;

public partial class WeaponGroup
{
    public List<string> hardpoints = [];
    public int id;
}

public partial class WeaponGroups
{
    public CEqObj? get_eqobj()
    {
        IObjRW? @object = ship.get();
        return @object != null ? CEqObj.cast(@object.cobject()) : null;
    }

    public void delete_groups()
    {
        groups.Clear();
    }

    public Watcher<IObjRW> ship = new();
    public List<WeaponGroup> groups = [];
    public string text = "";
    public int current;
}

public static partial class Globals
{
    public static WeaponGroups weaponGroups = new();
}
