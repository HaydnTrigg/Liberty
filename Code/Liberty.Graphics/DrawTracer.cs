using System;
using System.Linq;
using System.Runtime.InteropServices;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

internal sealed class DrawTracer
{
    private readonly uint _traceFrame = GraphicsSettings.TraceFrame;
    private uint _frameNumber;

    public DrawTrace? Trace { get; set; }

    private bool Logged => _traceFrame != 0 && _frameNumber + 1 == _traceFrame;

    public bool Tracing => Trace != null || Logged;

    public void FrameEnded()
    {
        _frameNumber++;
        if (_traceFrame != 0 && _frameNumber == _traceFrame)
        {
            Log.Notice($"Liberty.Graphics: the draws of frame {_frameNumber} follow");
        }
    }

    public static ulong DataHash(ReadOnlySpan<byte> vertices, ReadOnlySpan<ushort> indices) =>
        Fnv.Append(Fnv.Append(Fnv.Start, vertices), MemoryMarshal.AsBytes(indices));

    public static ulong DataHash(GeometryBuffer? vertices, uint start, uint count, ReadOnlySpan<ushort> indices)
    {
        ulong hash = Fnv.Start;
        int total = indices.IsEmpty ? (int)count : indices.Length;
        for (int position = 0; position < total; position++)
        {
            uint vertex = start + (indices.IsEmpty ? (uint)position : indices[position]);
            hash = Fnv.Append(hash, vertices != null ? vertices.CopiedVertex(vertex) : default);
        }
        return Fnv.Append(hash, MemoryMarshal.AsBytes(indices));
    }

    public void Draw(string call, PrimitiveType type, VertexFormat vertexFormat, uint primitives, string buffers, FixedFunctionState state, ulong dataHash)
    {
        string line = $"{call} type {(uint)type} fvf 0x{(uint)vertexFormat:X} primitives {primitives} {buffers} " +
            $"textures {string.Join(',', Enumerable.Range(0, RenderPipeline.StageCount).Select(stage => state.StageTexture(stage).Id))} states {state.Hashes()} data {dataHash:X16}";
        Trace?.Record(line);
        if (Logged)
        {
            Log.Notice($"draw: {line} {state.Describe()}");
        }
    }

    public static void TextureLevel(uint id, Texture texture, int face, int level, ReadOnlySpan<byte> pixels, int size)
    {
        if (GraphicsSettings.TextureCensus)
        {
            ulong hash = Fnv.Append(Fnv.Start, pixels[..size]);
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} face {face} level {level} {hash:X16}");
        }
    }

    public static void DdsFile(uint id, Texture texture, ReadOnlySpan<byte> file)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} file {Fnv.Append(Fnv.Start, file):X16}");
        }
    }

    public static void TextureName(uint id, string? name)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS NAME #{id} {name}");
        }
    }
}
