namespace Liberty.Game.Common;

public class PlayerTradeOffer
{
    public ClientId TargetPlayer;
    public PlayerTradeOffer? TargetOffer;
    public EquipmentItemList Equipment = new();
    public uint Money;
    public bool Accepted;

    protected virtual void Destruct()
    {
        Equipment.Delete();
    }

    public void Delete() => Destruct();

    public EquipmentItemList GetEquipment()
    {
        return Equipment;
    }

    public uint GetMoneyOffered()
    {
        return Money;
    }

    public ClientId GetTargetPlayerId()
    {
        return TargetPlayer;
    }

    public void SetTargetPlayerId(ClientId id)
    {
        TargetPlayer = id;
    }

    public void SetMoneyOffered(uint amount)
    {
        Money = amount;
    }

}
