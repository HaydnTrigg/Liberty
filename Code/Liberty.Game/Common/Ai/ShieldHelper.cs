namespace Liberty.Game.Common.Ai;

public class ShieldHelper : PotionHelper
{
    public override float GetLevel(ReadOnlySpaceObject? ship)
    {
        float level = 1.0f;
        ship.GetShieldStatus(ref level);
        return level;
    }
}
