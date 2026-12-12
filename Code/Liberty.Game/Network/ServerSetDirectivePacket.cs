namespace Liberty.Game.Network;

public class ServerSetDirectivePacket : Packet
{
    public SetDirectivePacket Directive = new();

    public ServerSetDirectivePacket()
    {
        SetType(ServerPacketType.SetDirective);
    }

    public override int Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32(Directive.Kind) ||
            !WriteBool(Directive.DockUseIndex) ||
            !WriteSingle(Directive.DelayTime) ||
            !WriteUInt32(Directive.DockTarget) ||
            !WriteUInt32(Directive.DockDirectionRing) ||
            !WriteInt32(Directive.DockIndex) ||
            !WriteUInt32(Directive.PaceObject) ||
            !WriteSingle(Directive.PaceNearDistance) ||
            !WriteSingle(Directive.PaceFarDistance) ||
            !WriteUInt32(Directive.FollowTarget) ||
            !WriteSingle(Directive.FollowDistance) ||
            !WriteVector(Directive.FollowOffset) ||
            !WriteSingle(Directive.FollowMaxRange) ||
            !WriteUInt32(Directive.GotoType) ||
            !WriteVector(Directive.GotoPosition) ||
            !WriteUInt32(Directive.GotoTarget) ||
            !WriteVector(Directive.GotoSpline0) ||
            !WriteVector(Directive.GotoSpline1) ||
            !WriteVector(Directive.GotoSpline2) ||
            !WriteVector(Directive.GotoSpline3) ||
            !WriteSingle(Directive.GotoRange) ||
            !WriteSingle(Directive.GotoThrust) ||
            !WriteBool(Directive.GotoKeepMoving) ||
            !WriteBool(Directive.GotoForceCruise) ||
            !WriteBool(Directive.GotoNoCruise) ||
            !WriteBool(Directive.GotoNoAvoidance))
        {
            return PacketResult.WriteFailed;
        }
        return EndWrite(ref written);
    }

    public override int Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        if (!ReadUInt32(ref Directive.Kind) ||
            !ReadBool(ref Directive.DockUseIndex) ||
            !ReadSingle(ref Directive.DelayTime) ||
            !ReadUInt32(ref Directive.DockTarget) ||
            !ReadUInt32(ref Directive.DockDirectionRing) ||
            !ReadInt32(ref Directive.DockIndex) ||
            !ReadUInt32(ref Directive.PaceObject) ||
            !ReadSingle(ref Directive.PaceNearDistance) ||
            !ReadSingle(ref Directive.PaceFarDistance) ||
            !ReadUInt32(ref Directive.FollowTarget) ||
            !ReadSingle(ref Directive.FollowDistance) ||
            !ReadVector(ref Directive.FollowOffset) ||
            !ReadSingle(ref Directive.FollowMaxRange) ||
            !ReadUInt32(ref Directive.GotoType) ||
            !ReadVector(ref Directive.GotoPosition) ||
            !ReadUInt32(ref Directive.GotoTarget) ||
            !ReadVector(ref Directive.GotoSpline0) ||
            !ReadVector(ref Directive.GotoSpline1) ||
            !ReadVector(ref Directive.GotoSpline2) ||
            !ReadVector(ref Directive.GotoSpline3) ||
            !ReadSingle(ref Directive.GotoRange) ||
            !ReadSingle(ref Directive.GotoThrust) ||
            !ReadBool(ref Directive.GotoKeepMoving) ||
            !ReadBool(ref Directive.GotoForceCruise) ||
            !ReadBool(ref Directive.GotoNoCruise) ||
            !ReadBool(ref Directive.GotoNoAvoidance))
        {
            return Cursor.Error;
        }
        return EndRead(ref read);
    }
}
