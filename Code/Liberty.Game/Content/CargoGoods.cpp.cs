
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.CargoGoods_cpp;

public static partial class Globals
{
    public static Attitude GetAttitude(uint group, uint other)
    {
        float reputation = 0;
        Pub.Reputation.GetReputation(group, other, ref reputation);
        return AttitudeOf(reputation);
    }

    public static Attitude GetAttitude(uint group, int rep)
    {
        float reputation = 0;
        Pub.Reputation.GetReputation(rep, group, ref reputation);
        return AttitudeOf(reputation);
    }

    public static float GetHostileToShare(weighted_vector<uint> factions, uint group)
    {
        if (factions.Count == 0)
        {
            return 0.0f;
        }

        float hostile_weight = 0.0f;
        float total = 0.0f;
        foreach ((uint faction, float weight) in factions)
        {
            if (GetAttitude(faction, group) == Attitude.Hostile)
            {
                hostile_weight += weight;
            }
            total += weight;
        }

        float scale = 1.0f / total;
        return scale * hostile_weight;
    }

    public static void GetFactionsWithShips(VectorSet<uint> ships, VectorSet<uint> factions)
    {
        factions.Clear();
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
                if (!props.npc_ships.Contains(ship))
                {
                    all = false;
                    break;
                }
            }
            if (all)
            {
                factions.AddUnique(group);
            }
        }
    }

    public static void GetFactionsWithClass(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.Clear();
        foreach (uint group in GetFactionGroups())
        {
            FactionProps? props = FindFactionProps(group);
            if (props == null)
            {
                continue;
            }
            foreach (uint ship in props.npc_ships)
            {
                NpcShipArch? arch = FindNpcShipArch(ship, ContentModule.Current.g_npc_ship_archs);
                if (arch != null && Intersection(classes, arch.npc_class).Count != 0)
                {
                    factions.AddUnique(group);
                    break;
                }
            }
        }
    }

    public static void GetFactionsWithClasses(VectorSet<uint> classes, VectorSet<uint> factions)
    {
        factions.Clear();
        foreach (uint group in GetFactionGroups())
        {
            FactionProps? props = FindFactionProps(group);
            if (props == null)
            {
                continue;
            }
            foreach (uint ship in props.npc_ships)
            {
                if (HasShipClasses(classes, FindNpcShipArch(ship, ContentModule.Current.g_npc_ship_archs)))
                {
                    factions.AddUnique(group);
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
                if (arch.npc_class.Contains(ship_class))
                {
                    continue;
                }

                VectorSet<uint> properties = new();
                GetShipClasses(arch.ship_arch, properties);
                if (!properties.Contains(ship_class))
                {
                    return false;
                }
            }
            else
            {
                bool found = false;
                foreach (uint member in members)
                {
                    if (arch.npc_class.Contains(member))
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
            NpcShipArch? arch = FindNpcShipArch(ship, ContentModule.Current.g_npc_ship_archs);
            if (arch == null)
            {
                continue;
            }
            foreach (uint ship_class in classes)
            {
                if (arch.npc_class.Contains(ship_class))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static void GetNpcShipArchs(uint faction, VectorSet<uint> classes, List<NpcShipArch?> archs)
    {
        archs.Clear();
        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return;
        }
        foreach (uint ship in props.npc_ships)
        {
            NpcShipArch? arch = FindNpcShipArch(ship, ContentModule.Current.g_npc_ship_archs);
            if (HasShipClasses(classes, arch))
            {
                archs.Add(arch);
            }
        }
    }

    public static NpcShipArch? PickNpcShipArch(uint faction, VectorSet<uint> classes, int level)
    {
        NpcShipArch? nearest = null;
        List<NpcShipArch?> archs = new();

        if (FindFactionProps(faction) != null)
        {
            GetNpcShipArchs(faction, classes, archs);

            if (level > 0)
            {
                foreach (NpcShipArch? arch in archs)
                {
                    if (nearest == null || global::System.Math.Abs(level - arch!.get_level()) < global::System.Math.Abs(level - nearest.get_level()))
                    {
                        nearest = arch;
                    }
                }
                archs.RemoveAll(arch => arch!.get_level() < level - 1 || arch.get_level() > level + 1);
            }

            if (archs.Count == 0 && nearest != null)
            {
                archs.Add(nearest);
            }
        }

        return archs.Count != 0 ? archs[RandomElementIndex(archs)] : nearest;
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

    public static void FitCargo(uint ship_arch, weighted_vector<GoodCount> cargo)
    {
        uint space = 0;
        Pub.GetCargoHoldSize(ship_arch, ref space);
        space = (uint)DoubleToLong(space * 0.8);

        uint total = 0;
        foreach ((GoodCount good, float weight) in cargo)
        {
            total = (uint)FloatToLong(total + weight);
            if (good.count > 0)
            {
                float volume = 0.0f;
                Pub.GetGoodProperties(good.id, ref volume);

                uint used = (uint)FloatToLong(good.count * volume);
                space = used >= space ? 0 : space - used;
            }
        }

        for (int index = 0; index < cargo.Count;)
        {
            (GoodCount good, float weight) = cargo[index];
            if (weight > 0.0f && total > 0)
            {
                float share = weight / total * space;
                float volume = 0.0f;
                Pub.GetGoodProperties(good.id, ref volume);
                good.count = volume > 0.0f && volume <= share ? (uint)FloatToLong(share / volume) : 0;
                cargo[index] = (good, weight);
            }

            if (good.count == 0)
            {
                cargo.RemoveAt(index);
            }
            else
            {
                ++index;
            }
        }
    }

    public static void AddMarketGoods(List<uint> goods, List<GoodCount> market, weighted_vector<GoodCount> weighted)
    {
        foreach (uint good in goods)
        {
            foreach (GoodCount entry in market)
            {
                if (entry.id == good)
                {
                    weighted.Add((entry, entry.count != 0 ? (float)entry.count : 1.0f));
                }
            }
        }
    }

    public static void PickCargo(NpcShipInfo info, weighted_vector<GoodCount> cargo)
    {
        cargo.Clear();

        BaseInfo? home_base = null;
        BaseInfo? destination_base = null;
        MetaBehaviorParams @params = (MetaBehaviorParams)info.behavior;
        uint home = 0;
        uint destination = 0;
        @params.get_route(ref home, ref destination, ref home_base, ref destination_base);

        FactionProps? props = FindFactionProps(info.rep.@object!.get_affiliation());
        if (props == null)
        {
            return;
        }
        bool found = false;
        uint good = 0;
        uint wanted_good = 0;

        if (home_base != null)
        {
            List<GoodCount> home_sales = new();
            home_base.get_commodities_for_sale(home_sales);
            weighted_vector<GoodCount> home_goods = new();
            AddMarketGoods(props.goods, home_sales, home_goods);

            List<GoodCount> destination_demand = new();
            if (destination_base != null)
            {
                destination_base.get_commodities_in_demand(destination_demand);
            }

            weighted_vector<GoodCount> trade_goods = new();
            FilterMarketGoods(destination_demand, home_goods, trade_goods);
            if (trade_goods.Count != 0)
            {
                found = true;
                good = PickGood(trade_goods);
            }
            else
            {
                List<GoodCount> home_demand = new();
                home_base.get_commodities_in_demand(home_demand);
                weighted_vector<GoodCount> home_wanted = new();
                AddMarketGoods(props.goods, home_demand, home_wanted);

                weighted_vector<GoodCount> both_wanted = new();
                FilterMarketGoods(destination_demand, home_wanted, both_wanted);
                if (both_wanted.Count != 0)
                {
                    found = true;
                    good = PickGood(both_wanted);
                }
                else
                {
                    if (destination_base != null)
                    {
                        List<GoodCount> destination_sales = new();
                        destination_base.get_commodities_for_sale(destination_sales);
                        weighted_vector<GoodCount> destination_goods = new();
                        AddMarketGoods(props.goods, destination_sales, destination_goods);
                        if (destination_goods.Count != 0)
                        {
                            found = true;
                            wanted_good = PickGood(destination_goods);
                        }
                    }

                    if (!found)
                    {
                        if (home_goods.Count != 0)
                        {
                            found = true;
                            good = PickGood(home_goods);
                        }
                        else if (home_wanted.Count != 0)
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
            List<GoodCount> destination_sales = new();
            destination_base.get_commodities_for_sale(destination_sales);
            weighted_vector<GoodCount> destination_goods = new();
            AddMarketGoods(props.goods, destination_sales, destination_goods);
            if (destination_goods.Count != 0)
            {
                found = true;
                wanted_good = PickGood(destination_goods);
            }
            else
            {
                List<GoodCount> destination_demand = new();
                destination_base.get_commodities_in_demand(destination_demand);
                weighted_vector<GoodCount> destination_wanted = new();
                AddMarketGoods(props.goods, destination_demand, destination_wanted);
                if (destination_wanted.Count != 0)
                {
                    found = true;
                    good = PickGood(destination_wanted);
                }
            }
        }

        if (!found)
        {
            if (props.goods.Count == 0)
            {
                return;
            }
            good = props.goods[RandomIndex(props.goods.Count)];
        }

        @params.good = good;
        @params.wanted_good = wanted_good;
        if (good != 0)
        {
            cargo.Add((new GoodCount(good, 1), 1.0f));
            FitCargo(info.ship_arch, cargo);
            foreach ((GoodCount entry, float _) in cargo)
            {
                info.cargo.Add(entry);
            }
        }
    }
}

internal static partial class CargoGoods_cpp
{
    internal static Attitude AttitudeOf(float reputation)
    {
        if (reputation >= ATTITUDE_NEUTRAL_MAX)
        {
            return Attitude.Friendly;
        }
        return reputation > ATTITUDE_NEUTRAL_MIN ? Attitude.Neutral : Attitude.Hostile;
    }

    internal static void FilterMarketGoods(List<GoodCount> wanted, weighted_vector<GoodCount> goods, weighted_vector<GoodCount> result)
    {
        foreach (GoodCount want in wanted)
        {
            foreach ((GoodCount value, float weight) good in goods)
            {
                if (want.id == good.value.id)
                {
                    result.Add(good);
                }
            }
        }
    }

    internal static uint PickGood(weighted_vector<GoodCount> goods)
    {
        return goods[goods.Pick()].value.id;
    }
}
