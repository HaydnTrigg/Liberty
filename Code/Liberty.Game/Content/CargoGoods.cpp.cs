
namespace Liberty.Game.Content;
using static Liberty.Game.Content.CargoGoods_cpp;

public static partial class Globals
{
    public static int GetAttitude(uint group, uint other)
    {
        float reputation = 0;
        Pub.Reputation.GetReputation(group, other, ref reputation);
        return AttitudeOf(reputation);
    }

    public static int GetAttitude(uint group, int rep)
    {
        float reputation = 0;
        Pub.Reputation.GetReputation(rep, group, ref reputation);
        return AttitudeOf(reputation);
    }

    public static void GetHostileShares(weighted_vector<uint> factions, uint group, ref float hostile, ref float hostile_back)
    {
        if (factions.empty())
        {
            hostile = 0.0f;
            hostile_back = 0.0f;
            return;
        }

        float hostile_weight = 0.0f;
        float hostile_back_weight = 0.0f;
        float total = 0.0f;
        foreach (ref StdPair<uint, float> faction in factions)
        {
            if ((GetAttitude(group, faction.first) & ATTITUDE_FLAG_HOSTILE) != 0)
            {
                hostile_weight += faction.second;
            }
            if ((GetAttitude(faction.first, group) & ATTITUDE_FLAG_HOSTILE) != 0)
            {
                hostile_back_weight += faction.second;
            }
            total += faction.second;
        }

        float scale = 1.0f / total;
        hostile = hostile_weight * scale;
        hostile_back = scale * hostile_back_weight;
    }

    public static void GetFactionsWithShips(VectorSet<uint> ships, VectorSet<uint> factions)
    {
        factions.clear();
        foreach (uint group in GetFactionGroups())
        {
            FactionProps? props = FindFactionProps(group);
            if (props == null)
            {
                continue;
            }

            bool all = true;
            foreach (uint ship in ships)
            {
                if (Std.find(props.npc_ships.begin(), props.npc_ships.end(), ship) == props.npc_ships.end())
                {
                    all = false;
                    break;
                }
            }
            if (all)
            {
                factions.insert(group);
            }
        }
    }

    public static void GetFactionsWithClass(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.clear();
        foreach (uint group in GetFactionGroups())
        {
            FactionProps? props = FindFactionProps(group);
            if (props == null)
            {
                continue;
            }
            foreach (uint ship in props.npc_ships)
            {
                NpcShipArch? arch = FindNpcShipArch(ship, g_npc_ship_archs);
                if (arch != null && !Intersection(classes, arch.npc_class).empty())
                {
                    factions.insert(group);
                    break;
                }
            }
        }
    }

    public static void GetFactionsWithClasses(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.clear();
        foreach (uint group in GetFactionGroups())
        {
            FactionProps? props = FindFactionProps(group);
            if (props == null)
            {
                continue;
            }
            foreach (uint ship in props.npc_ships)
            {
                if (HasShipClasses(classes, FindNpcShipArch(ship, g_npc_ship_archs)))
                {
                    factions.insert(group);
                    break;
                }
            }
        }
    }

    public static bool HasShipClasses(VectorSet<uint> classes, NpcShipArch? arch)
    {
        if (arch == null)
        {
            return false;
        }
        foreach (uint ship_class in classes)
        {
            VectorSet<uint>? members = FindShipClass(ship_class);
            if (members == null)
            {
                if (arch.npc_class.contains(ship_class))
                {
                    continue;
                }

                VectorSet<uint> properties = new();
                GetShipClasses(arch.ship_arch, properties);
                if (!properties.contains(ship_class))
                {
                    return false;
                }
            }
            else
            {
                bool found = false;
                foreach (uint member in members)
                {
                    if (arch.npc_class.contains(member))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public static bool HasShipClass(uint faction, VectorSet<uint> classes)
    {
        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return false;
        }

        foreach (uint ship in props.npc_ships)
        {
            NpcShipArch? arch = FindNpcShipArch(ship, g_npc_ship_archs);
            if (arch == null)
            {
                continue;
            }
            foreach (uint ship_class in classes)
            {
                if (arch.npc_class.contains(ship_class))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static void GetNpcShipArchs(uint faction, VectorSet<uint> classes, StdList<NpcShipArch?> archs)
    {
        archs.clear();
        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return;
        }
        foreach (uint ship in props.npc_ships)
        {
            NpcShipArch? arch = FindNpcShipArch(ship, g_npc_ship_archs);
            if (HasShipClasses(classes, arch))
            {
                archs.push_back(arch);
            }
        }
    }

    public static NpcShipArch? PickNpcShipArch(uint faction, VectorSet<uint> classes, int level)
    {
        NpcShipArch? nearest = null;
        StdList<NpcShipArch?> archs = new();

        if (FindFactionProps(faction) != null)
        {
            GetNpcShipArchs(faction, classes, archs);

            if (level > 0)
            {
                StdList<NpcShipArch?>.Iterator it = archs.begin();
                while (it != archs.end())
                {
                    int arch_level = it.Value!.get_level();
                    if (nearest == null || global::System.Math.Abs(level - arch_level) < global::System.Math.Abs(level - nearest.get_level()))
                    {
                        nearest = it.Value;
                    }

                    if (arch_level < level - 1 || arch_level > level + 1)
                    {
                        it = archs.erase(it);
                    }
                    else
                    {
                        ++it;
                    }
                }
            }

            if (archs.empty() && nearest != null)
            {
                archs.push_back(nearest);
            }
        }

        StdList<NpcShipArch?>.Iterator pick = RandomElement(ref archs);
        return pick != archs.end() ? pick.Value : nearest;
    }

    public static uint RoundPrice(uint price)
    {
        if (price <= 100)
        {
            return price;
        }

        global::System.Span<uint> digits = stackalloc uint[16];
        int count = 0;
        uint scale = 1;
        for (uint rest = price; rest > 0; rest /= 10)
        {
            digits[count++] = rest % 10;
            scale *= 10;
        }

        bool low = digits[count - 1] < 5;
        uint result = 0;
        scale /= 10;
        result += digits[--count] * scale;
        scale /= 10;
        result += digits[--count] * scale;
        scale /= 10;
        if (low)
        {
            count--;
            result += (uint)(digits[count] < 5 ? 0 : 5) * scale;
        }
        return result;
    }

    public static void FitCargo(uint ship_arch, weighted_vector<StdPair<uint, uint>> cargo)
    {
        uint space = 0;
        Pub.GetCargoHoldSize(ship_arch, ref space);
        space = (uint)DoubleToLong(space * 0.8);

        uint total = 0;
        for (StdVector<StdPair<StdPair<uint, uint>, float>>.Iterator it2 = cargo.begin(); it2 != cargo.end(); ++it2)
        {
            total = (uint)FloatToLong(total + it2.Value.second);
            if (it2.Value.first.second > 0)
            {
                float volume = 0.0f;
                float price = 0;
                Pub.GetGoodProperties(it2.Value.first.first, ref volume, ref price);

                uint used = (uint)FloatToLong(it2.Value.first.second * volume);
                space = used >= space ? 0 : space - used;
            }
        }

        StdVector<StdPair<StdPair<uint, uint>, float>>.Iterator it = cargo.begin();
        while (it != cargo.end())
        {
            if (it.Value.second > 0.0f && total > 0)
            {
                float share = it.Value.second / total * space;
                float volume = 0.0f;
                float price = 0;
                Pub.GetGoodProperties(it.Value.first.first, ref volume, ref price);
                if (volume > 0.0f && volume <= share)
                {
                    it.Value.first.second = (uint)FloatToLong(share / volume);
                }
                else
                {
                    it.Value.first.second = 0;
                }
            }

            if (it.Value.first.second == 0)
            {
                it = cargo.erase(it);
            }
            else
            {
                ++it;
            }
        }
    }

    public static void AddMarketGoods(StdVector<uint> goods, StdVector<StdPair<uint, uint>> market, weighted_vector<StdPair<uint, uint>> weighted)
    {
        foreach (uint good in goods)
        {
            foreach (ref StdPair<uint, uint> entry in market)
            {
                if (entry.first == good)
                {
                    weighted.push_back(new StdPair<StdPair<uint, uint>, float>(entry, entry.second != 0 ? (float)entry.second : 1.0f));
                }
            }
        }
    }

    public static void PickCargo(SystemInfo? system, NpcShipInfo info, weighted_vector<StdPair<uint, uint>> cargo)
    {
        cargo.clear();

        BaseInfo? home_base = null;
        BaseInfo? destination_base = null;
        MetaBehaviorParams @params = (MetaBehaviorParams)info.behavior.ptr!;
        uint home = 0;
        uint destination = 0;
        @params.get_route(ref home, ref destination, ref home_base, ref destination_base);

        FactionProps? props = FindFactionProps(info.rep.ptr!.get_affiliation());
        if (props == null)
        {
            return;
        }
        bool found = false;
        uint good = 0;
        uint wanted_good = 0;

        if (home_base != null)
        {
            StdVector<StdPair<uint, uint>> home_sales = new();
            home_base.get_commodities_for_sale(home_sales);
            weighted_vector<StdPair<uint, uint>> home_goods = new();
            AddMarketGoods(props.goods, home_sales, home_goods);

            StdVector<StdPair<uint, uint>> destination_demand = new();
            if (destination_base != null)
            {
                destination_base.get_commodities_in_demand(destination_demand);
            }

            weighted_vector<StdPair<uint, uint>> trade_goods = new();
            FilterMarketGoods(destination_demand, home_goods, trade_goods);
            if (!trade_goods.empty())
            {
                found = true;
                good = PickGood(trade_goods);
            }
            else
            {
                StdVector<StdPair<uint, uint>> home_demand = new();
                home_base.get_commodities_in_demand(home_demand);
                weighted_vector<StdPair<uint, uint>> home_wanted = new();
                AddMarketGoods(props.goods, home_demand, home_wanted);

                weighted_vector<StdPair<uint, uint>> both_wanted = new();
                FilterMarketGoods(destination_demand, home_wanted, both_wanted);
                if (!both_wanted.empty())
                {
                    found = true;
                    good = PickGood(both_wanted);
                }
                else
                {
                    if (destination_base != null)
                    {
                        StdVector<StdPair<uint, uint>> destination_sales = new();
                        destination_base.get_commodities_for_sale(destination_sales);
                        weighted_vector<StdPair<uint, uint>> destination_goods = new();
                        AddMarketGoods(props.goods, destination_sales, destination_goods);
                        if (!destination_goods.empty())
                        {
                            found = true;
                            wanted_good = PickGood(destination_goods);
                        }
                    }

                    if (!found)
                    {
                        if (!home_goods.empty())
                        {
                            found = true;
                            good = PickGood(home_goods);
                        }
                        else if (!home_wanted.empty())
                        {
                            found = true;
                            good = PickGood(home_wanted);
                        }
                    }
                }
            }
        }
        else if (destination_base != null)
        {
            StdVector<StdPair<uint, uint>> destination_sales = new();
            destination_base.get_commodities_for_sale(destination_sales);
            weighted_vector<StdPair<uint, uint>> destination_goods = new();
            AddMarketGoods(props.goods, destination_sales, destination_goods);
            if (!destination_goods.empty())
            {
                found = true;
                wanted_good = PickGood(destination_goods);
            }
            else
            {
                StdVector<StdPair<uint, uint>> destination_demand = new();
                destination_base.get_commodities_in_demand(destination_demand);
                weighted_vector<StdPair<uint, uint>> destination_wanted = new();
                AddMarketGoods(props.goods, destination_demand, destination_wanted);
                if (!destination_wanted.empty())
                {
                    found = true;
                    good = PickGood(destination_wanted);
                }
            }
        }

        if (!found)
        {
            if (props.goods.empty())
            {
                return;
            }
            good = props.goods[RandomIndex(props.goods.size())];
        }

        @params.good = good;
        @params.wanted_good = wanted_good;
        if (good != 0)
        {
            cargo.push_back(new StdPair<StdPair<uint, uint>, float>(new StdPair<uint, uint>(good, 1), 1.0f));
            FitCargo(info.ship_arch, cargo);
            foreach (ref StdPair<StdPair<uint, uint>, float> entry in cargo)
            {
                info.cargo.push_back(entry.first);
            }
        }
    }
}

internal static partial class CargoGoods_cpp
{
    internal static int AttitudeOf(float reputation)
    {
        if (reputation >= ATTITUDE_NEUTRAL_MAX)
        {
            return ATTITUDE_FLAG_FRIENDLY;
        }
        return reputation > ATTITUDE_NEUTRAL_MIN ? ATTITUDE_FLAG_NEUTRAL : ATTITUDE_FLAG_HOSTILE;
    }

    internal static void FilterMarketGoods(StdVector<StdPair<uint, uint>> wanted, weighted_vector<StdPair<uint, uint>> goods, weighted_vector<StdPair<uint, uint>> result)
    {
        foreach (ref StdPair<uint, uint> want in wanted)
        {
            foreach (ref StdPair<StdPair<uint, uint>, float> good in goods)
            {
                if (want.first == good.first.first)
                {
                    result.push_back(good);
                }
            }
        }
    }

    internal static uint PickGood(weighted_vector<StdPair<uint, uint>> goods)
    {
        return goods.Pick().Value.first.first;
    }
}
