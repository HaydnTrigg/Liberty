namespace Liberty.Game.Server;

public class RequestSpaceScriptPacket
{
    public ObjectId Object;
    public string Script = "";
    public Vector Position;
    public SpaceScriptKind Kind;
}
