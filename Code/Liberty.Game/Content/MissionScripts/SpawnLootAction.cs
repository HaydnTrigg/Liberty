namespace Liberty.Game.Content.MissionScripts;

public class SpawnLootAction : TriggerAction
{
    public string Name { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public Transform Transform = Transform.Identity;

    public bool HasPosition;

    public bool HasOrientation;

    public SpawnLootAction(MissionBase? mission) : base(mission)
    {
        HasPosition = false;
        HasOrientation = false;
    }

    public override void Read(IniFileReader ini)
    {
        Name = ini.GetValueString(0);
        HasPosition = TriggerAction.ReadPlacement(ini, 1, ref Transform, ref HasOrientation);
    }

    public override void Execute()
    {
        foreach (MissionLoot loot in Mission.Loots)
        {
            if (Name != loot.Name)
            {
                continue;
            }

            if (HasPosition)
            {
                MissionLoot copy = loot.Clone();
                copy.Loot.Position = Transform.Translation;
                if (HasOrientation)
                {
                    copy.Loot.Orientation = Transform.Orientation;
                }
                Mission.SpawnLoot(copy);
            }
            else
            {
                Mission.SpawnLoot(loot);
            }
            break;
        }
    }
}
