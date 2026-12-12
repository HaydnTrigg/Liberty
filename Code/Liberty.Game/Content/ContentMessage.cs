namespace Liberty.Game.Content;

public static class ContentMessage
{
    public static void Send(uint controller, int message, object? data)
    {
        Controllers.SendMessage(controller, message, data);
    }

    public const int MissionStart = 0x1000;
    public const int CombatState = 0x1001;
    public const int CombatDrift = 0x1002;
    public const int Help = 0x1003;
    public const int Flee = 0x1004;
    public const int FriendlyFire = 0x1005;
    public const int ShipTarget = 0x1006;
    public const int JumpgateActivated = 0x1007;
    public const int NewLeader = 0x1009;
    public const int NpcSystemExit = 0x100A;
    public const int MissionStarted = 0x100B;
    public const int EncounterLaunched = 0x100C;
    public const int RumorHeard = 0x100D;
    public const int Insights = 0x100E;
    public const int ShipSystemEnter = 0x100F;
    public const int NpcCreated = 0x1010;
    public const int ShipTether = 0x1011;
}
