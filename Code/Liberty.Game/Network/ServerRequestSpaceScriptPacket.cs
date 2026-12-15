namespace Liberty.Game.Network;

public class ServerRequestSpaceScriptPacket : Packet
{
    public ObjectId Object = ObjectId.None;
    public Vector Offset;
    public bool WithoutOffset = true;
    public string? Script;

    public const int MaxScriptLength = 259;

    public ServerRequestSpaceScriptPacket()
    {
        Offset = new Vector(0.0f, 0.0f, 0.0f);
        SetType(PacketType.RequestSpaceScript);
    }

    public void SetScript(string script)
    {
        if (script.Length > 0)
        {
            Script = AnsiText(script.Length > MaxScriptLength ? script.Substring(0, MaxScriptLength) : script);
        }
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        byte[] terminated = TerminatedAnsi(Script);
        if (!BeginWrite(buffer, maxSize) ||
            !WriteId(Object) ||
            !WriteUInt32((uint)terminated.Length) ||
            !WriteBytes(terminated, (uint)terminated.Length))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint scriptLength = 0;
        if (!ReadId(ref Object) ||
            !ReadUInt32(ref scriptLength) ||
            !ReadTerminatedAnsi(ref Script, scriptLength))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
