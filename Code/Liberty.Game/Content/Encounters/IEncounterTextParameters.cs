namespace Liberty.Game.Content.Encounters;

public interface IEncounterTextParameters
{
    bool AppendParameter(EncounterTextParameter parameter, FormattedText text);
}
