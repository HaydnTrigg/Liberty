using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RemoveCargoAction : TriggerAction
{
    public string Cargo { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint Count;

    public RemoveCargoAction(MissionBase mission) : base(mission)
    {
        Count = 1;
    }

    public override void Read(IniReader ini)
    {
        Cargo = ini.GetString(0);
        if (!ini.IsEmpty(1))
        {
            Count = (uint)ini.GetInt(1);
        }
    }

    public override void Execute()
    {
        MissionLoot? loot = Mission.FindLoot(Mission.FindLootId(Cargo));
        if (loot == null)
        {
            return;
        }

        GoodId good = GoodId.None;
        GameApi.TranslateArchetypeToGood(loot.Loot.ArchetypeId, ref good);

        CargoItemFinder finder = new(good);
        Player.EnumerateCargo(Mission.OwnerClient, finder);
        if (!NicknameId.IsNull(finder.Id))
        {
            Player.RemoveCargo(Mission.OwnerClient, finder.Id, Count);
        }
    }
}
