using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content.RandomMissions;

public class FactionNames
{
    public uint Group;

    public NameRange FemaleNames = new();

    public NameRange MaleNames = new();

    public NameRange LastNames = new();

    public NameRange FormationDesignations = new();

    public NameRange LargeShipNames = new();

    public uint LargeShipDesignation;

    public uint ShortName;

    public uint[] RankDesignations = new uint[3];

    public uint[] Texts = new uint[8];

    public int FirstMiddleRank;

    public int FirstHighRank;

    public CountedSet<uint> LargeShipsUsed = new();

    public CountedSet<(uint first, uint last)> NamesUsed = new();

    public CountedSet<(uint designation, uint number)> FormationsUsed = new();

    public Queue<(int first, int last)> NamesReleased = new();

    public Queue<uint> LargeShipsReleased = new();

    public Queue<(int designation, int number)> FormationsReleased = new();

    public FactionNames()
    {
        LargeShipDesignation = 0;
        ShortName = 0;
        FirstMiddleRank = 0;
        FirstHighRank = 0;
        global::System.Array.Clear(RankDesignations);
        global::System.Array.Clear(Texts);
    }

    public bool Read(IniFileReader ini)
    {
        global::System.Action<NameRange> addRange = range =>
        {
            uint first = (uint)ini.GetValueInt(0);
            int last = ini.IsValueEmpty(1) ? (int)first : ini.GetValueInt(1);
            range.Add(first, last);
        };

        if (ini.IsValue("affiliation"))
        {
            Reputations.GetReputationGroup(ref Group, ini.GetValueString());
            Reputations.GetShortGroupName(Group, ref ShortName);
        }
        else if (ini.IsValue("firstname"))
        {
        }
        else if (ini.IsValue("firstname_male"))
        {
            addRange(MaleNames);
            return true;
        }
        else if (ini.IsValue("firstname_female"))
        {
            addRange(FemaleNames);
            return true;
        }
        else if (ini.IsValue("lastname"))
        {
            addRange(LastNames);
            return true;
        }
        else if (ini.IsValue("formation_desig"))
        {
            addRange(FormationDesignations);
            return true;
        }
        else if (ini.IsValue("large_ship_names"))
        {
            addRange(LargeShipNames);
            return true;
        }
        else if (ini.IsValue("large_ship_desig"))
        {
            LargeShipDesignation = (uint)ini.GetValueInt(0);
        }
        else if (ini.IsValue("rank_desig"))
        {
            for (int valueIndex = 0; valueIndex < 3; valueIndex++)
            {
                RankDesignations[valueIndex] = (uint)ini.GetValueInt((uint)valueIndex);
            }
            FirstMiddleRank = ini.GetValueInt(3);
            FirstHighRank = ini.GetValueInt(4);
        }

        return false;
    }

    public uint GetLargeShipDesignation()
    {
        return LargeShipDesignation;
    }

    public uint GetShortName()
    {
        return ShortName;
    }

    public uint GetText(int index)
    {
        return Texts[index];
    }

    public uint GetRankDesignation(int rank)
    {
        if (rank < FirstMiddleRank)
        {
            return RankDesignations[0];
        }
        if (rank < FirstHighRank)
        {
            return RankDesignations[1];
        }
        return RankDesignations[2];
    }

    public void PickName(out uint first, out uint last, int gender, bool use)
    {
        (first, last) = PickNames(true, gender, use);
    }

    public uint PickLastName(int gender, bool use)
    {
        return PickNames(false, gender, use).last;
    }

    private (uint first, uint last) PickNames(bool withFirst, int gender, bool use)
    {
        NameRange firsts = gender == 1 ? MaleNames : FemaleNames;
        int firstCount = firsts.Count;
        int lastCount = LastNames.Count;
        uint pairs = (uint)(firstCount * lastCount);
        uint firstName = 0;
        uint lastName = 0;

        global::System.Func<uint, uint, bool> isFree = (firstId, lastId) =>
        {
            return !NamesUsed.Contains((firstId, lastId));
        };

        if ((uint)NamesUsed.Count < pairs)
        {
            if (withFirst)
            {
                int start = GameRandom.Index(firstCount);
                for (int firstIndex = 0; firstIndex < firstCount; firstIndex++)
                {
                    firstName = firsts.Get((uint)((start + firstIndex) % firstCount));
                    if (SearchFree(lastCount, index =>
                    {
                        lastName = LastNames.Get((uint)index);
                        return isFree(firstName, lastName);
                    }))
                    {
                        break;
                    }
                }
            }
            else
            {
                firstName = 1;
                SearchFree(lastCount, index =>
                {
                    lastName = LastNames.Get((uint)index);
                    return isFree(firstName, lastName);
                });
            }
        }
        else
        {
            firstName = withFirst ? firsts.Get((uint)GameRandom.Index(firstCount)) : 1;
            lastName = LastNames.Get((uint)GameRandom.Index(lastCount));
        }

        if (use)
        {
            NamesUsed.Use((firstName, lastName));
        }

        return (firstName, lastName);
    }

    public void PickFormation(ref uint designation, ref int number, bool use)
    {
        int count = FormationDesignations.Count;
        uint pairs = (uint)(FormationNumbers * count);

        if ((uint)FormationsUsed.Count < pairs)
        {
            uint candidateDesignation = designation;
            int candidateNumber = number;

            int start = GameRandom.Index(count);
            int designationIndex = 0;
            for (; designationIndex < count; designationIndex++)
            {
                candidateDesignation = FormationDesignations.Get((uint)((start + designationIndex) % count));
                if (SearchFree(FormationNumbers, index =>
                {
                    candidateNumber = index;
                    return !FormationsUsed.Contains((candidateDesignation, (uint)candidateNumber));
                }))
                {
                    break;
                }
            }
            designation = candidateDesignation;
            number = candidateNumber;

            if (use)
            {
                FormationsUsed.Use((designation, (uint)number));
            }
            return;
        }

        designation = FormationDesignations.Get((uint)GameRandom.Index(count));
        number = GameRandom.Index(FormationNumbers);
        if (use)
        {
            UseFormation(designation, number);
        }
    }

    public void PickLargeShipName(ref uint name, bool use)
    {
        int count = LargeShipNames.Count;

        if ((uint)LargeShipsUsed.Count < (uint)count)
        {
            int nameIndex = GameRandom.Index(count);
            uint pick;
            do
            {
                pick = LargeShipNames.Get((uint)(nameIndex % count));
                nameIndex++;
            } while (LargeShipsUsed.Contains(pick));

            if (use)
            {
                LargeShipsUsed.Use(pick);
            }
            name = pick;
            return;
        }

        uint randomName = LargeShipNames.Get((uint)GameRandom.Index(count));
        if (use)
        {
            LargeShipsUsed.Use(randomName);
        }
        name = randomName;
    }

    public void UseFormation(uint designation, int number)
    {
        FormationsUsed.Use((designation, (uint)number));
    }

    public void ReleaseName(int first, int last, bool now)
    {
        if (now)
        {
            NamesUsed.Release(((uint)first, (uint)last));
        }
        else
        {
            NamesReleased.Enqueue((first, last));
            StartReleaseTimer(NameTimer, Group);
        }
    }

    public void ReleaseLargeShipName(uint name, bool now)
    {
        if (now)
        {
            LargeShipsUsed.Release(name);
        }
        else
        {
            LargeShipsReleased.Enqueue(name);
            StartReleaseTimer(LargeShipTimer, Group);
        }
    }

    public void ReleaseFormation(int designation, int number, bool now)
    {
        if (now)
        {
            FormationsUsed.Release(((uint)designation, (uint)number));
        }
        else
        {
            FormationsReleased.Enqueue((designation, number));
            StartReleaseTimer(FormationTimer, Group);
        }
    }

    public static void ReleaseNames(Controllers.TimerExpired timer)
    {
        uint group = timer.Data is uint data ? data : 0;

        if (timer.Id == NameTimer)
        {
            FactionNames? names = Find(group);
            (int first, int last) = names!.NamesReleased.Peek();
            names.ReleaseName(first, last, true);
            names.NamesReleased.Dequeue();
        }
        else if (timer.Id == LargeShipTimer)
        {
            FactionNames? names = Find(group);
            uint name = names!.LargeShipsReleased.Peek();
            names.ReleaseLargeShipName(name, true);
            names.LargeShipsReleased.Dequeue();
        }
        else if (timer.Id == FormationTimer)
        {
            FactionNames? names = Find(group);
            (int designation, int number) = names!.FormationsReleased.Peek();
            names.ReleaseFormation(designation, number, true);
            names.FormationsReleased.Dequeue();
        }
    }

    internal const uint NameTimer = 2;

    internal const uint LargeShipTimer = 3;

    internal const uint FormationTimer = 4;

    internal const float ReleaseDelay = 30.0f;

    internal const int FormationNumbers = 20;

    internal static bool SearchFree(int count, global::System.Func<int, bool> isFree)
    {
        int start = GameRandom.Index(count);
        for (int tried = 0; tried < count; tried++)
        {
            if (isFree((start + tried) % count))
            {
                return true;
            }
        }
        return false;
    }

    internal static void StartReleaseTimer(uint timerId, uint group)
    {
        Controllers.TimerExpired timer = new(timerId);
        timer.Data = group;
        GameApi.SetTimer(ContentModule.Current._spaceSupportId, timer, ReleaseDelay);
    }

    public static FactionNames? Find(uint group)
    {
        return ContentModule.Current._factionNames.GetValueOrDefault(group);
    }
}
