namespace Liberty.Game.Content.MissionScripts;

public class DisableEncounterAction : TriggerAction
{
    public string Encounter { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public DisableEncounterAction(MissionBase? mission) : base(mission)
    {
        Encounter = "";
    }

    public override void Read(IniFileReader ini)
    {
        Encounter = ini.GetValueString(0);
    }

    public override void Execute()
    {
        foreach (MissionRandomEncounter random in Mission.RandomEncounters)
        {
            if (random.Name == Encounter)
            {
                random.Enabled = false;
            }
        }
    }
}
