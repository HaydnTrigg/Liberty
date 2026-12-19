using System;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RumorHeardCondition : TriggerCondition
{
    public RumorHeardCondition(MissionBase mission) : base(mission)
    {
    }

    public RoomId Location;

    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public override void Read(IniReader ini)
    {
        string fixture = Fixture;
        BaseId roomBase = BaseId.None;

        TriggerCondition.ReadCharacterPlace(ini, ref fixture, ref roomBase, ref Location);
        Fixture = fixture;
    }

    public override bool Test(ControllerMessage? message)
    {
        return message is RumorHeardMessage rumor && Mission.OwnerClient == rumor.Client && Location == Mission.RoomId &&
            string.Equals(Fixture, rumor.Fixture, StringComparison.OrdinalIgnoreCase);
    }
}
