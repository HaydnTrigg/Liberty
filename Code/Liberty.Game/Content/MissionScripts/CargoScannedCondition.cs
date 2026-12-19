using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class CargoScannedCondition : TriggerCondition
{
    public CargoScannedCondition(MissionBase mission) : base(mission)
    {
        Scanner = "";
        Scanned = "";
        ScannerId = ObjectId.None;
        ScannedId = ObjectId.None;
    }

    public string Scanner { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Scanned { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId ScannerId;

    public ObjectId ScannedId;

    public override void Read(IniReader ini)
    {
        if (!ini.IsEmpty(0) && !ini.IsEmpty(1))
        {
            Scanner = ini.GetString(0);
            Scanned = ini.GetString(1);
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

    public override bool Test(ControllerMessage? message)
    {
        if (message is not ScanCargoMessage ids)
        {
            return false;
        }

        bool missing = false;

        if (Scanner != "none" && !ScannerId.IsValid)
        {
            ScannerId = Mission.FindShipId(Scanner);
            if (!ScannerId.IsValid)
            {
                missing = true;
            }
        }

        if (Scanned != "none" && !ScannedId.IsValid)
        {
            ScannedId = Mission.FindShipId(Scanned);
            if (!ScannedId.IsValid)
            {
                return false;
            }
        }

        if (missing || !ScannerId.IsValid)
        {
            return false;
        }

        if (ScannedId.IsValid)
        {
            return ScannerId == ids.Scanner && ScannedId == ids.Target;
        }
        return ScannerId == ids.Scanner;
    }
}
