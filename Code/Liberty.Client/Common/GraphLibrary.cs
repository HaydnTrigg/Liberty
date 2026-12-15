using System;
using System.Collections.Generic;

namespace Liberty.Client.Common;

public static class GraphLibrary
{
    public static Graph? Find(string? nickname)
    {
        LibraryGraph? graph = FindGraph(nickname);
        if (graph != null)
        {
            graph.AddRef();
        }
        else
        {
            GameLog.Warning($"GraphLibrary: failed to find '{nickname}'");
        }

        return graph;
    }

    public static void Load(string file)
    {
        Graph.Point[] points = new Graph.Point[MaxPoints];

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            ReportError(file, "Error: unable to open IGraph file");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("IGraph"))
            {
                continue;
            }

            string nickname = "";
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    nickname = ini.GetValueText() ?? "";
                    continue;
                }

                if (!ini.IsValue("type"))
                {
                    continue;
                }

                Graph.ElementType type = ParseElementType(ini.GetValueText());
                if (type == Graph.ElementType.None)
                {
                    ReportError(ini.GetValueText(), "Error: invalid IGraph type");
                    continue;
                }

                int count = 0;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("point"))
                    {
                        if (count == MaxPoints)
                        {
                            GameLog.Warning($"GraphLibrary: '{nickname}' has more than {MaxPoints} points");
                            continue;
                        }

                        points[count].Input = ini.GetValueFloat(0);
                        if (type == Graph.ElementType.Float)
                        {
                            points[count].Value = ini.GetValueFloat(1);
                        }
                        else
                        {
                            points[count].Packed = unchecked((uint)(long)ini.GetValueNumber(1));
                        }

                        count++;
                    }
                    else
                    {
                        ReportError(ini.GetLine(), "Error: unknown IGraph parameter");
                    }
                }

                if (count == 0)
                {
                    ReportError(nickname, "Error: IGraph without points");
                    continue;
                }

                LibraryGraph? graph = CreateGraph(nickname);
                if (graph != null)
                {
                    Graph.CurveData curve = new Graph.CurveData();
                    curve.Type = type;
                    curve.Count = (uint)count;
                    curve.Points = points;
                    graph.SetCurve(curve);
                }
                else
                {
                    ReportError(nickname, "Error: unable to create IGraph object (duplicate?)");
                }
            }
        }
    }

    public static void Shutdown()
    {
        while (s_graphs.Count != 0)
        {
            s_graphs[0].Release();
        }
    }

    public static void WriteCensus(CensusWriter census)
    {
        census.Section("client.graph");
        int index = 0;
        foreach (LibraryGraph graph in s_graphs)
        {
            using CensusScope scope = new(census, $"graph[{index++}]");
            census.Text("nickname", graph.Nickname);
            census.Integer("type", (long)graph.Curve.Type);
            census.Flag("range.clamp", graph.InputRange.Clamp);
            census.Real("range.low", graph.InputRange.Low);
            census.Real("range.high", graph.InputRange.High);
            census.Integer("point.count", graph.Curve.Count);
            for (uint pointIndex = 0; pointIndex < graph.Curve.Count; pointIndex++)
            {
                ref readonly Graph.Point point = ref graph.Curve.RequiredPoints[pointIndex];
                using CensusScope element = new(census, $"point[{pointIndex}]");
                census.Real("t", point.Input);
                if (graph.Curve.Type == Graph.ElementType.Float)
                {
                    census.Real("value", point.Value);
                }
                else
                {
                    census.Hex("value", point.Packed);
                }
            }
        }
        using CensusScope countScope = new(census, "graph");
        census.Integer("count", index);
    }

    internal const int MaxPoints = 1024;

    public class LibraryGraph : Graph
    {
        public LibraryGraph()
        {
            InputRange = new Graph.Range(false, 0.0f, 0.0f);
            Curve.Type = Graph.ElementType.None;
            Curve.Count = 0;
            Curve.Points = null;
        }

        protected virtual void Destruct()
        {
            FreePoints();
        }

        public void Delete() => Destruct();

        public override string GetName()
        {
            return Nickname;
        }

        public override void AddRef()
        {
            ++ReferenceCount;
        }

        public bool Init(string nickname)
        {
            if (ReferenceCount == 0 && Curve.Points == null)
            {
                Nickname = nickname;
                AddRef();
                return true;
            }

            return false;
        }

        public void FreePoints()
        {
            if (Curve.Points != null)
            {
                Curve.Points = null;
            }
        }

        public void Allocate(uint count)
        {
            if (Curve.Points == null || count != Curve.Count)
            {
                global::System.Array.Resize(ref Curve.Points, (int)count);
                Curve.Count = count;
            }
        }

        public string Nickname = "";
        public Graph.CurveData Curve = new();

        public Graph.Range InputRange;

        public int ReferenceCount = 0;

        public override void Release()
        {
            if (--ReferenceCount != 0)
            {
                return;
            }

            int index = s_graphs.FindIndex(graph => ReferenceEquals(graph, this));
            if (index >= 0)
            {
                s_graphs.RemoveAt(index);
                Delete();
            }
        }

        public override void SetCurve(Graph.CurveData curve)
        {
            Curve.Type = curve.Type;

            bool same = curve.Points == Curve.Points && curve.Count <= Curve.Count;
            if (curve.Count != Curve.Count)
            {
                if (curve.Count > 0)
                {
                    Allocate(curve.Count);
                }
                else
                {
                    FreePoints();
                }
            }

            if (!same)
            {
                global::System.MemoryExtensions.AsSpan(curve.Points, 0, (int)curve.Count).CopyTo(Curve.Points);
            }

            InputRange.Low = InputRange.High = Curve.RequiredPoints[0].Input;
            for (uint pointIndex = 1; pointIndex < Curve.Count; pointIndex++)
            {
                float input = Curve.RequiredPoints[pointIndex].Input;
                InputRange.Low = input < InputRange.Low ? input : InputRange.Low;
                InputRange.High = InputRange.High < input ? input : InputRange.High;
            }
        }

        public float Locate(float input, Graph.Range? sourceRange, ref int lowerIndex, ref int upperIndex)
        {
            float position;
            if (sourceRange != null)
            {
                position = sourceRange.Normalize(sourceRange.Wrap(input)) * (InputRange.High - InputRange.Low) + InputRange.Low;
            }
            else
            {
                position = InputRange.Wrap(input);
            }

            int lower = 0;
            int upper = (int)Curve.Count - 1;
            if (position <= Curve.RequiredPoints[0].Input)
            {
                upper = 0;
            }
            else if (position >= Curve.RequiredPoints[upper].Input)
            {
                lower = upper;
            }
            else
            {
                while (upper - lower > 1)
                {
                    int middle = (lower + upper) / 2;
                    if (position < Curve.RequiredPoints[middle].Input)
                    {
                        upper = middle;
                    }
                    else
                    {
                        lower = middle;
                    }
                }
            }

            lowerIndex = lower;
            upperIndex = upper;
            return position;
        }

        public override float GetValue(float input, Graph.Range? sourceRange)
        {
            int lowerIndex = 0;
            int upperIndex = 0;
            float position = Locate(input, sourceRange, ref lowerIndex, ref upperIndex);
            ref readonly Graph.Point lower = ref Curve.RequiredPoints[lowerIndex];
            ref readonly Graph.Point upper = ref Curve.RequiredPoints[upperIndex];

            float span = upper.Input - lower.Input;
            float lowerShare = span > 0.0f ? (upper.Input - position) / span : 1.0f;
            return (1.0f - lowerShare) * upper.Value + lower.Value * lowerShare;
        }

        public override uint GetPacked(float input, Graph.Range? sourceRange)
        {
            int lowerIndex = 0;
            int upperIndex = 0;
            float position = Locate(input, sourceRange, ref lowerIndex, ref upperIndex);
            ref readonly Graph.Point lower = ref Curve.RequiredPoints[lowerIndex];
            ref readonly Graph.Point upper = ref Curve.RequiredPoints[upperIndex];

            float span = upper.Input - lower.Input;
            float upperShare = span > 0.0f ? (position - lower.Input) / span : 1.0f;
            float lowerShare = 1.0f - upperShare;

            uint lowerColor = lower.Packed;
            uint upperColor = upper.Packed;
            uint red = (uint)FloatToInt(((lowerColor >> 16) & 0xFF) * lowerShare + ((upperColor >> 16) & 0xFF) * upperShare);
            uint alpha = (uint)FloatToInt((lowerColor >> 24) * lowerShare + (upperColor >> 24) * upperShare);
            uint green = (uint)FloatToInt(((lowerColor >> 8) & 0xFF) * lowerShare + ((upperColor >> 8) & 0xFF) * upperShare);
            uint blue = (uint)FloatToInt((lowerColor & 0xFF) * lowerShare + (upperColor & 0xFF) * upperShare);
            return ((alpha & 0xFF) << 24) | ((red & 0xFF) << 16) | ((green & 0xFF) << 8) | (blue & 0xFF);
        }
    }

    internal static List<LibraryGraph> s_graphs = [];

    internal static void ReportError(string? text, string? caption)
    {
        global::Liberty.Platform.Interop.User32.MessageBoxW(0, text, caption, 0);
    }

    internal static Graph.ElementType ParseElementType(string? value)
    {
        if (string.Equals(value, "FLOAT", StringComparison.OrdinalIgnoreCase))
        {
            return Graph.ElementType.Float;
        }

        if (string.Equals(value, "COLOR", StringComparison.OrdinalIgnoreCase))
        {
            return Graph.ElementType.Color;
        }

        if (string.Equals(value, "INTEGER", StringComparison.OrdinalIgnoreCase))
        {
            return Graph.ElementType.Integer;
        }

        return Graph.ElementType.None;
    }

    internal static LibraryGraph? FindGraph(string? nickname)
    {
        foreach (LibraryGraph graph in s_graphs)
        {
            if (string.Equals(graph.GetName(), nickname, StringComparison.OrdinalIgnoreCase))
            {
                return graph;
            }
        }

        return null;
    }

    internal static LibraryGraph? CreateGraph(string nickname)
    {
        if (FindGraph(nickname) != null)
        {
            return null;
        }

        LibraryGraph graph = new();
        s_graphs.Add(graph);
        if (graph.Init(nickname))
        {
            return graph;
        }

        s_graphs.RemoveAt(s_graphs.Count - 1);
        graph.Delete();
        return null;
    }
}
