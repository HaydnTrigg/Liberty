namespace Liberty.Client.Flight;

public class WeaponEntry
{
    public WeaponEntry(ushort subObject, int ammo, StringId idsName, bool active, string? hardpoint, int group)
    {
        this.SubObject = subObject;
        this.Ammo = ammo;
        this.IdsName = idsName;
        this.Active = active;
        this.Hardpoint = hardpoint ?? "";
        this.Group = group;
    }

    public ushort SubObject;
    public int Ammo;
    public StringId IdsName;
    public bool Active;
    public string Hardpoint = "";
    public int Group;
}
