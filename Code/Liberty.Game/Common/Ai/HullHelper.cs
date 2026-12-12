namespace Liberty.Game.Common.Ai;

public class HullHelper : PotionHelper
{
    public override float GetLevel(ReadOnlySpaceObject? ship)
    {
        float level = 1.0f;
        ship.GetStatus(ref level);
        return level;
    }
}
