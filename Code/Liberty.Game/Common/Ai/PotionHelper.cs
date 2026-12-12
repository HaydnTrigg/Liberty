namespace Liberty.Game.Common.Ai;

public abstract class PotionHelper
{
    public PotionHelper()
    {
        Stage = 0;
        CargoId = SubObjectIds.None;
        Count = 0;
        PreDelay = 2.0f;
        PostDelay = 5.0f;
        AtDamagePercent = 0.35f;
        StageTime = 0.0f;
    }

    public abstract float GetLevel(ReadOnlySpaceObject? ship);

    public int Stage;
    public ushort CargoId;
    public int Count;
    public float PreDelay;
    public float PostDelay;
    public float AtDamagePercent;
    public float StageTime;

    public void Update(float deltaTime, SpaceObject? ship)
    {
        if (ship.IsPlayer())
        {
            return;
        }

        StageTime += deltaTime;
        switch (Stage)
        {
            case 0:
                if (Count > 0 && GetLevel(ship) <= AtDamagePercent)
                {
                    StageTime = 0.0f;
                    Stage = 1;
                }
                break;

            case 1:
                if (StageTime >= PreDelay)
                {
                    ship.UseItem(CargoId, 1, -1);
                    StageTime = 0.0f;
                    Stage = 2;
                }
                break;

            case 2:
                if (StageTime >= PostDelay)
                {
                    Stage = 0;
                    StageTime = 0.0f;
                }
                break;
        }
    }
}
