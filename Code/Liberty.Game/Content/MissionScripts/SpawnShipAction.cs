using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SpawnShipAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public bool HasPosition;

    public bool HasOrientation;

    public IdString Objectives = new();

    public SpawnShipAction(MissionBase mission) : base(mission)
    {
        Name = "";
        HasPosition = false;
        HasOrientation = false;
    }

    public override void Read(IniReader ini)
    {
        Name = ini.GetString(0);

        if (!ini.IsEmpty(1))
        {
            Objectives.Id = NicknameId.Create(ini.GetString(1));
            HasPosition = TriggerAction.ReadPlacement(ini, 2, ref Transform, ref HasOrientation);
        }
    }

    public override void Execute()
    {
        foreach (MissionFormation wing in Mission.Formations)
        {
            if (Name != wing.Nickname)
            {
                continue;
            }

            MissionFormation copy = wing.Clone();
            foreach (MissionShip ship in copy.Ships)
            {
                ship.HitPoints = ship.InitialHitPoints;
            }

            if (!Objectives.IsEmpty())
            {
                if (Objectives.Id != NicknameId.Create(TriggerAction.NoObjectives))
                {
                    copy.Ships[0].InitialObjectives.Id = Objectives.Id;
                }
                if (HasPosition)
                {
                    copy.RelativePosition = false;
                    copy.Transform.Translation = Transform.Translation;
                }
                if (HasOrientation)
                {
                    copy.Transform.Orientation = Transform.Orientation;
                }
            }
            Mission.SpawnFormation(copy);
            return;
        }
    }
}
