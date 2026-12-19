namespace Liberty.Game.Server;

public class RequestSpaceScriptPacket() : Packet(PacketType.RequestSpaceScript)
{
    public const int MaxScriptLength = 259;

    public ObjectId Object;
    public string Script = "";
    public Vector Position;
    public SpaceScriptKind Kind = SpaceScriptKind.AtObject;

    protected override void Transfer()
    {
        Transfer(ref Object);
        TransferTerminatedAnsi(ref Script);
    }
}
