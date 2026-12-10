
namespace Liberty.Game.Common;

public partial class CEShieldGenerator : CAttachedEquip
{
    public bool IsLinked()
    {
        return shield != null;
    }

    public CEShield? shield;
    public uint unknown50;
    public double lastUpdate;
}
