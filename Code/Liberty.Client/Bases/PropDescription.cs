namespace Liberty.Client.Bases;

public class PropDescription
{
    public string Archetype = "";
    public string Name = "";
    public int Category;
    public Csys Csys = new();
    public string Loadout = "";

    public PropDescription()
    {
        Category = -1;
        Csys.SetIdentity();
    }
}
