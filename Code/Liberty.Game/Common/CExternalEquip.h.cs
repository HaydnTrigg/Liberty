
namespace Liberty.Game.Common;

public partial class CExternalEquip : CEquip
{
    public virtual CacheString GetParentHPName()
    {
        return parent_hp_name;
    }

    protected CacheString parent_hp_name = new();
    protected int parent_connector;
}
