
namespace Liberty.Game.Common;

public partial struct ShipGunStats
{
    public ShipGunStats()
    {
        guns = 0;
        gunMean = 0.0f;
        gunRange = 0.0f;
        missiles = 0;
        missileRange = 0.0f;
    }

    public void clear()
    {
        guns = 0;
        gunMean = 0.0f;
        gunRange = 0.0f;
        missiles = 0;
        missileRange = 0.0f;
    }

    public int guns;
    public float gunMean;
    public float gunRange;
    public int missiles;
    public float missileRange;
}
