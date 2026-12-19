using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Interface;

public static class WireControls
{
    public static void AddScreenLine(in Vector from, in Vector end, uint color, uint edgeColor, float width) =>
        s_screenLines.Add(from, end, color, edgeColor, width);

    public static void Startup()
    {
        s_lines.Initialize();
        s_screenLines.Initialize();
        s_screenLines.Ortho = true;
    }

    public static void Shutdown()
    {
        s_lines.Release();
        s_screenLines.Release();
    }

    public static void Begin()
    {
        s_lines.Begin();
        s_screenLines.Begin();
    }

    public static void Flush()
    {
        s_lines.Flush();
        s_screenLines.Flush();
    }

    public static void ShareSides(ReadOnlySpan<WireStaticControl?> buttons, int count)
    {
        WireStaticControl? previous = null;
        for (int buttonIndex = 0; buttonIndex < count; buttonIndex++)
        {
            WireStaticControl button = Require(buttons[buttonIndex]);
            WireStaticControl? next = buttonIndex + 1 != count ? buttons[buttonIndex + 1] : null;

            bool lit = button.Highlight || button.MouseOver;
            bool over = lit && !(next != null && next.Selected) && !(previous != null && previous.Selected);

            if (next != null && next.Visible && next.Active && !button.Selected && !over)
            {
                if (lit)
                {
                    button.Sides = new FrameSides(Top: previous == null || !previous.Selected, Right: true, Bottom: !next.Selected, Left: true);
                }
                else if (previous != null && (previous.MouseOver || previous.Highlight || previous.Selected))
                {
                    button.Sides = FrameSides.LeftAndRight;
                }
                else
                {
                    button.Sides = FrameSides.All with { Bottom = false };
                }
            }
            else
            {
                button.Sides = FrameSides.All;
            }

            if (previous != null && !previous.Sides.Bottom && button.Sides.Top && !previous.HasColor &&
                button.HasColor)
            {
                previous.Sides.Bottom = true;
                button.Sides.Top = false;
            }
            previous = button;
        }
    }

    internal const float FrameLineWidth = 0.003f;

    public struct LineVertex
    {
        public Vector Position;

        public uint Color;
    }

    public class LineBatch
    {
        public const int MaxVertices = 0xC00;

        public const int MaxIndices = 0x1800;

        public void Begin()
        {
            if (Flushed)
            {
                Flushed = false;
                VertexCount = 0;
                IndexCount = 0;
                _nextVertex = 0;
                Index = 0;
            }
        }

        private RenderPipeline? _pipeline;

        private RenderPipeline Pipeline =>
            _pipeline ?? throw new InvalidOperationException("The line batch is not initialized.");

        [AllowNull]
        private LineVertex[] Vertices { get => field ?? throw new InvalidOperationException("The line batch is not initialized."); set; }

        [AllowNull]
        private ushort[] Indices { get => field ?? throw new InvalidOperationException("The line batch is not initialized."); set; }

        internal int _nextVertex;

        public int Index;

        public int VertexCount;

        public int IndexCount;

        public bool Flushed = true;

        public bool Ortho;

        private static readonly ushort[] s_addQuadIndices = new ushort[] { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };

        public void Add(in Vector from, in Vector end, uint color, uint edgeColor, float width)
        {
            if (IndexCount + 12 >= MaxIndices || VertexCount + 8 >= MaxVertices)
            {
                WireControls.Flush();
                WireControls.Begin();
            }

            foreach (ushort vertexOffset in s_addQuadIndices)
            {
                Indices[Index++] = (ushort)(VertexCount + vertexOffset);
            }
            IndexCount += 12;
            VertexCount += 8;

            float angle = (float)Math.Atan2(end.X - from.X, end.Y - from.Y);
            double across = angle + double.Pi / 2.0;
            float sine = (float)Math.Sin(across);
            float cosine = (float)Math.Cos(across);
            Vector side = new(sine * width, cosine * width, 0.0f);

            Vertices[_nextVertex++] = new LineVertex { Position = from, Color = color };
            Vertices[_nextVertex++] = new LineVertex { Position = new Vector(from.X + side.X, from.Y + side.Y, from.Z), Color = edgeColor };
            Vertices[_nextVertex++] = new LineVertex { Position = end, Color = color };
            Vertices[_nextVertex++] = new LineVertex { Position = new Vector(end.X + side.X, end.Y + side.Y, end.Z), Color = edgeColor };
            Vertices[_nextVertex++] = new LineVertex { Position = from, Color = color };
            Vertices[_nextVertex++] = new LineVertex { Position = new Vector(from.X - side.X, from.Y - side.Y, from.Z), Color = edgeColor };
            Vertices[_nextVertex++] = new LineVertex { Position = end, Color = color };
            Vertices[_nextVertex++] = new LineVertex { Position = new Vector(end.X - side.X, end.Y - side.Y, end.Z), Color = edgeColor };
        }

        public void Initialize()
        {
            Vertices = new LineVertex[MaxVertices];
            Indices = new ushort[MaxIndices];
            VertexCount = 0;
            IndexCount = 0;
            _pipeline ??= RenderHost.Pipeline;
        }

        public void Release()
        {
            Vertices = null;
            Indices = null;
            _pipeline = null;
        }

        public void Flush()
        {
            Flushed = true;
            if (VertexCount == 0)
            {
                return;
            }

            if (!Ortho)
            {
                OpenGl.SetCamera(WindowManager.Camera);
                OpenGl.Disable(GlCapability.Lighting);
                OpenGl.Disable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.CullFace);
                OpenGl.Disable(GlCapability.Texture2D);
                OpenGl.Enable(GlCapability.Blend);
                OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
            }
            else
            {
                OpenGl.Disable(GlCapability.Lighting);
                OpenGl.Disable(GlCapability.Texture2D);
                OpenGl.Disable(GlCapability.CullFace);
                OpenGl.Disable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.Fog);
                RenderHost.Pipeline.States.CullMode = CullMode.None;
                OpenGl.OrthoCamera(WindowManager.Camera);
                RenderHost.Pipeline.States.Ambient = 0xFFFFFFFF;
                OpenGl.Enable(GlCapability.Blend);
                OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
            }

            MaterialStates.VertexColor(ref RenderHost.Pipeline.States);
            {
                using ScopedState<bool> lighting = new(ref RenderHost.Pipeline.States.Lighting, false);
                MaterialStates.Disable(ref RenderHost.Pipeline.Stage(0));
                MaterialStates.Disable(ref RenderHost.Pipeline.Stage(1));

                Pipeline.DrawIndexed<LineVertex>(PrimitiveType.TriangleList,
                    VertexFormat.Xyz | VertexFormat.Diffuse, Vertices, (uint)VertexCount, Indices, (uint)IndexCount);

                RenderHost.Pipeline.States.ColorVertex = false;
            }
            if (Ortho)
            {
                OpenGl.SetCamera(WindowManager.Camera);
            }
        }
    }

    internal static readonly LineBatch s_lines = new();

    internal static readonly LineBatch s_screenLines = new();

    internal static uint PackColor(byte alpha, byte red, byte green, byte blue) => (uint)((((alpha << 8 | red) << 8 | green) << 8) | blue);
}
