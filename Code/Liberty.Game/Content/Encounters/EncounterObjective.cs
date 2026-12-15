namespace Liberty.Game.Content.Encounters;

public class EncounterObjective : EncounterObjectiveBase
{
    public EncounterObjective()
    {
    }

    public virtual EncounterObjectiveClass GetKind()
    {
        return EncounterObjectiveClass.Place;
    }

    public FormattedText.NavigationMarker Marker = new();

    public EncounterObjective(EncounterText text)
    {
        StringId = text.StringId;
        Parameters.Clear();
        Parameters.AddRange(text.Parameters);
    }

    public bool GetSystem(ref SystemId system)
    {
        system = Marker.System;
        return true;
    }

    public virtual void SetTarget(SystemId system, StringId idsName, Vector position)
    {
        Marker.System = system;
        Marker.IdsName = idsName;
        Marker.Position = position;
    }

    public virtual bool GetPosition(ref Vector position)
    {
        position = Marker.Position;
        return true;
    }

    public void SetPosition(Vector position)
    {
        Marker.Position = position;
    }

    public override FormattedText GetText(IEncounterTextParameters textParameters)
    {
        if (Text.StringId == StringId.None)
        {
            Text.BeginMadLib(StringId);
            foreach (EncounterTextParameter parameter in this.Parameters)
            {
                textParameters.AppendParameter(parameter, Text);
            }
            Text.AppendNavigationMarker(Marker);
        }
        return Text;
    }

    public const StringId MarkerValue = (StringId)1101;
}
