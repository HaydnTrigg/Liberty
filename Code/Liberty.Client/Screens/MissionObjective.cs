using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class MissionObjective
{
    public FormattedText Text = new();
    public uint State;

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();

    public ClientGameObject? GetObject()
    {
        for (FormattedText.Argument? formatValue = Text.Arguments; formatValue != null; formatValue = formatValue.Next)
        {
            uint value = formatValue.Value is uint bits ? bits : 0;
            switch (formatValue.Type)
            {
                case 'B':
                    return (ClientGameObject?)Player.GetBaseSolar(value);
                case 'R':
                    return ObjectDatabase.FindByReputation(value, (int)ObjectKind.Any);
            }
        }
        return null;
    }

    public bool GetLocation(ref Vector position, ref uint system)
    {
        ClientGameObject? @object = GetObject();
        if (@object != null)
        {
            system = Player.GetSystem();
            position = @object.GetPosition();
            return true;
        }

        for (FormattedText.Argument? formatValue = Text.Arguments; formatValue != null; formatValue = formatValue.Next)
        {
            if (formatValue.Type == 'N')
            {
                FormattedText.NavigationMarker marker = (FormattedText.NavigationMarker)formatValue.Value!;
                system = marker.System;
                position = marker.Position;
                return true;
            }
        }
        return false;
    }
}
