using Liberty.Game.Server;

namespace Liberty.Game.Network;

public class ServerSetDirectivePacket : Packet
{
    public SetDirectivePacket Directive = new();

    public ServerSetDirectivePacket()
    {
        SetType(PacketType.SetDirective);
    }

    public override PacketResult Serialize(global::System.Memory<byte> buffer, uint maxSize, ref uint written)
    {
        if (!BeginWrite(buffer, maxSize) ||
            !WriteUInt32((uint)Directive.Kind) ||
            !WriteBool(Directive.DockUseIndex) ||
            !WriteSingle(Directive.DelayTime) ||
            !WriteId(Directive.DockTarget) ||
            !WriteId(Directive.DockDirectionRing) ||
            !WriteInt32(Directive.DockIndex) ||
            !WriteId(Directive.PaceObject) ||
            !WriteSingle(Directive.PaceNearDistance) ||
            !WriteSingle(Directive.PaceFarDistance) ||
            !WriteId(Directive.FollowTarget) ||
            !WriteSingle(Directive.FollowDistance) ||
            !WriteVector(Directive.FollowOffset) ||
            !WriteSingle(Directive.FollowMaxRange) ||
            !WriteUInt32((uint)Directive.GotoType) ||
            !WriteVector(Directive.GotoPosition) ||
            !WriteId(Directive.GotoTarget) ||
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

    public override PacketResult Deserialize(global::System.Memory<byte> buffer, uint maxSize, ref uint read)
    {
        BeginRead(buffer, maxSize);
        uint kind = 0;
        uint gotoType = 0;
        if (!ReadUInt32(ref kind) ||
            !ReadBool(ref Directive.DockUseIndex) ||
            !ReadSingle(ref Directive.DelayTime) ||
            !ReadId(ref Directive.DockTarget) ||
            !ReadId(ref Directive.DockDirectionRing) ||
            !ReadInt32(ref Directive.DockIndex) ||
            !ReadId(ref Directive.PaceObject) ||
            !ReadSingle(ref Directive.PaceNearDistance) ||
            !ReadSingle(ref Directive.PaceFarDistance) ||
            !ReadId(ref Directive.FollowTarget) ||
            !ReadSingle(ref Directive.FollowDistance) ||
            !ReadVector(ref Directive.FollowOffset) ||
            !ReadSingle(ref Directive.FollowMaxRange) ||
            !ReadUInt32(ref gotoType) ||
            !ReadVector(ref Directive.GotoPosition) ||
            !ReadId(ref Directive.GotoTarget) ||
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
        Directive.Kind = (DirectiveKind)kind;
        Directive.GotoType = (GotoType)gotoType;
        return EndRead(ref read);
    }
}
