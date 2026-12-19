using System.Collections.Generic;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class GiveMetaBehaviorAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public IdString Behavior = new();

    public GiveMetaBehaviorAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        Behavior.Id = NicknameId.Create(ini.GetString(1));
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc == null)
        {
            return;
        }

        if (!Mission.MetaBehaviors.TryGetValue(Behavior.Id, out List<MetaBehaviorDefinition>? definitions))
        {
            return;
        }

        npc.CancelDirectives();

        if (definitions.Count != 0)
        {
            MetaBehaviorInfo info = (MetaBehaviorInfo)definitions[0];
            info.Owner = npc;
            npc.SetBehavior(info, true);
            info.Owner = null;
        }
    }
}
