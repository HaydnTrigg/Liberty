namespace Liberty.Game.Content.Directives;

public static class NpcDirectiveType
{
    public const int Avoidance = 0x00;
    public const int Delay = 0x01;
    public const int Idle = 0x02;
    public const int GotoShip = 0x03;
    public const int GotoSpline = 0x04;
    public const int GotoPosition = 0x05;
    public const int Trail = 0x06;
    public const int Follow = 0x07;
    public const int Guide = 0x08;
    public const int GuideShip = 0x09;
    public const int Face = 0x0A;
    public const int SetLifeTime = 0x0B;
    public const int SetPriority = 0x0C;
    public const int StayInRange = 0x0D;
    public const int StayOutOfRange = 0x0E;
    public const int MakeNewFormation = 0x0F;
    public const int FollowPlayer = 0x10;
    public const int BreakFormation = 0x11;
    public const int CancelObjective = 0x12;
    public const int Dock = 0x13;
    public const int InstantTradelane = 0x14;
    public const int Launch = 0x15;
    public const int WaitForPlayerManeuver = 0x16;
    public const int TractorBeam = 0x19;
}
