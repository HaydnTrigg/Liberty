
namespace Liberty.Client;

public partial class WeaponGroup
{
    public StdVector<string> hardpoints = new();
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
        groups.clear();
    }

    public Watcher<IObjRW> ship = new();
    public StdVector<WeaponGroup?> groups = new();
    public string text = "";
    public int current;
}

public static partial class Globals
{
    public static WeaponGroups weaponGroups = new();
}
