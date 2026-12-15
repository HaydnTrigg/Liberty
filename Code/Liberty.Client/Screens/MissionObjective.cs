using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class MissionObjective
{
    public FormattedText Text = new();
    public ObjectiveState State;

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();

    public ClientGameObject? GetObject()
    {
        for (FormattedText.Argument? formatValue = Text.Arguments; formatValue != null; formatValue = formatValue.Next)
        {
            uint value = formatValue.Number;
            switch (formatValue.Type)
            {
                case FormattedArgumentType.Base:
                    return (ClientGameObject?)Player.GetBaseSolar(new BaseId(value));
                case FormattedArgumentType.ReputationInstance:
                    return ObjectDatabase.FindByReputation(value, ObjectKind.Any);
            }
        }
        return null;
    }

    public bool GetLocation(ref Vector position, ref SystemId system)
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
            if (formatValue.Type == FormattedArgumentType.NavigationMarker)
            {
                FormattedText.NavigationMarker marker = formatValue.RequiredMarker;
                system = marker.System;
                position = marker.Position;
                return true;
            }
        }
        return false;
    }
}
