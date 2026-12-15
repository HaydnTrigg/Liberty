using System.Collections.Generic;
using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content.Players;

public class ContentPlayerStats
{
    public ContentPlayerStats()
    {
        TotalTimePlayed = 0;
    }

    public void VisitBase(BaseId @base)
    {
        BasesVisited.AddUnique(@base);
    }

    public void VisitHole(ObjectId hole)
    {
        HolesVisited.AddUnique(hole);
    }

    public SortedDictionary<ArchetypeId, int> ShipTypesKilled = new();

    public SortedDictionary<MissionKind, int> RandomMissionsCompleted = new();

    public float TotalTimePlayed;

    public VectorSet<SystemId> SystemsVisited = new();

    public VectorSet<BaseId> BasesVisited = new();

    public VectorSet<ObjectId> HolesVisited = new();

    public void VisitSystem(SystemId system)
    {
        SystemId freeportSeven = SystemId.None;
        GameApi.GetSystemId(ref freeportSeven, "FP7_system");
        if (system != freeportSeven)
        {
            SystemsVisited.AddUnique(system);
        }
    }

    public void Save(TextWriter file)
    {
        foreach ((ArchetypeId type, int count) in ShipTypesKilled)
        {
            file.WriteLine(Invariant($"ship_type_killed = {type}, {count}"));
        }
        foreach ((MissionKind type, int count) in RandomMissionsCompleted)
        {
            file.WriteLine(Invariant($"rm_completed = {(int)type}, {count}"));
        }

        file.WriteLine(Invariant($"total_time_played = {TotalTimePlayed:F6}"));

        foreach (SystemId system in SystemsVisited)
        {
            file.WriteLine(Invariant($"sys_visited = {system}"));
        }
        foreach (BaseId @base in BasesVisited)
        {
            file.WriteLine(Invariant($"base_visited = {@base}"));
        }
        foreach (ObjectId hole in HolesVisited)
        {
            file.WriteLine(Invariant($"holes_visited = {hole}"));
        }
    }

    public void ReadValue(IniFileReader ini)
    {
        if (ini.IsValue("ship_type_killed"))
        {
            int count = ini.GetValueInt(1);
            ArchetypeId type = new ArchetypeId((uint)ini.GetValueInt(0));
            ShipTypesKilled.TryAdd(type, count);
        }
        else if (ini.IsValue("rm_completed"))
        {
            int count = ini.GetValueInt(1);
            MissionKind type = (MissionKind)ini.GetValueInt(0);
            RandomMissionsCompleted.TryAdd(type, count);
        }
        else if (ini.IsValue("total_time_played"))
        {
            TotalTimePlayed = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("sys_visited"))
        {
            SystemsVisited.AddUnique(new SystemId((uint)ini.GetValueInt(0)));
        }
        else if (ini.IsValue("base_visited"))
        {
            BasesVisited.AddUnique(new BaseId((uint)ini.GetValueInt(0)));
        }
        else if (ini.IsValue("holes_visited"))
        {
            HolesVisited.AddUnique(new ObjectId((uint)ini.GetValueInt(0)));
        }
    }

    public static void ReadToughnessScale(IniFileReader ini)
    {
        List<ToughnessPoint> toughnessScale = ContentModule.Current._toughnessScale;
        int worth = 0;
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("PlayerToughnessScale"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("ptough_graph_pt"))
                {
                    int pointRank = ini.GetValueInt(1);
                    uint pointWorth = (uint)ini.GetValueInt(0);
                    if (pointWorth < (uint)worth)
                    {
                        pointWorth = (uint)worth;
                    }
                    worth = (int)pointWorth;
                    int cappedRank = pointRank < MaxRank ? pointRank : MaxRank;
                    toughnessScale.Add(new ToughnessPoint(pointWorth, 1 < cappedRank ? cappedRank : 1));
                }
            }
            break;
        }

        if (!GameApi.SinglePlayer())
        {
            while (worth < MaxWorth)
            {
                worth += 1 < worth / 8 ? worth / 8 : 1;
                toughnessScale.Add(new ToughnessPoint((uint)worth, toughnessScale.Count));
            }
        }
    }

    public static List<ToughnessPoint> CensusToughnessScale()
    {
        return ContentModule.Current._toughnessScale;
    }

    internal const int MaxRank = 40;

    internal const int MaxWorth = 999999999;

    internal const int NoNextRank = 0x7FFFFFFF;

    internal static int GetMoneyNeeded(uint worth, ref float nextWorth, uint rank, int playerRank)
    {
        if (rank < (uint)playerRank)
        {
            nextWorth = 0.0f;
            foreach (ToughnessPoint point in ContentModule.Current._toughnessScale)
            {
                if (point.Rank == playerRank + 1)
                {
                    nextWorth = (float)point.Worth;
                    break;
                }
            }
        }

        if (nextWorth == 0.0f)
        {
            return NoNextRank;
        }
        float needed = nextWorth - (float)worth;
        return FloatToInt(1.0f < needed ? needed : 1.0f);
    }
}
