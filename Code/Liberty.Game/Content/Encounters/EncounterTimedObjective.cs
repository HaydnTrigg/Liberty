namespace Liberty.Game.Content.Encounters;

public class EncounterTimedObjective : EncounterObjective
{
    public EncounterTimedObjective()
    {
        Seconds = 0;
        ObjectiveState = 218;
    }

    public override int GetKind()
    {
        return 4;
    }

    public int Seconds;

    public virtual void SetTarget(int seconds, uint system, int idsName, Vector position)
    {
        Text.Clear();
        if (!IsNearOrigin(position))
        {
            base.SetTarget(system, idsName, position);
        }
        this.Seconds = seconds;
    }

    public override bool GetPosition(ref Vector position)
    {
        if (IsNearOrigin(Marker.Position))
        {
            return false;
        }
        position = Marker.Position;
        return true;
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
            if (!IsNearOrigin(Marker.Position))
            {
                Text.AppendNavigationMarker(Marker);
            }
            Text.AppendInt((uint)Seconds);
        }
        return Text;
    }

    internal static bool IsNearOrigin(in Vector position)
    {
        return position.Equal(new Vector(0.0f, 0.0f, 0.0f), 1.0f);
    }
}
