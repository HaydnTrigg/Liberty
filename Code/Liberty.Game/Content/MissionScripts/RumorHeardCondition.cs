using System;

namespace Liberty.Game.Content.MissionScripts;

public class RumorHeardCondition : TriggerCondition
{
    public RumorHeardCondition(MissionBase? mission) : base(mission)
    {
        Location = 0;
    }

    public uint Location;

    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";

    public override void Read(IniFileReader ini)
    {
        string fixture = Fixture;
        uint roomBase = 0;

        TriggerCondition.ReadCharacterPlace(ini, ref fixture, ref roomBase, ref Location);
        Fixture = fixture;
    }

    public override bool Test(int @event, object? data)
    {
        RumorHeardMessage? rumor = (RumorHeardMessage?)data;

        return data != null && Mission.OwnerClient == rumor.Client && Location == Mission.RoomId &&
            string.Equals(Fixture, rumor.Fixture, StringComparison.OrdinalIgnoreCase);
    }
}
