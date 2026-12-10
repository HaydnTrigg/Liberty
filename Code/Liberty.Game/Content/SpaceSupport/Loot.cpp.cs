
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Loot_cpp;

public partial class SpaceSupport
{
    public void make_loot(SystemInfo? system, uint ship, EquipDescVector loot, bool phantom)
    {
        StdVector<EquipDesc> items = loot.equip;

        Std.sort(items.begin(), items.end(), LootLess);
        for (StdVector<EquipDesc>.Iterator it = items.begin(); it != items.end(); ++it)
        {
            StdVector<EquipDesc>.Iterator next = it + 1;

            while (next != items.end() && next.Value.get_arch_id() == it.Value.get_arch_id())
            {
                it.Value.set_count(it.Value.get_count() + next.Value.get_count());
                next = items.erase(next);
            }
        }

        NpcDirectives? npc = system!.find_ship(ship);

        if (npc == null)
        {
            return;
        }

        StdVector<MPlayer?> players = new();
        float worth = 0.0f;

        system.get_players_near(npc.get_position(), LOOT_PLAYER_RANGE, players);
        foreach (MPlayer? player in players)
        {
            worth += player!.get_worth();
        }

        for (StdVector<EquipDesc>.Iterator it = items.begin(); it != items.end(); ++it)
        {
            int total_worth = FloatToInt(worth);
            uint good = 0;
            bool commodity = false;

            Pub.TranslateArchToGood(it.Value.get_arch_id(), ref good);
            Pub.IsCommodity(good, ref commodity);

            LootProps? props = FindLootProps(good);

            if (props == null)
            {
                props = commodity ? FindDefaultCommodityLoot() : FindDefaultEquipmentLoot();
            }

            int item_count = it.Value.get_count();
            int count = 0;

            if (total_worth >= props!.min_worth)
            {
                int excess = total_worth - props.min_worth;
                int droppable = 0;

                if (excess > 0)
                {
                    droppable = item_count;
                    if (props.worth_mult != 0)
                    {
                        droppable = DoubleToInt(global::System.Math.Floor((item_count < excess / props.worth_mult ? item_count : excess / props.worth_mult) + 0.5));
                    }
                }

                droppable = props.max_drop < props.min_drop + droppable ? props.max_drop : props.min_drop + droppable;

                float amount = (item_count < droppable ? item_count : droppable) * props.drop_chance;
                int drop = DoubleToInt(global::System.Math.Floor((double)amount));

                if (RandomChance((float)(amount - global::System.Math.Floor((double)amount))))
                {
                    drop++;
                }
                count = props.max_drop_large < drop ? props.max_drop_large : drop;
            }

            it.Value.set_status((float)(Globals.RandomFraction() * 0.3f + 0.5));
            it.Value.set_count(count);
        }

        if (phantom && npc.is_npc_ship() && npc.get_affiliation() != NO_PHANTOM_LOOT_AFFILIATION)
        {
            StdVector<PhantomLoot?> phantoms = new();

            GetPhantomLoot(((NpcShip)npc).get_rank(), phantoms);
            foreach (PhantomLoot? loot_type in phantoms)
            {
                if (RandomChance(loot_type!.chance))
                {
                    EquipDesc item = new();

                    item.set_arch_id(loot_type.nickname.get_id());
                    item.set_count((int)RandomRange(loot_type.min_drop, loot_type.max_drop));
                    items.push_back(item);
                }
            }
        }
    }

    public void player_loot(EquipLootMessage? message)
    {
        if (FindPlayerByShip(message!.inflictor) == null)
        {
            message.item.set_count(0);
            return;
        }

        EquipDescVector loot = new();

        loot.equip.push_back(message.item.Clone());
        make_loot(GetSystemInfo(message.system), message.@object, loot, false);
        message.item.CopyFrom(loot.equip.front());
    }
}

internal static partial class Loot_cpp
{
    internal const float LOOT_PLAYER_RANGE = 5000.0f;
    internal const uint NO_PHANTOM_LOOT_AFFILIATION = 0x62E8;

    internal static bool LootLess(EquipDesc a, EquipDesc b)
    {
        return a.get_arch_id() < b.get_arch_id();
    }
}
