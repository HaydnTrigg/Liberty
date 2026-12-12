using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;

namespace Liberty.Game.Content.MissionScripts;

public class GiveMetaBehaviorAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString Behavior = new();

    public GiveMetaBehaviorAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        Behavior.Id = NicknameId.Create(ini.GetValueString(1));
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc == null)
        {
            return;
        }

        bool found = Mission.MetaBehaviors.TryGetValue(Behavior.Id, out List<MetaBehaviorDefinition>? definitions);
        if (!found)
        {
            return;
        }

        npc.CancelDirectives();

        if (definitions.Count != 0)
        {
            MetaBehaviorInfo? info = (MetaBehaviorInfo?)definitions[0];
            info.Owner = npc;
            npc.SetBehavior(info, true);
            info.Owner = null;
        }
    }
}
