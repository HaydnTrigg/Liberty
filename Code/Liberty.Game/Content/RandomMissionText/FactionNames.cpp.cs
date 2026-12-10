
namespace Liberty.Game.Content;
using static Liberty.Game.Content.FactionNames_cpp;

public partial class FactionNames
{
    public FactionNames()
    {
        large_ship_desig = 0;
        short_name = 0;
        middle_rank = 0;
        high_rank = 0;
        global::System.Array.Clear(rank_desigs);
        global::System.Array.Clear(texts);
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bool read(INI_Reader ini)
    {
        global::System.Action<NameRange> add_range = range =>
        {
            uint first = (uint)ini.get_value_int(0);
            int last = ini.is_value_empty(1) ? (int)first : ini.get_value_int(1);
            range.add(first, last);
        };

        if (ini.is_value("affiliation"))
        {
            Pub.Reputation.GetReputationGroup(ref group, ini.get_value_string());
            Pub.Reputation.GetShortGroupName(group, ref short_name);
        }
        else if (ini.is_value("firstname"))
        {
        }
        else if (ini.is_value("firstname_male"))
        {
            add_range(male_names);
            return true;
        }
        else if (ini.is_value("firstname_female"))
        {
            add_range(female_names);
            return true;
        }
        else if (ini.is_value("lastname"))
        {
            add_range(last_names);
            return true;
        }
        else if (ini.is_value("formation_desig"))
        {
            add_range(formation_desigs);
            return true;
        }
        else if (ini.is_value("large_ship_names"))
        {
            add_range(large_ship_names);
            return true;
        }
        else if (ini.is_value("large_ship_desig"))
        {
            large_ship_desig = (uint)ini.get_value_int(0);
        }
        else if (ini.is_value("rank_desig"))
        {
            for (int i = 0; i < 3; i++)
            {
                rank_desigs[i] = (uint)ini.get_value_int((uint)i);
            }
            middle_rank = ini.get_value_int(3);
            high_rank = ini.get_value_int(4);
        }

        return false;
    }

    public uint get_large_ship_desig()
    {
        return large_ship_desig;
    }

    public uint get_short_name()
    {
        return short_name;
    }

    public uint get_text(int index)
    {
        return texts[index];
    }

    public uint get_rank_desig(int rank)
    {
        if (rank < middle_rank)
        {
            return rank_desigs[0];
        }
        if (rank < high_rank)
        {
            return rank_desigs[1];
        }
        return rank_desigs[2];
    }

    public bool pick_name(ref uint first, ref uint last, int gender, bool use)
    {
        NameRange firsts = gender == 1 ? male_names : female_names;
        int first_count = firsts.count;
        int last_count = last_names.count;
        uint pairs = (uint)(first_count * last_count);
        uint first_name = 0;
        uint last_name = 0;
        bool found;

        global::System.Func<uint, uint, bool> is_free = (first_id, last_id) =>
        {
            return !names_used.contains(new CountedKey<StdPair<uint, uint>>(new StdPair<uint, uint>(first_id, last_id)));
        };

        if ((uint)names_used.size() < pairs)
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref first) &&
                !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref last))
            {
                int start = RandomIndex(first_count);
                int i = 0;
                for (; i < first_count; i++)
                {
                    first_name = firsts.get((uint)((start + i) % first_count));
                    if (SearchFree(last_count, index =>
                    {
                        last_name = last_names.get((uint)index);
                        return is_free(first_name, last_name);
                    }))
                    {
                        break;
                    }
                }
                found = i < first_count;
            }
            else if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref last))
            {
                first_name = 1;
                found = SearchFree(last_count, index =>
                {
                    last_name = last_names.get((uint)index);
                    return is_free(first_name, last_name);
                });
            }
            else
            {
                last_name = 1;
                found = SearchFree(first_count, index =>
                {
                    first_name = firsts.get((uint)index);
                    return is_free(first_name, last_name);
                });
            }
        }
        else
        {
            first_name = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref first) ?
                firsts.get((uint)RandomIndex(first_count)) : 1;
            last_name = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref last) ?
                last_names.get((uint)RandomIndex(last_count)) : 1;
            found = false;
        }

        if (use)
        {
            names_used.use(new StdPair<uint, uint>(first_name, last_name));
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref first))
        {
            first = first_name;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref last))
        {
            last = last_name;
        }
        return found;
    }

    public bool pick_formation(ref uint designation, ref int number, bool use)
    {
        int count = formation_desigs.count;
        uint pairs = (uint)(FORMATION_NUMBERS * count);

        if ((uint)formations_used.size() < pairs)
        {
            uint designation2 = designation;
            int number2 = number;

            int start = RandomIndex(count);
            int i = 0;
            for (; i < count; i++)
            {
                designation2 = formation_desigs.get((uint)((start + i) % count));
                if (SearchFree(FORMATION_NUMBERS, index =>
                {
                    number2 = index;
                    return !formations_used.contains(
                        new CountedKey<StdPair<uint, uint>>(new StdPair<uint, uint>(designation2, (uint)number2)));
                }))
                {
                    break;
                }
            }
            designation = designation2;
            number = number2;

            if (use)
            {
                formations_used.use(new StdPair<uint, uint>(designation, (uint)number));
            }
            return i < count;
        }

        designation = formation_desigs.get((uint)RandomIndex(count));
        number = RandomIndex(FORMATION_NUMBERS);
        if (use)
        {
            use_formation(designation, number);
        }
        return false;
    }

    public bool pick_large_ship_name(ref uint name, bool use)
    {
        int count = large_ship_names.count;

        if ((uint)large_ships_used.size() < (uint)count)
        {
            int i = RandomIndex(count);
            uint pick;
            do
            {
                pick = large_ship_names.get((uint)(i % count));
                i++;
            } while (large_ships_used.contains(new CountedKey<uint>(pick)));

            if (use)
            {
                large_ships_used.use(pick);
            }
            name = pick;
            return true;
        }

        uint pick2 = large_ship_names.get((uint)RandomIndex(count));
        if (use)
        {
            large_ships_used.use(pick2);
        }
        name = pick2;
        return false;
    }

    public void use_formation(uint designation, int number)
    {
        formations_used.use(new StdPair<uint, uint>(designation, (uint)number));
    }

    public void release_name(int first, int last, bool now)
    {
        if (now)
        {
            names_used.release(new StdPair<uint, uint>((uint)first, (uint)last),
                ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
        }
        else
        {
            names_released.push_back(new StdPair<int, int>(first, last));
            StartReleaseTimer(s_name_timer, group);
        }
    }

    public void release_large_ship_name(uint name, bool now)
    {
        if (now)
        {
            large_ships_used.release(name, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
        }
        else
        {
            large_ships_released.push_back(name);
            StartReleaseTimer(s_large_ship_timer, group);
        }
    }

    public void release_formation(int designation, int number, bool now)
    {
        if (now)
        {
            formations_used.release(new StdPair<uint, uint>((uint)designation, (uint)number),
                ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>());
        }
        else
        {
            formations_released.push_back(new StdPair<int, int>(designation, number));
            StartReleaseTimer(s_formation_timer, group);
        }
    }
}

public static partial class Globals
{
    public static void ReleaseNames(Pub.Controller.TimerExpired timer)
    {
        uint group = timer.data is uint data ? data : 0;

        if (timer.id == s_name_timer)
        {
            FactionNames? names = FindFactionNames(group);
            StdPair<int, int> name = names!.names_released.front();
            names.release_name(name.first, name.second, true);
            names.names_released.pop_front();
        }
        else if (timer.id == s_large_ship_timer)
        {
            FactionNames? names = FindFactionNames(group);
            uint name = names!.large_ships_released.front();
            names.release_large_ship_name(name, true);
            names.large_ships_released.pop_front();
        }
        else if (timer.id == s_formation_timer)
        {
            FactionNames? names = FindFactionNames(group);
            StdPair<int, int> formation = names!.formations_released.front();
            names.release_formation(formation.first, formation.second, true);
            names.formations_released.pop_front();
        }
    }
}

internal static partial class FactionNames_cpp
{
    internal static uint s_name_timer;
    internal static uint s_large_ship_timer;
    internal static uint s_formation_timer;
    internal const float RELEASE_DELAY = 30.0f;
    internal const int FORMATION_NUMBERS = 20;

    internal static bool SearchFree(int count, global::System.Func<int, bool> is_free)
    {
        int start = RandomIndex(count);
        for (int tried = 0; tried < count; tried++)
        {
            if (is_free((start + tried) % count))
            {
                return true;
            }
        }
        return false;
    }

    internal static void StartReleaseTimer(uint timer_id, uint group)
    {
        Pub.Controller.TimerExpired timer = new(timer_id);
        timer.data = group;
        Pub.SetTimer(g_space_support_id, timer, RELEASE_DELAY);
    }
}
