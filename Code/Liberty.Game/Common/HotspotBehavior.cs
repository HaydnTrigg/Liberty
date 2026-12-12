namespace Liberty.Game.Common;

public static class HotspotBehavior
{
    public const int NewsVendor = 2;

    public const int MissionVendor = 3;

    public const int Launch = 4;

    public const int StartDealer = 5;

    public const int FrontDesk = 6;

    public const int StartShipDealer = 7;

    public const int StartEquipDealer = 8;

    public const int MoveRight = 9;

    public const int MoveLeft = 10;

    public const int VirtualRoom = 11;

    public const int Repair = 12;

    internal static OptionSpec[] s_names =
    {
        new OptionSpec { Name = "ExitDoor", Value = 1 },
        new OptionSpec { Name = "NewsVendor", Value = 2 },
        new OptionSpec { Name = "MissionVendor", Value = 3 },
        new OptionSpec { Name = "Launch", Value = 4 },
        new OptionSpec { Name = "StartDealer", Value = 5 },
        new OptionSpec { Name = "StartShipDealer", Value = 7 },
        new OptionSpec { Name = "FrontDesk", Value = 6 },
        new OptionSpec { Name = "StartEquipDealer", Value = 8 },
        new OptionSpec { Name = "MoveRight", Value = 9 },
        new OptionSpec { Name = "MoveLeft", Value = 10 },
        new OptionSpec { Name = "VirtualRoom", Value = 11 },
        new OptionSpec { Name = "Repair", Value = 12 },
    };
}
