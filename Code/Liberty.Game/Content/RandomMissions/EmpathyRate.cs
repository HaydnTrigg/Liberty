namespace Liberty.Game.Content.RandomMissions;

public class EmpathyRate
{
    public bool HasLowerRateThan(EmpathyRate other)
    {
        return Rate < other.Rate;
    }

    public uint Group;

    public float Rate;
}
