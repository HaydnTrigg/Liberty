namespace Liberty.Game.Server;

public class LoginResponsePacket() : Packet(PacketType.LoginResponse)
{
    public LoginResponseCode Result;

    protected override void Transfer()
    {
        TransferEnum(ref Result);
    }
}
