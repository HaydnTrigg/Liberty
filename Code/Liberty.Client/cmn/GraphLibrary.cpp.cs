
namespace Liberty.Client;
using static Liberty.Client.GraphLibrary_cpp;

public static partial class Globals
{
    public static IGraph? GraphLib_Find(string? nickname)
    {
        GraphData? graph = FindGraph(nickname);
        if (graph != null)
        {
            graph.AddRef();
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: GraphLib - failed to find '%s'\n", "Lancer/cmn/GraphLibrary.cpp", 329, nickname);
        }

        return graph;
    }

    public static int GraphLib_Load(string? file)
    {
        IGraph.Point[] points = new IGraph.Point[MAX_GRAPH_POINTS];
        int loaded = 0;

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            Error(file, "Error: unable to open IGraph file");
            return loaded;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("IGraph"))
            {
                continue;
            }

            string nickname = "";
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    nickname = Text.Fit(ini.get_value_ptr() ?? "", 127);
                    continue;
                }

                if (!ini.is_value("type"))
                {
                    continue;
                }

                IGraph.ElemType type = GetElemType(ini.get_value_ptr());
                if (type == 0)
                {
                    Error(ini.get_value_ptr(), "Error: invalid IGraph::ElemType");
                    continue;
                }

                int count = 0;
                while (ini.read_value())
                {
                    if (ini.is_value("point"))
                    {
                        if (count == MAX_GRAPH_POINTS)
                        {
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: GraphLib - '%s' has more than %d points\n", "Lancer/cmn/GraphLibrary.cpp", 385, nickname, MAX_GRAPH_POINTS);
                            continue;
                        }

                        points[count].t = ini.get_value_float(0);
                        if (type == IGraph.ElemType.FLOAT)
                        {
                            points[count].value = ini.get_value_float(1);
                        }
                        else
                        {
                            points[count].packed = (uint)CRuntime.LegacyFtol(ini.value_num(1));
                        }

                        count++;
                    }
                    else
                    {
                        Error(ini.get_line_ptr(), "Error: unknown IGraph parameter");
                    }
                }

                if (count == 0)
                {
                    Error(nickname, "Error: IGraph without points");
                    continue;
                }

                GraphData? graph = CreateGraph(nickname);
                if (graph != null)
                {
                    IGraph.Desc desc = new IGraph.Desc();
                    desc.type = type;
                    desc.count = (uint)count;
                    desc.points = points;
                    graph.set_desc(desc);
                    loaded++;
                }
                else
                {
                    Error(nickname, "Error: unable to create IGraph object (duplicate?)");
                }
            }
        }

        return loaded;
    }

    public static void GraphLib_Shutdown()
    {
        while (!graphs.empty())
        {
            graphs.front().Release();
        }

        graphs.clear();
    }

    public static void CensusGraphs(CensusWriter census)
    {
        census.section("client.graph");
        int index = 0;
        foreach (GraphData graph in graphs)
        {
            using CensusScope scope = new(census, "graph[%d]", index++);
            census.text("nickname", graph.name);
            census.integer("type", (long)graph.desc.type);
            census.flag("range.clamp", graph.range.clamp);
            census.real("range.low", graph.range.low);
            census.real("range.high", graph.range.high);
            census.integer("point.count", graph.desc.count);
            for (uint i = 0; i < graph.desc.count; i++)
            {
                ref readonly IGraph.Point point = ref graph.desc.points![i];
                using CensusScope element = new(census, "point[%u]", i);
                census.real("t", point.t);
                if (graph.desc.type == IGraph.ElemType.FLOAT)
                {
                    census.real("value", point.value);
                }
                else
                {
                    census.hex("value", point.packed);
                }
            }
        }
        using CensusScope scope1 = new(census, "graph");
        census.integer("count", index);
    }
}

internal static partial class GraphLibrary_cpp
{
    internal const int MAX_GRAPH_POINTS = 1024;

    public partial class GraphData : IGraph
    {
        public GraphData()
        {
            range = new IGraph.Range(false, 0.0f, 0.0f);
            desc.type = (IGraph.ElemType)0;
            desc.count = 0;
            desc.points = null;
        }

        protected virtual void Destruct()
        {
            free_points();
        }

        public void Delete() => Destruct();

        public override string? get_name()
        {
            return name;
        }

        public override IGraph.ElemType get_type()
        {
            return desc.type;
        }

        public override uint get_count()
        {
            return desc.count;
        }

        public override IGraph.Range? get_range()
        {
            return range;
        }

        public override IGraph.Desc get_desc()
        {
            return desc.Clone();
        }

        public override int AddRef()
        {
            return ++refs;
        }

        public bool init(string? nickname)
        {
            if (refs == 0 && desc.points == null)
            {
                name = nickname;
                AddRef();
                return true;
            }

            return false;
        }

        public void free_points()
        {
            if (desc.points != null)
            {
                desc.points = null;
            }
        }

        public void allocate(uint count)
        {
            if (desc.points == null || count != desc.count)
            {
                global::System.Array.Resize(ref desc.points, (int)count);
                desc.count = count;
            }
        }

        public string name = "";
        public IGraph.Desc desc = new();
        public IGraph.Range range;
        public int refs = 0;
    }

    internal static StdList<GraphData> graphs = new(() => new GraphData());

    internal static void Error(string? text, string? caption)
    {
        global::Liberty.Platform.Interop.User32.MessageBoxW(0, text!, caption!, 0);
    }

    internal static IGraph.ElemType GetElemType(string? value)
    {
        if (CRuntime.StrICmp(value, "FLOAT") == 0)
        {
            return IGraph.ElemType.FLOAT;
        }

        if (CRuntime.StrICmp(value, "COLOR") == 0)
        {
            return IGraph.ElemType.COLOR;
        }

        if (CRuntime.StrICmp(value, "INTEGER") == 0)
        {
            return IGraph.ElemType.INTEGER;
        }

        return (IGraph.ElemType)0;
    }

    internal static GraphData? FindGraph(string? nickname)
    {
        foreach (GraphData graph in graphs)
        {
            if (CRuntime.StrICmp(graph.get_name(), nickname) == 0)
            {
                return graph;
            }
        }

        return null;
    }

    internal static GraphData? CreateGraph(string? nickname)
    {
        if (FindGraph(nickname) != null)
        {
            return null;
        }

        GraphData graph = graphs.emplace_back();
        if (graph.init(nickname))
        {
            return graph;
        }

        graphs.pop_back();
        graph.Delete();
        return null;
    }

    public partial class GraphData
    {
        public override int Release()
        {
            if (--refs != 0)
            {
                return refs;
            }

            for (StdList<GraphData>.Iterator i = graphs.begin(); i != graphs.end(); ++i)
            {
                if (ReferenceEquals(this, i.Value))
                {
                    graphs.erase(i);
                    Delete();
                    break;
                }
            }

            return 0;
        }

        public override void set_desc(IGraph.Desc d)
        {
            desc.type = d.type;

            bool same = d.points == desc.points && d.count <= desc.count;
            if (d.count != desc.count)
            {
                if (d.count > 0)
                {
                    allocate(d.count);
                }
                else
                {
                    free_points();
                }
            }

            if (!same)
            {
                global::System.MemoryExtensions.AsSpan(d.points, 0, (int)d.count).CopyTo(desc.points);
            }

            range.low = range.high = desc.points![0].t;
            for (uint i = 1; i < desc.count; i++)
            {
                float t = desc.points[i].t;
                range.low = t < range.low ? t : range.low;
                range.high = range.high < t ? t : range.high;
            }
        }

        public float find(float t, IGraph.Range? r, ref int p0, ref int p1)
        {
            float x;
            if (r != null)
            {
                x = r.normalize(r.wrap(t)) * (range.high - range.low) + range.low;
            }
            else
            {
                x = range.wrap(t);
            }

            int i0 = 0;
            int i1 = (int)desc.count - 1;
            if (x <= desc.points![0].t)
            {
                i1 = 0;
            }
            else if (x >= desc.points[i1].t)
            {
                i0 = i1;
            }
            else
            {
                while (i1 - i0 > 1)
                {
                    int i = (i0 + i1) / 2;
                    if (x < desc.points[i].t)
                    {
                        i1 = i;
                    }
                    else
                    {
                        i0 = i;
                    }
                }
            }

            p0 = i0;
            p1 = i1;
            return x;
        }

        public override float get_value(float t, IGraph.Range? r)
        {
            int i0 = 0;
            int i1 = 0;
            float x = find(t, r, ref i0, ref i1);
            ref readonly IGraph.Point p0 = ref desc.points![i0];
            ref readonly IGraph.Point p1 = ref desc.points[i1];

            float d = p1.t - p0.t;
            float f = d > 0.0f ? (p1.t - x) / d : 1.0f;
            return (1.0f - f) * p1.value + p0.value * f;
        }

        public override uint get_packed(float t, IGraph.Range? r)
        {
            int i0 = 0;
            int i1 = 0;
            float x = find(t, r, ref i0, ref i1);
            ref readonly IGraph.Point p0 = ref desc.points![i0];
            ref readonly IGraph.Point p1 = ref desc.points[i1];

            float d = p1.t - p0.t;
            float f = d > 0.0f ? (x - p0.t) / d : 1.0f;
            float g = 1.0f - f;

            uint c0 = p0.packed;
            uint c1 = p1.packed;
            uint red = (uint)FloatToInt(((c0 >> 16) & 0xFF) * g + ((c1 >> 16) & 0xFF) * f);
            uint alpha = (uint)FloatToInt((c0 >> 24) * g + (c1 >> 24) * f);
            uint green = (uint)FloatToInt(((c0 >> 8) & 0xFF) * g + ((c1 >> 8) & 0xFF) * f);
            uint blue = (uint)FloatToInt((c0 & 0xFF) * g + (c1 & 0xFF) * f);
            return ((alpha & 0xFF) << 24) | ((red & 0xFF) << 16) | ((green & 0xFF) << 8) | (blue & 0xFF);
        }
    }
}
