namespace Liberty.Game.Content.Encounters;

public interface IEncounterTextParameters
{
    bool AppendParameter(int parameter, FormattedText? text);
}
