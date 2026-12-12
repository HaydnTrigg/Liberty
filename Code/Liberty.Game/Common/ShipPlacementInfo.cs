namespace Liberty.Game.Common;

public class ShipPlacementInfo
{
    public string? SetpointName;
    public Csys Csys = new();
    public bool Player;
    public bool ForSale;
    public string? LandingScript;
    public string? LaunchingScript;

    public ShipPlacementInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        SetpointName = null;
        Player = false;
        ForSale = false;
        LandingScript = null;
        LaunchingScript = null;
        Csys.SetIdentity();
    }

    public void Destroy()
    {
        HeapStrings.Free(ref SetpointName);
        HeapStrings.Free(ref LandingScript);
        HeapStrings.Free(ref LaunchingScript);
        Clear();
    }
}
