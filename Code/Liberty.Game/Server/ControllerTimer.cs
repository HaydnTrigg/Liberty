namespace Liberty.Game.Server;

public class ControllerTimer
{
    public uint Controller;
    public TimerExpiredMessage Expired = new();
    public float SecondsLeft;
}
