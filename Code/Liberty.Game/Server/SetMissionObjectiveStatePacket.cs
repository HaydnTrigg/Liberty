namespace Liberty.Game.Server;

public class SetMissionObjectiveStatePacket() : Packet(PacketType.SetMissionObjectiveState)
{
    public uint MissionId;
    public byte Objective;
    public ObjectiveState State;

    protected override void Transfer()
    {
        Transfer(ref MissionId);
        Transfer(ref Objective);
        ushort state = (ushort)State.ToNumber();
        Transfer(ref state);
        State = ObjectiveState.FromNumber(state);
    }
}
