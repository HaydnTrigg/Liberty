
namespace Liberty.Game.Common
{
    using static Liberty.Game.Common.pubStateGraph_cpp;

    public partial class StateGraphList
    {
        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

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
                    if (CRuntime.StrICmp(state_graphs.graphs![i].name, name) == 0 && state_graphs.graphs[i].escort == (int)type)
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
                    if (CRuntime.StrICmp(state_graphs.graphs![i].name, state_graphs.graphs[index].name) == 0 &&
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

            public static void refresh_state_graph()
            {
                state_graphs.clear();
                load_state_graphs(STATE_GRAPH_FILE);
            }

            public static void load_state_graphs(string? file)
            {
                string content = "";
                if (!ReadDataFile(file, ref content))
                {
                    COMMON_ERROR("Common/Ai/pubStateGraph.cpp", 102, "pub::StateGraph: unable to load state graph definitions");
                    return;
                }

                string text = content;
                int end = text.IndexOf('\0');
                if (end >= 0)
                {
                    text = text.Substring(0, end);
                }
                int used = 0;
                int count = 0;
                int scanned = CFormat.Sscanf(text, "%*s%d%n", out ScanValues values);
                values.Assign(0, ref count);
                values.Assign(1, ref used);
                if (scanned == 1)
                {
                    text = text.Substring(used);
                }
                int behaviors = 0;
                scanned = CFormat.Sscanf(text, "%*s%d%n", out values);
                values.Assign(0, ref behaviors);
                values.Assign(1, ref used);
                if (scanned == 1)
                {
                    text = text.Substring(used);
                }
                if (behaviors != 21)
                {
                    COMMON_ERROR("Common/Ai/pubStateGraph.cpp", 121, "pub::StateGraph: state graph definitions don't sync with current behavior list, " +
                        "need to re-save state_graph.ini");
                    return;
                }

                state_graphs.allocate(count);
                for (int i = 0; i < count; i++)
                {
                    IStateGraph graph = state_graphs.graphs![i];
                    string kind = "";
                    scanned = CFormat.Sscanf(text, "%63s%n", out values);
                    if (values.Has(0))
                    {
                        graph.name = values.String(0);
                    }
                    values.Assign(1, ref used);
                    if (scanned == 1)
                    {
                        text = text.Substring(used);
                    }
                    scanned = CFormat.Sscanf(text, "%255s%n", out values);
                    values.Assign(0, ref kind);
                    values.Assign(1, ref used);
                    if (scanned == 1)
                    {
                        text = text.Substring(used);
                    }
                    graph.escort = kind.IndexOf("ESCORT", global::System.StringComparison.Ordinal) >= 0 ? 1 : 0;
                    for (int from = 0; from < 21; from++)
                    {
                        for (int to = 0; to < 21; to++)
                        {
                            scanned = CFormat.Sscanf(text, "%f%n", out values);
                            values.Assign(0, ref graph.weights[from][to]);
                            values.Assign(1, ref used);
                            if (scanned == 1)
                            {
                                text = text.Substring(used);
                            }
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
