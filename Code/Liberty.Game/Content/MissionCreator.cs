using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public abstract class MissionCreator : IReferenceCounted
{
    public abstract MissionCreationResult Create(in MissionParameters parameters, ref Controllers.CreateParameters? createParameters);

    public abstract bool Load(IniReader ini, ref Controllers.CreateParameters? parameters, ClientId player);

    public abstract void DestroyParameters();

    public abstract void Describe(Controllers.CreateParameters? parameters, MissionVendorOfferDescription description);

    public abstract bool Accept(FormattedText text);

    public int ReferenceCount { get; set; } = 1;

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}
