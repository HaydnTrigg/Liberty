using System;

namespace Liberty.Game.Content.MissionScripts;

public class SpawnShipRelativeAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string RelativeObject { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string ShipName { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Offset = Transform.Identity;

    public RelativePlacement Mode;

    public bool HasName;

    public IdString Objectives = new();

    public float Angle;

    public SpawnShipRelativeAction(MissionBase mission) : base(mission)
    {
        Mode = RelativePlacement.Point;
        HasName = false;
        Angle = -1.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Name = ini.GetValueString(0);
        Objectives.Id = NicknameId.Create(ini.GetValueString(1));
        RelativeObject = ini.GetValueString(2);

        string kind = ini.GetValueString(3);
        if (string.Equals(kind, "DIRECTIONAL", StringComparison.OrdinalIgnoreCase))
        {
            Mode = RelativePlacement.Directional;
        }
        else if (string.Equals(kind, "POINT", StringComparison.OrdinalIgnoreCase))
        {
            Mode = RelativePlacement.Point;
        }
        else if (string.Equals(kind, "RELATIVE", StringComparison.OrdinalIgnoreCase))
        {
            Mode = RelativePlacement.Relative;
        }

        float z = ini.GetValueFloat(6);
        float y = ini.GetValueFloat(5);
        float x = ini.GetValueFloat(4);
        Offset.Translation = new Vector(x, y, z);
        if (!ini.IsValueEmpty(7))
        {
            Angle = ini.GetValueFloat(7);
            if (!ini.IsValueEmpty(8))
            {
                HasName = true;
                ShipName = ini.GetValueString(8);
            }
        }
    }

    public override void Execute()
    {
        foreach (MissionFormation wing in Mission.Formations)
        {
            foreach (MissionShip ship in wing.Ships)
            {
                if (Name != ship.Nickname && Name != wing.Nickname)
                {
                    continue;
                }

                MissionFormation copy = wing.Clone();
                copy.Ships.Clear();
                copy.Ships.Add(ship.Clone());

                if (!Objectives.IsEmpty())
                {
                    if (Objectives.Id != NicknameId.Create(TriggerAction.NoObjectives))
                    {
                        copy.Ships[0].InitialObjectives.Id = Objectives.Id;
                    }

                    ObjectId objectId = Mission.FindObjectId(RelativeObject);
                    TriggerAction.PlaceRelative(Mode, objectId, Offset, Angle, ref copy.Transform);
                    if (HasName)
                    {
                        copy.Ships[0].Nickname = ShipName;
                    }
                }
                Mission.SpawnFormation(copy);
                break;
            }
        }
    }
}
