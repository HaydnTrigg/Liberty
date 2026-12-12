using System;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server;

public static class StateGraphs
{
    public static readonly string? StateGraphFile = "AI\\state_graph.db";

    public enum GraphType
    {
    }

    public static int GetStateGraph(string? name, StateGraphs.GraphType type)
    {
        for (int graphIndex = 0; graphIndex < StateGraphList.s_loaded.Count; graphIndex++)
        {
            if (string.Equals(StateGraphList.s_loaded.Graphs![graphIndex].Name, name, StringComparison.OrdinalIgnoreCase) && StateGraphList.s_loaded.Graphs[graphIndex].Escort == (int)type)
            {
                return StateGraphList.s_loaded.Graphs[graphIndex].Id;
            }
        }
        return -1;
    }

    public static int GetStateGraph(int index, StateGraphs.GraphType type)
    {
        for (int graphIndex = 0; graphIndex < StateGraphList.s_loaded.Count; graphIndex++)
        {
            if (string.Equals(StateGraphList.s_loaded.Graphs![graphIndex].Name, StateGraphList.s_loaded.Graphs[index].Name, StringComparison.OrdinalIgnoreCase) &&
                StateGraphList.s_loaded.Graphs[graphIndex].Escort == (int)type)
            {
                return StateGraphList.s_loaded.Graphs[graphIndex].Id;
            }
        }
        return -1;
    }

    public static BehaviorStateGraph? FindStateGraph(int id)
    {
        for (int graphIndex = 0; graphIndex < StateGraphList.s_loaded.Count; graphIndex++)
        {
            if (StateGraphList.s_loaded.Graphs![graphIndex].Id == id)
            {
                return StateGraphList.s_loaded.Graphs[graphIndex];
            }
        }
        return null;
    }

    public static void LoadStateGraphs(string? file)
    {
        string content = "";
        if (!DataFiles.Read(file, ref content))
        {
            GameLog.Error("StateGraphs: unable to load state graph definitions");
            return;
        }

        int terminator = content.IndexOf('\0');
        string[] words = (terminator < 0 ? content : content[..terminator]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int wordIndex = 0;
        string NextWord() => wordIndex < words.Length ? words[wordIndex++] : "";

        NextWord();
        int graphCount = LeadingNumber.Integer(NextWord());
        NextWord();
        int behaviorCount = LeadingNumber.Integer(NextWord());
        if (behaviorCount != 21)
        {
            GameLog.Error("StateGraphs: state graph definitions don't sync with current behavior list, need to re-save state_graph.ini");
            return;
        }

        StateGraphList.s_loaded.Allocate(graphCount);
        for (int graphIndex = 0; graphIndex < graphCount; graphIndex++)
        {
            BehaviorStateGraph graph = StateGraphList.s_loaded.Graphs![graphIndex];
            graph.Name = NextWord();
            graph.Escort = NextWord().Contains("ESCORT", StringComparison.Ordinal) ? 1 : 0;
            for (int currentBehavior = 0; currentBehavior < 21; currentBehavior++)
            {
                for (int nextBehavior = 0; nextBehavior < 21; nextBehavior++)
                {
                    graph.Weights[currentBehavior][nextBehavior] = (float)LeadingNumber.Real(NextWord());
                }
            }
            graph.Id = graphIndex;
        }
    }

    public static void FreeStateGraphs()
    {
        StateGraphList.s_loaded.Clear();
    }
}
