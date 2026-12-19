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

    public void Draw(string call, PrimitiveType type, VertexFormat vertexFormat, uint primitives, string buffers, FixedFunctionState state)
    {
        string line = $"{call} type {(uint)type} fvf 0x{(uint)vertexFormat:X} primitives {primitives} {buffers} " +
            $"textures {string.Join(',', Enumerable.Range(0, RenderPipeline.StageCount).Select(stage => state.StageTexture(stage).Id))}";
        Trace?.Record(line);
        if (Logged)
        {
            Log.Notice($"draw: {line} {state.Describe()}");
        }
    }
}
