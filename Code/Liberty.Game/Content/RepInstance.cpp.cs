
namespace Liberty.Game.Content;
using static Liberty.Game.Content.RepInstance_cpp;

public partial class RepInstance
{
    public RepInstance(object? owner)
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

internal static partial class RepInstance_cpp
{
}
