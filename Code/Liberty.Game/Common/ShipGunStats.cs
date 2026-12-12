namespace Liberty.Game.Common;

public struct ShipGunStats
{
    public ShipGunStats()
    {
        GunCount = 0;
        MeanMuzzleVelocity = 0.0f;
        LongestGunRange = 0.0f;
        MissileLauncherCount = 0;
        LongestMissileRange = 0.0f;
    }

    public void Clear()
    {
        GunCount = 0;
        MeanMuzzleVelocity = 0.0f;
        LongestGunRange = 0.0f;
        MissileLauncherCount = 0;
        LongestMissileRange = 0.0f;
    }

    public int GunCount;
    public float MeanMuzzleVelocity;
    public float LongestGunRange;
    public int MissileLauncherCount;
    public float LongestMissileRange;
}
