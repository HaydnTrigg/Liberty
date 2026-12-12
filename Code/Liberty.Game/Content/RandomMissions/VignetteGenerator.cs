using Liberty.Game.Content.Encounters;

namespace Liberty.Game.Content.RandomMissions;

public abstract class VignetteGenerator
{
    public VignetteGenerator()
    {
        ContentModule.Current._vignetteGenerator = this;
    }

    public abstract bool Create(VignetteParameters parameters, CountedReference<EncounterDescription> description, VignetteTreePath path);
}
