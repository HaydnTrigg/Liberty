namespace Liberty.Game.Server;

public class MissionObjectiveText
{
    public FormattedText Text = new();
    public ObjectiveState State;

    protected virtual void Destruct()
    {
        Text.Delete();
    }

    public void Delete() => Destruct();
}
