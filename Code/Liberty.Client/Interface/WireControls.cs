using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public static class WireControls
{
    public static void AddScreenLine(in Vector from, in Vector end, uint color, uint edgeColor, float width)
    {
        s_screenLines.Add(from, end, color, edgeColor, width);
    }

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

    public static void ShareSides(global::System.ReadOnlySpan<WireStaticControl?> buttons, int count)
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

        private global::Liberty.Graphics.RenderPipeline? _pipeline;

        private global::Liberty.Graphics.RenderPipeline Pipeline =>
            _pipeline ?? throw new InvalidOperationException("The line batch is not initialized.");

        [AllowNull]
        private LineVertex[] Vertices { get => field ?? throw new InvalidOperationException("The line batch is not initialized."); set; }


        [AllowNull]
        private ushort[] Indices { get => field ?? throw new InvalidOperationException("The line batch is not initialized."); set; }

        internal int _nextVertex;

        public int Index;

        public int VertexCount = 0;

        public int IndexCount = 0;

        public bool Flushed = true;

        public bool Ortho = false;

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

            float angle = (float)global::System.Math.Atan2(end.X - from.X, end.Y - from.Y);
            double across = angle + double.Pi / 2.0;
            float sine = (float)global::System.Math.Sin(across);
            float cosine = (float)global::System.Math.Cos(across);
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
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
            }
            else
            {
                OpenGl.Disable(GlCapability.Lighting);
                OpenGl.Disable(GlCapability.Texture2D);
                OpenGl.Disable(GlCapability.CullFace);
                OpenGl.Disable(GlCapability.DepthTest);
                OpenGl.Disable(GlCapability.Fog);
                RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.None);
                OpenGl.OrthoCamera(WindowManager.Camera);
                RenderHost.Pipeline.SetAmbient(0xFFFFFFFF);
                OpenGl.Enable(GlCapability.Blend);
                OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.IsArrayOfStructures = true;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(Vertices, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(Vertices, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            vertexDescription.Format = global::Liberty.Platform.VertexFormat.Xyz | global::Liberty.Platform.VertexFormat.Diffuse;
            vertexDescription.VertexCount = VertexCount;

            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
            {
                using global::Liberty.Graphics.ScopedRenderState lighting = global::Liberty.Graphics.ScopedRenderState.SetLighting(RenderHost.Pipeline, false);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);

                uint firstVertex = 0;
                uint firstIndex = 0;
                if (Pipeline.CopyVertices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstVertex, vertexDescription, 0,
                        (uint)VertexCount) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    Pipeline.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstIndex, Indices,
                        (uint)IndexCount) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    Pipeline.SelectVertexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId) ==
                        global::Liberty.Graphics.GraphicsResult.Ok &&
                    Pipeline.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, firstVertex) ==
                        global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    Pipeline.DrawSelected(global::Liberty.Files.PrimitiveType.TriangleList, firstIndex, (uint)IndexCount);
                }

                RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
            }
            if (Ortho)
            {
                OpenGl.SetCamera(WindowManager.Camera);
            }
        }
    }

    internal static LineBatch s_lines = new();

    internal static LineBatch s_screenLines = new();

    internal static uint PackColor(byte alpha, byte red, byte green, byte blue)
    {
        return (uint)((((alpha << 8 | red) << 8 | green) << 8) | blue);
    }
}
