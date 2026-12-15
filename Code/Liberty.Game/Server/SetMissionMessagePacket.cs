namespace Liberty.Game.Server;

public class SetMissionMessagePacket
{
    public FormattedText Text = new();
    public MissionMessageType Type;
}
