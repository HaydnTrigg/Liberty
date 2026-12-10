
namespace Liberty.Game.Common;

public partial class CPlayerTradeOffer
{
    public bool GetAccepted()
    {
        return accepted;
    }

    public uint sourcePlayer;
    public uint targetPlayer;
    public CPlayerTradeOffer? targetOffer;
    public EquipDescList equipment = new();
    public uint money;
    public bool accepted;
}
