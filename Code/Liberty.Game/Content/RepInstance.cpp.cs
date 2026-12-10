
namespace Liberty.Game.Content;

public partial class RepInstance
{
    public RepInstance()
    {
        rep = -1;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public int get_rep()
    {
        return rep;
    }

    public uint get_affiliation()
    {
        uint affiliation = 0;
        Pub.Reputation.GetAffiliation(get_rep(), ref affiliation);
        return affiliation;
    }
}
