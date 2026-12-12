namespace Liberty.Game.Server;

public class ControllerTimer
{
    public uint Controller;
    public Controllers.TimerExpired Expired = new();
    public float SecondsLeft;
}
