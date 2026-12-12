namespace Liberty.Game.Content.Bases;

public class MissionOffer : MissionCreateInfo, IReferenceCounted
{
    public int ReferenceCount { get; set; } = 1;

    public MissionOffer(MissionCreateInfo info)
    {
        CopyFrom(info);
    }

    protected virtual void Destruct()
    {
        ReturnToCreator();
    }

    public void Delete() => Destruct();
}
