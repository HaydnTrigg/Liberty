namespace Liberty.Game.Server;

public class TractorRequest
{
    public uint Ship;
    public ushort Tractor;
    public global::System.Collections.Generic.List<uint> Objects = new();
}
