namespace Liberty.Game.Content.Encounters;

public static class EncounterState
{
    public const int Start = 0;
    public const int Wait = 1;
    public const int Ready = 2;
    public const int Begin = 3;
    public const int Success = 5;
    public const int Failed = 6;
    public const int Done = 7;
    public const int ToPreBattle = 8;
    public const int PreBattle = 9;
    public const int ToMainBattle = 10;
    public const int MainBattle = 11;
    public const int Loot = 12;
}
