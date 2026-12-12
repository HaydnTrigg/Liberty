namespace Liberty.Game.Content.MissionScripts;

public class CargoScannedCondition : TriggerCondition
{
    public CargoScannedCondition(MissionBase? mission) : base(mission)
    {
        Scanner = "";
        Scanned = "";
        ScannerId = 0;
        ScannedId = 0;
    }

    public string Scanner { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Scanned { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint ScannerId;

    public uint ScannedId;

    public override void Read(IniFileReader ini)
    {
        if (!ini.IsValueEmpty(0) && !ini.IsValueEmpty(1))
        {
            Scanner = ini.GetValueString(0);
            Scanned = ini.GetValueString(1);
        }
    }

    public override void Activate()
    {
        if (Scanner != "none")
        {
            ScannerId = Mission.FindShipId(Scanner);
        }
        if (Scanned != "none")
        {
            ScannedId = Mission.FindShipId(Scanned);
        }
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        bool missing = false;

        if (Scanner != "none" && NicknameId.IsNull(ScannerId))
        {
            ScannerId = Mission.FindShipId(Scanner);
            if (NicknameId.IsNull(ScannerId))
            {
                missing = true;
            }
        }

        if (Scanned != "none" && NicknameId.IsNull(ScannedId))
        {
            ScannedId = Mission.FindShipId(Scanned);
            if (NicknameId.IsNull(ScannedId))
            {
                return false;
            }
        }

        if (missing || NicknameId.IsNull(ScannerId))
        {
            return false;
        }

        ScanCargoMessage ids = (ScanCargoMessage)data;

        if (!NicknameId.IsNull(ScannedId))
        {
            return ScannerId == ids.Scanner && ScannedId == ids.Target;
        }
        return ScannerId == ids.Scanner;
    }
}
