using System;

namespace Liberty.Game.Common
{
    using static Liberty.Game.Common.pubStateGraph_cpp;

    public partial class StateGraphList
    {
        public void clear()
        {
            graphs = null;
            count = 0;
        }

        public void allocate(int n)
        {
            count = n;
            graphs = Arrays.New<IStateGraph>(n);
        }

        public int count = 0;
        public IStateGraph[]? graphs;
    }

    internal static partial class pubStateGraph_cpp
    {
        internal static StateGraphList state_graphs = new();
    }
}

namespace Liberty.Game.Server
{
    using static Liberty.Game.Common.pubStateGraph_cpp;

    public static partial class Pub
    {
        public static partial class StateGraph
        {
            public static int get_state_graph(string? name, Pub.StateGraph.Type type)
            {
                for (int i = 0; i < state_graphs.count; i++)
                {
                    if (string.Equals(state_graphs.graphs![i].name, name, StringComparison.OrdinalIgnoreCase) && state_graphs.graphs[i].escort == (int)type)
                    {
                        return state_graphs.graphs[i].id;
                    }
                }
                return -1;
            }

            public static int get_state_graph(int index, Pub.StateGraph.Type type)
            {
                for (int i = 0; i < state_graphs.count; i++)
                {
                    if (string.Equals(state_graphs.graphs![i].name, state_graphs.graphs[index].name, StringComparison.OrdinalIgnoreCase) &&
                        state_graphs.graphs[i].escort == (int)type)
                    {
                        return state_graphs.graphs[i].id;
                    }
                }
                return -1;
            }

            public static IStateGraph? get_state_graph_internal(int id)
            {
                for (int i = 0; i < state_graphs.count; i++)
                {
                    if (state_graphs.graphs![i].id == id)
                    {
                        return state_graphs.graphs[i];
                    }
                }
                return null;
            }

            public static void load_state_graphs(string? file)
            {
                string content = "";
                if (!ReadDataFile(file, ref content))
                {
                    COMMON_ERROR("Common/Ai/pubStateGraph.cpp", 102, "pub::StateGraph: unable to load state graph definitions");
                    return;
                }

                int end = content.IndexOf('\0');
                string[] words = (end < 0 ? content : content[..end]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                int next = 0;
                string Word() => next < words.Length ? words[next++] : "";

                Word();
                int count = LeadingNumber.Integer(Word());
                Word();
                int behaviors = LeadingNumber.Integer(Word());
                if (behaviors != 21)
                {
                    COMMON_ERROR("Common/Ai/pubStateGraph.cpp", 121, "pub::StateGraph: state graph definitions don't sync with current behavior list, need to re-save state_graph.ini");
                    return;
                }

                state_graphs.allocate(count);
                for (int i = 0; i < count; i++)
                {
                    IStateGraph graph = state_graphs.graphs![i];
                    graph.name = Word();
                    graph.escort = Word().Contains("ESCORT", StringComparison.Ordinal) ? 1 : 0;
                    for (int from = 0; from < 21; from++)
                    {
                        for (int to = 0; to < 21; to++)
                        {
                            graph.weights[from][to] = (float)LeadingNumber.Real(Word());
                        }
                    }
                    graph.id = i;
                }
            }

            public static void free_state_graphs()
            {
                state_graphs.clear();
            }
        }
    }
}
