using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SpawnFormationAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public bool HasPosition;

    public bool HasOrientation;

    public SpawnFormationAction(MissionBase mission) : base(mission)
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
        foreach (MissionFormation wing in Mission.Formations)
        {
            if (Name != wing.Nickname)
            {
                continue;
            }

            foreach (MissionShip ship in wing.Ships)
            {
                ship.HitPoints = ship.InitialHitPoints;
            }

            if (HasPosition)
            {
                MissionFormation copy = wing.Clone();
                copy.Transform.Translation = Transform.Translation;
                if (HasOrientation)
                {
                    copy.Transform.Orientation = Transform.Orientation;
                }
                Mission.SpawnFormation(copy);
            }
            else
            {
                Mission.SpawnFormation(wing);
            }
            break;
        }
    }
}
