using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed class DrawTrace
{
    public List<string> Lines { get; } = [];

    public void Record(string line) => Lines.Add(line);
}

internal static class Fnv
{
    public const ulong Start = 0xCBF29CE484222325;

    public static ulong Append(ulong hash, ReadOnlySpan<byte> bytes)
    {
        foreach (byte value in bytes)
        {
            hash = (hash ^ value) * 0x100000001B3;
        }
        return hash;
    }
}

public sealed unsafe partial class RenderPipeline
{
    private uint frameNumber;
    private readonly uint traceFrame = GraphicsSettings.TraceFrame;

    public DrawTrace? Trace { get; set; }

    private void TraceFrameEnded()
    {
        frameNumber++;
        if (traceFrame != 0 && frameNumber == traceFrame)
        {
            Log.Notice($"Liberty.Graphics: the draws of frame {frameNumber} follow");
        }
    }

    private bool Tracing => Trace != null || (traceFrame != 0 && frameNumber + 1 == traceFrame);

    private static ulong DataHash(ReadOnlySpan<byte> vertices, ReadOnlySpan<ushort> indices) =>
        Fnv.Append(Fnv.Append(Fnv.Start, vertices), MemoryMarshal.AsBytes(indices));

    private static ulong DataHash(GeometryBuffer? vertices, uint start, uint count, ReadOnlySpan<ushort> indices)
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

    private void TraceDraw(string call, uint type, uint vertexFormat, uint primitives, ulong data)
    {
        bool logged = traceFrame != 0 && frameNumber + 1 == traceFrame;
        if (Trace == null && !logged)
        {
            return;
        }
        string line = $"{call} type {type} fvf 0x{vertexFormat:X} primitives {primitives} vb {selectedVertexBuffer} ib {selectedIndexBuffer}+{selectedBaseVertex} " +
            $"textures {string.Join(',', stageTextures)} states {StateHashes()} data {data:X16}";
        Trace?.Record(line);
        if (logged)
        {
            Log.Notice($"draw: {line} {DescribeStates()}");
        }
    }

    private string StateHashes()
    {
        ulong lightHash = Fnv.Start;
        foreach (KeyValuePair<nuint, LightSlot> light in lights)
        {
            if (light.Value.Enabled)
            {
                lightHash = Fnv.Append(lightHash, MemoryMarshal.AsBytes(new ReadOnlySpan<Light>(ref light.Value.Values)));
            }
        }
        ReadOnlySpan<ulong> parts =
        [
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(renderStates.AsSpan())),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref stageStates[0, 0], stageStates.Length))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Matrix4x4>(ref view))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Matrix4x4>(ref projection))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(worlds.AsSpan(0, worldCount))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(textureTransforms.AsSpan())),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Material>(ref material))),
            Fnv.Append(Fnv.Start, MemoryMarshal.AsBytes(new ReadOnlySpan<Interop.Viewport>(ref viewport))),
            lightHash,
        ];
        StringBuilder text = new();
        foreach (ulong part in parts)
        {
            text.Append(text.Length == 0 ? "" : "/").Append(((uint)(part ^ (part >> 32))).ToString("X8"));
        }
        return text.ToString();
    }

    private string DescribeStates()
    {
        StringBuilder text = new("render");
        foreach (StateDefault state in renderStateDefaults)
        {
            if (renderStates[state.State] != state.Value)
            {
                text.Append($" {state.Key}={renderStates[state.State]:X}");
            }
        }
        for (uint stage = 0; stage < StageCount; stage++)
        {
            text.Append($" | stage {stage}:");
            foreach (StateDefault state in StateTables.StageStates(stage))
            {
                if (stageStates[stage, state.State] != state.Value)
                {
                    text.Append($" {state.Key}={stageStates[stage, state.State]:X}");
                }
            }
        }
        return text.ToString();
    }

    public void CopyStateFrom(RenderPipeline other)
    {
        other.pipelineStates.CopyTo(pipelineStates, 0);
        other.renderStates.CopyTo(renderStates, 0);
        Array.Copy(other.stageStates, stageStates, stageStates.Length);
        view = other.view;
        projection = other.projection;
        other.worlds.CopyTo(worlds, 0);
        worldCount = other.worldCount;
        other.textureTransforms.CopyTo(textureTransforms, 0);
        material = other.material;
        viewport = other.viewport;
        lights.Clear();
        lightIndexUsed.Clear();
        lightIndexUsed.AddRange(other.lightIndexUsed);
        foreach (KeyValuePair<nuint, LightSlot> light in other.lights)
        {
            lights[light.Key] = new LightSlot { Index = light.Value.Index, Enabled = light.Value.Enabled, Values = light.Value.Values };
        }
        InvalidateDrawState();
    }

    private static void CensusTextureLevel(uint id, Texture texture, int face, int level, byte* data, int size)
    {
        if (GraphicsSettings.TextureCensus)
        {
            ulong hash = Fnv.Append(Fnv.Start, new ReadOnlySpan<byte>(data, size));
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} face {face} level {level} {hash:X16}");
        }
    }

    private static void CensusDdsFile(uint id, Texture texture, ReadOnlySpan<byte> file)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS #{id} {texture.Format} {texture.Width}x{texture.Height} file {Fnv.Append(Fnv.Start, file):X16}");
        }
    }

    private static void CensusTextureName(uint id, string? name)
    {
        if (GraphicsSettings.TextureCensus)
        {
            Log.Notice($"TEXTURE CENSUS NAME #{id} {name}");
        }
    }
}
