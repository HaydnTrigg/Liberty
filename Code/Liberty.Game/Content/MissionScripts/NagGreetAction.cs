using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NagGreetAction : TriggerAction
{
    public IdString Nag = new();

    public string Speaker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public NagGreetAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Nag.Id = NicknameId.Create(ini.GetString(0));
        Speaker = ini.GetString(1);
    }

    public override void Execute()
    {
        if (ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return;
        }

        SpaceNpc? npc = MissionNags.FindNagNpc(Mission, Speaker);

        MissionGreetNag greet = new MissionGreetNag();
        greet.Speaker = Mission.FindObjectId(Speaker);
        MissionNags.SetNagSpeaker(greet, Mission, npc);

        if (!Mission.Nags.Objects.TryAdd(Nag.Id, greet))
        {
            greet.Delete();
        }
    }
}
