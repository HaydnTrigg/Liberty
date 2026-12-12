namespace Liberty.Game.Content.RandomMissions;

public class VignetteShipChoice
{
    public VignetteShipChoice()
    {
        Rank = 0;
        Count = 0;
    }

    public VignetteShipChoice(int rank, int count)
    {
        this.Rank = rank;
        this.Count = count;
    }

    public int Rank;

    public int Count;

    public void CopyFrom(VignetteShipChoice other)
    {
        Rank = other.Rank;
        Count = other.Count;
    }
}
