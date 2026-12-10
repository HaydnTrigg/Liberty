
namespace Liberty.Game.Common;

public partial class CECargo : CInternalEquip
{
    public CECargoPod? GetContainer()
    {
        return container;
    }

    public uint GetCount()
    {
        return count;
    }

    protected internal CECargoPod? container;
    protected internal float hit_points;
    protected internal uint count;
}
