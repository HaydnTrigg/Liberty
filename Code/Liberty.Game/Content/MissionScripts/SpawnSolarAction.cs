using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SpawnSolarAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public bool HasPosition;

    public bool HasOrientation;

    public SpawnSolarAction(MissionBase mission) : base(mission)
    {
        Name = "";
        HasPosition = false;
        HasOrientation = false;
    }

    public override void Read(IniReader ini)
    {
        Name = ini.GetString(0);
        HasPosition = TriggerAction.ReadPlacement(ini, 1, ref Transform, ref HasOrientation);
    }

    public override void Execute()
    {
        foreach (MissionSolar solar in Mission.Solars)
        {
            if (solar.Name != Name)
            {
                continue;
            }

            if (HasPosition)
            {
                if (!HasOrientation)
                {
                    Transform.Orientation = solar.Transform.Orientation;
                }
                Mission.SpawnSolar(Name, Transform);
            }
            else
            {
                Mission.SpawnSolar(Name, null);
            }
            break;
        }
    }
}
