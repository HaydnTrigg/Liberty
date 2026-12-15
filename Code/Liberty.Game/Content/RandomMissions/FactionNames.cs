using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content.RandomMissions;

public class FactionNames
{
    public ReputationGroupId Group;

    public NameRange FemaleNames = new();

    public NameRange MaleNames = new();

    public NameRange LastNames = new();

    public NameRange FormationDesignations = new();

    public NameRange LargeShipNames = new();

    public StringId LargeShipDesignation;

    public StringId ShortName;

    public StringId[] RankDesignations = new StringId[3];

    public StringId[] Texts = new StringId[8];

    public int FirstMiddleRank;

    public int FirstHighRank;

    public CountedSet<StringId> LargeShipsUsed = new();

    public CountedSet<(StringId first, StringId last)> NamesUsed = new();

    public CountedSet<(StringId designation, uint number)> FormationsUsed = new();

    public Queue<(StringId first, StringId last)> NamesReleased = new();

    public Queue<StringId> LargeShipsReleased = new();

    public Queue<(StringId designation, int number)> FormationsReleased = new();

    public FactionNames()
    {
        LargeShipDesignation = StringId.None;
        ShortName = StringId.None;
        FirstMiddleRank = 0;
        FirstHighRank = 0;
        global::System.Array.Clear(RankDesignations);
        global::System.Array.Clear(Texts);
    }

    public bool Read(IniFileReader ini)
    {
        global::System.Action<NameRange> addRange = range =>
        {
            StringId first = (StringId)ini.GetValueInt(0);
            StringId last = ini.IsValueEmpty(1) ? first : (StringId)ini.GetValueInt(1);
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
            LargeShipDesignation = (StringId)ini.GetValueInt(0);
        }
        else if (ini.IsValue("rank_desig"))
        {
            for (int valueIndex = 0; valueIndex < 3; valueIndex++)
            {
                RankDesignations[valueIndex] = (StringId)ini.GetValueInt((uint)valueIndex);
            }
            FirstMiddleRank = ini.GetValueInt(3);
            FirstHighRank = ini.GetValueInt(4);
        }

        return false;
    }

    public StringId GetLargeShipDesignation()
    {
        return LargeShipDesignation;
    }

    public StringId GetShortName()
    {
        return ShortName;
    }

    public StringId GetText(int index)
    {
        return Texts[index];
    }

    public StringId GetRankDesignation(int rank)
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

    public void PickName(out StringId first, out StringId last, Gender gender, bool use)
    {
        (first, last) = PickNames(true, gender, use);
    }

    public StringId PickLastName(Gender gender, bool use)
    {
        return PickNames(false, gender, use).last;
    }

    private (StringId first, StringId last) PickNames(bool withFirst, Gender gender, bool use)
    {
        NameRange firsts = gender == Gender.Male ? MaleNames : FemaleNames;
        int firstCount = firsts.Count;
        int lastCount = LastNames.Count;
        uint pairs = (uint)(firstCount * lastCount);
        StringId firstName = StringId.None;
        StringId lastName = StringId.None;

        global::System.Func<StringId, StringId, bool> isFree = (firstId, lastId) =>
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
                firstName = FormattedStringIds.IdsSpace;
                SearchFree(lastCount, index =>
                {
                    lastName = LastNames.Get((uint)index);
                    return isFree(firstName, lastName);
                });
            }
        }
        else
        {
            firstName = withFirst ? firsts.Get((uint)GameRandom.Index(firstCount)) : FormattedStringIds.IdsSpace;
            lastName = LastNames.Get((uint)GameRandom.Index(lastCount));
        }

        if (use)
        {
            NamesUsed.Use((firstName, lastName));
        }

        return (firstName, lastName);
    }

    public void PickFormation(ref StringId designation, ref int number, bool use)
    {
        int count = FormationDesignations.Count;
        uint pairs = (uint)(FormationNumbers * count);

        if ((uint)FormationsUsed.Count < pairs)
        {
            StringId candidateDesignation = designation;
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

    public void PickLargeShipName(ref StringId name, bool use)
    {
        int count = LargeShipNames.Count;

        if ((uint)LargeShipsUsed.Count < (uint)count)
        {
            int nameIndex = GameRandom.Index(count);
            StringId pick;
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

        StringId randomName = LargeShipNames.Get((uint)GameRandom.Index(count));
        if (use)
        {
            LargeShipsUsed.Use(randomName);
        }
        name = randomName;
    }

    public void UseFormation(StringId designation, int number)
    {
        FormationsUsed.Use((designation, (uint)number));
    }

    public void ReleaseName(StringId first, StringId last, bool now)
    {
        if (now)
        {
            NamesUsed.Release((first, last));
        }
        else
        {
            NamesReleased.Enqueue((first, last));
            StartReleaseTimer(NameTimer, Group);
        }
    }

    public void ReleaseLargeShipName(StringId name, bool now)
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

    public void ReleaseFormation(StringId designation, int number, bool now)
    {
        if (now)
        {
            FormationsUsed.Release((designation, (uint)number));
        }
        else
        {
            FormationsReleased.Enqueue((designation, number));
            StartReleaseTimer(FormationTimer, Group);
        }
    }

    public static void ReleaseNames(TimerExpiredMessage timer)
    {
        if (timer.Id == NameTimer)
        {
            FactionNames names = Require(timer.Group);
            (StringId first, StringId last) = names.NamesReleased.Peek();
            names.ReleaseName(first, last, true);
            names.NamesReleased.Dequeue();
        }
        else if (timer.Id == LargeShipTimer)
        {
            FactionNames names = Require(timer.Group);
            StringId name = names.LargeShipsReleased.Peek();
            names.ReleaseLargeShipName(name, true);
            names.LargeShipsReleased.Dequeue();
        }
        else if (timer.Id == FormationTimer)
        {
            FactionNames names = Require(timer.Group);
            (StringId designation, int number) = names.FormationsReleased.Peek();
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

    internal static void StartReleaseTimer(uint timerId, ReputationGroupId group)
    {
        TimerExpiredMessage timer = new() { Id = timerId, Group = group };
        GameApi.SetTimer(ContentModule.Current._spaceSupportId, timer, ReleaseDelay);
    }

    public static FactionNames? Find(ReputationGroupId group)
    {
        return ContentModule.Current._factionNames.GetValueOrDefault(group);
    }

    public static FactionNames Require(ReputationGroupId group) =>
        Find(group) ?? throw new InvalidOperationException($"The faction {group} has no names.");
}
