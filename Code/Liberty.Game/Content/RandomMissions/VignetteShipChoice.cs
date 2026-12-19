namespace Liberty.Game.Content.RandomMissions;

public class VignetteShipChoice
{
    public VignetteShipChoice()
    {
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
