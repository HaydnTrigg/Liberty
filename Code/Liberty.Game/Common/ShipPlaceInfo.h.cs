
namespace Liberty.Game.Common;

public partial class ShipPlaceInfo
{
    public string? name;
    public Csys csys = new();
    public bool player;
    public bool forSale;
    public string? landingScript;
    public string? launchingScript;
}
