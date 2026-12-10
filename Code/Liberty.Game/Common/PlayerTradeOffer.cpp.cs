using static Liberty.Game.Common.PlayerTradeOffer_cpp;

namespace Liberty.Game.Common;

public partial class CPlayerTradeOffer
{
    public CPlayerTradeOffer()
    {
        sourcePlayer = 0;
        targetPlayer = 0;
        targetOffer = null;
        money = 0;
        accepted = false;
    }

    protected virtual void Destruct()
    {
        equipment.Delete();
    }

    public void Delete() => Destruct();

    public EquipDescList GetList()
    {
        return equipment;
    }

    public uint GetMoneyOffered()
    {
        return money;
    }

    public uint GetSourcePlayerID()
    {
        return sourcePlayer;
    }

    public CPlayerTradeOffer? GetTargetOffer()
    {
        return targetOffer;
    }

    public uint GetTargetPlayerID()
    {
        return targetPlayer;
    }

    public void SetSourcePlayerID(uint id)
    {
        sourcePlayer = id;
    }

    public void SetTargetPlayerID(uint id)
    {
        targetPlayer = id;
    }

    public void SetMoneyOffered(uint amount)
    {
        money = amount;
    }

    public void SetTargetOffer(CPlayerTradeOffer? offer)
    {
        targetOffer = offer;
    }

    public void SetAccepted(bool isAccepted)
    {
        accepted = isAccepted;
    }
}

public static partial class Globals
{
    public static void WaitForClientRunPermission()
    {
        ServerCanRun.Reset();
        if (!ClientCanRun.Wait(5000))
        {
            ClientCanRun.Set();
        }
    }

    public static void WaitForServerRunPermission()
    {
        ClientCanRun.Reset();
        if (!ServerCanRun.Wait(500))
        {
            ServerCanRun.Set();
        }
    }

    public static void GiveClientRunPermission()
    {
        ClientCanRun.Set();
    }

    public static void GiveServerRunPermission()
    {
        ServerCanRun.Set();
    }
}

internal static partial class PlayerTradeOffer_cpp
{
    internal static readonly global::System.Threading.ManualResetEventSlim ClientCanRun = new(true);
    internal static readonly global::System.Threading.ManualResetEventSlim ServerCanRun = new(true);
}
