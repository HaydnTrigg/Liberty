namespace Liberty.Game.Content.MissionScripts;

public class SetVibeLabelAction : TriggerAction
{
    public IdString FirstLabel = new();

    public IdString SecondLabel = new();

    public float Min;

    public float Max;

    public SetVibeLabelAction(MissionBase? mission) : base(mission)
    {
        Min = 0.0f;
        Max = 0.0f;
    }

    public override void Read(IniFileReader ini)
    {
        FirstLabel.CopyFrom(ini.GetValueString(0));
        SecondLabel.CopyFrom(ini.GetValueString(1));

        Min = TriggerAction.ReadReputationValue(ini, 2, Mission);
        Max = Min;
        if (!ini.IsValueEmpty(3))
        {
            Max = TriggerAction.ReadReputationValue(ini, 3, Mission);
        }
    }

    public override void Execute()
    {
        foreach (NpcShip? ship in Mission!.NpcShips.Values)
        {
            if (!ship!.HasLabel(FirstLabel.Id))
            {
                continue;
            }

            foreach (NpcShip? target in Mission.NpcShips.Values)
            {
                if (target != null && target.HasLabel(SecondLabel.Id) && !NicknameId.IsNull(ship.GetId()) &&
                    !NicknameId.IsNull(target.GetId()))
                {
                    Mission.SetVibe(ship.GetId(), target.GetId(), Min, Max);
                }
            }

            foreach (MissionSolar solar in Mission.Solars)
            {
                if (solar.HasLabel(SecondLabel.Id) && !NicknameId.IsNull(ship.GetId()) && !NicknameId.IsNull(solar.Id))
                {
                    Mission.SetVibe(ship.GetId(), solar.Id, Min, Max);
                }
            }
        }

        foreach (MissionSolar solar in Mission.Solars)
        {
            if (!solar.HasLabel(FirstLabel.Id))
            {
                continue;
            }

            foreach (NpcShip? target in Mission.NpcShips.Values)
            {
                if (target!.HasLabel(SecondLabel.Id) && !NicknameId.IsNull(solar.Id) && !NicknameId.IsNull(target.GetId()))
                {
                    Mission.SetVibe(solar.Id, target.GetId(), Min, Max);
                }
            }
        }
    }
}
