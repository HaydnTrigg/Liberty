using Liberty.Files.Ini;

namespace Liberty.Game.Content;

public abstract class RandomEncounterParameterizer
{
    public abstract bool HandleEvent(RandomEncounterParameters parameters, ControllerMessage message);

    public abstract void Read(RandomEncounterParameters parameters, IniReader ini);

    public abstract void Reset(RandomEncounterParameters parameters);
}
