namespace Liberty.Game.Common.Ai;

public abstract class PotionHelper
{
    public PotionHelper()
    {
        Stage = PotionStage.Waiting;
        CargoId = SubObjectIds.None;
        Count = 0;
        PreDelay = 2.0f;
        PostDelay = 5.0f;
        AtDamagePercent = 0.35f;
        StageTime = 0.0f;
    }

    public abstract float GetLevel(ReadOnlySpaceObject ship);

    public PotionStage Stage;
    public ushort CargoId;
    public int Count;
    public float PreDelay;
    public float PostDelay;
    public float AtDamagePercent;
    public float StageTime;

    public void Update(float deltaTime, SpaceObject ship)
    {
        if (ship.IsPlayer())
        {
            return;
        }

        StageTime += deltaTime;
        switch (Stage)
        {
            case PotionStage.Waiting:
                if (Count > 0 && GetLevel(ship) <= AtDamagePercent)
                {
                    StageTime = 0.0f;
                    Stage = PotionStage.Using;
                }
                break;

            case PotionStage.Using:
                if (StageTime >= PreDelay)
                {
                    ship.UseItem(CargoId, 1, ClientId.Local);
                    StageTime = 0.0f;
                    Stage = PotionStage.Pausing;
                }
                break;

            case PotionStage.Pausing:
                if (StageTime >= PostDelay)
                {
                    Stage = PotionStage.Waiting;
                    StageTime = 0.0f;
                }
                break;
        }
    }
}
