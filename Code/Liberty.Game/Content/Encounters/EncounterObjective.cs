namespace Liberty.Game.Content.Encounters;

public class EncounterObjective : EncounterObjectiveBase
{
    public EncounterObjective()
    {
    }

    public virtual int GetKind()
    {
        return 2;
    }

    public FormattedText.NavigationMarker Marker = new();

    public EncounterObjective(EncounterText text)
    {
        StringId = text.StringId;
        Parameters.Clear();
        Parameters.AddRange(text.Parameters);
    }

    public bool GetSystem(ref uint system)
    {
        system = Marker.System;
        return true;
    }

    public virtual void SetTarget(uint system, int idsName, Vector position)
    {
        Marker.System = system;
        Marker.IdsName = (uint)idsName;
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

    public override FormattedText? GetText(IEncounterTextParameters? textParameters)
    {
        if (Text.StringId == 0)
        {
            Text.BeginMadLib(StringId);
            foreach (int parameter in this.Parameters)
            {
                textParameters!.AppendParameter(parameter, Text);
            }
            Text.AppendNavigationMarker(Marker);
        }
        return Text;
    }
}
