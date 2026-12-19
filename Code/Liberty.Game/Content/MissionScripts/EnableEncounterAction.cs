using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class EnableEncounterAction : TriggerAction
{
    public string Encounter { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public EnableEncounterAction(MissionBase mission) : base(mission)
    {
        Encounter = "";
    }

    public override void Read(IniReader ini)
    {
        Encounter = ini.GetString(0);
    }

    public override void Execute()
    {
        foreach (MissionRandomEncounter random in Mission.RandomEncounters)
        {
            if (random.Name == Encounter && random is { Parameterizer: { } parameterizer, Parameters: { } parameters })
            {
                parameterizer.Reset(parameters);
                random.Enabled = true;
            }
        }
    }
}
