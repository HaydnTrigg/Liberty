using Liberty.Game.Common.Ai;

namespace Liberty.Game.Network;

public class CommonUpdateObjectPacket : Packet
{
    public UpdateObjectData Data = new();

    public CommonUpdateObjectPacket()
    {
        SetType(PacketType.UpdateObject);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteSByte((sbyte)Data.State) ||
            !WriteId(Data.ObjectId) ||
            !WriteVector(Data.Position) ||
            !WriteSByte(PackUnit(Data.Orientation.X)) ||
            !WriteSByte(PackUnit(Data.Orientation.Y)) ||
            !WriteSByte(PackUnit(Data.Orientation.Z)) ||
            !WriteSByte(PackUnit(Data.Orientation.W)) ||
            !WriteSByte(PackUnit(Data.Throttle)) ||
            !WriteSingle(Data.Timestamp))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        sbyte state = 0;
        sbyte x = 0, y = 0, z = 0, w = 0, throttle = 0;
        if (!ReadSByte(ref state) ||
            !ReadId(ref Data.ObjectId) ||
            !ReadVector(ref Data.Position) ||
            !ReadSByte(ref x) ||
            !ReadSByte(ref y) ||
            !ReadSByte(ref z) ||
            !ReadSByte(ref w))
        {
            return Cursor.Error;
        }
        Data.Orientation.X = UnpackUnit(x);
        Data.Orientation.Y = UnpackUnit(y);
        Data.Orientation.Z = UnpackUnit(z);
        Data.Orientation.W = UnpackUnit(w);

        if (!ReadSByte(ref throttle))
        {
            return Cursor.Error;
        }
        Data.Throttle = UnpackUnit(throttle);

        if (!ReadSingle(ref Data.Timestamp))
        {
            return Cursor.Error;
        }
        Data.State = (BehaviorType)state;
        return EndRead(ref read);
    }
}
