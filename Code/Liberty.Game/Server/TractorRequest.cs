namespace Liberty.Game.Server;

public class TractorRequest
{
    public ObjectId Ship;
    public ushort Tractor;
    public global::System.Collections.Generic.List<ObjectId> Objects = new();
}
