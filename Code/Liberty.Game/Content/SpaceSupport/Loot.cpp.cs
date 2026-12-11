
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.Loot_cpp;

public partial class SpaceSupport
{
    public void make_loot(SystemInfo? system, uint ship, EquipDescVector loot, bool phantom)
    {
        List<EquipDesc> items = loot.equip;

        items.SortAsVisualCpp((a, b) => a.get_arch_id() < b.get_arch_id());
        for (int index = 0; index < items.Count; index++)
        {
            EquipDesc item = items[index];
            while (index + 1 < items.Count && items[index + 1].get_arch_id() == item.get_arch_id())
            {
                item.set_count(item.get_count() + items[index + 1].get_count());
                items.RemoveAt(index + 1);
            }
        }

        NpcDirectives? npc = system!.find_ship(ship);

        if (npc == null)
        {
            return;
        }

        List<MPlayer?> players = new();
        float worth = 0.0f;

        system.get_players_near(npc.get_position(), LOOT_PLAYER_RANGE, players);
        foreach (MPlayer? player in players)
        {
            worth += player!.get_worth();
        }

        foreach (EquipDesc item in items)
        {
            int total_worth = FloatToInt(worth);
            uint good = 0;
            bool commodity = false;

            Pub.TranslateArchToGood(item.get_arch_id(), ref good);
            Pub.IsCommodity(good, ref commodity);

            LootProps? props = FindLootProps(good);

            if (props == null)
            {
                props = commodity ? FindDefaultCommodityLoot() : FindDefaultEquipmentLoot();
            }

            int item_count = item.get_count();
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

            item.set_status((float)(Globals.RandomFraction() * 0.3f + 0.5));
            item.set_count(count);
        }

        if (phantom && npc.is_npc_ship() && npc.get_affiliation() != NO_PHANTOM_LOOT_AFFILIATION)
        {
            List<PhantomLoot?> phantoms = new();

            GetPhantomLoot(((NpcShip)npc).get_rank(), phantoms);
            foreach (PhantomLoot? loot_type in phantoms)
            {
                if (RandomChance(loot_type!.chance))
                {
                    EquipDesc item = new();

                    item.set_arch_id(loot_type.nickname.get_id());
                    item.set_count((int)RandomRange(loot_type.min_drop, loot_type.max_drop));
                    items.Add(item);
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

        loot.equip.Add(message.item.Clone());
        make_loot(GetSystemInfo(message.system), message.@object, loot, false);
        message.item.CopyFrom(loot.equip[0]);
    }
}

internal static partial class Loot_cpp
{
    internal const float LOOT_PLAYER_RANGE = 5000.0f;
    internal const uint NO_PHANTOM_LOOT_AFFILIATION = 0x62E8;
}
