namespace Liberty.Game.Server;

public class SetMissionMessagePacket() : Packet(PacketType.SetMissionMessage)
{
    public FormattedText Text = new();
    public MissionMessageType Kind;

    protected override void Transfer()
    {
        TransferEnum(ref Kind);
        Transfer(Text);
    }
}
