namespace Liberty.Game.Common;

public class PlayerTradeOffer
{
    public bool GetAccepted()
    {
        return Accepted;
    }

    public ClientId TargetPlayer;
    public PlayerTradeOffer? TargetOffer;
    public EquipmentItemList Equipment = new();
    public uint Money;
    public bool Accepted;

    public PlayerTradeOffer()
    {
        TargetPlayer = ClientId.None;
        TargetOffer = null;
        Money = 0;
        Accepted = false;
    }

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

    public PlayerTradeOffer? GetTargetOffer()
    {
        return TargetOffer;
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

    public void SetAccepted(bool isAccepted)
    {
        Accepted = isAccepted;
    }
}
