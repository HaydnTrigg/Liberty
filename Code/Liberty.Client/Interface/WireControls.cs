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
            WireStaticControl button = buttons[buttonIndex]!;
            WireStaticControl? next = buttonIndex + 1 != count ? buttons[buttonIndex + 1] : null;

            bool lit = button.Highlight || button.MouseOver;
            bool over = lit && !(next != null && next.Selected) && !(previous != null && previous.Selected);

            if (next != null && next.Visible && next.Active && !button.Selected && !over)
            {
                if (lit)
                {
                    button.Sides = Right | Left;
                    if (previous == null || !previous.Selected)
                    {
                        button.Sides = Top | Right | Left;
                    }
                    if (!next.Selected)
                    {
                        button.Sides |= Bottom;
                    }
                }
                else if (previous != null && (previous.MouseOver || previous.Highlight || previous.Selected))
                {
                    button.Sides = Right | Left;
                }
                else
                {
                    button.Sides = Top | Right | Left;
                }
            }
            else
            {
                button.Sides = AllSides;
            }

            if (previous != null && previous.HasSide(Bottom) == 0 && button.HasSide(Top) != 0 && !previous.HasColor &&
                button.HasColor)
            {
                previous.Sides |= Bottom;
                button.Sides &= ~Top;
            }
            previous = button;
        }
    }

    public const int Top = 1;

    public const int Right = 2;

    public const int Bottom = 4;

    public const int Left = 8;

    public const int AllSides = 15;

    internal const double HalfPi = 1.57079632675;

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

        public global::Liberty.Graphics.RenderPipeline? VertexBuffer;

        public global::Liberty.Graphics.RenderPipeline? IndexBuffer;

        public global::Liberty.Graphics.RenderPipeline? Draw;

        internal LineVertex[]? _vertices;

        public ushort[]? Indices;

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
                Indices![Index++] = (ushort)(VertexCount + vertexOffset);
            }
            IndexCount += 12;
            VertexCount += 8;

            float angle = (float)global::System.Math.Atan2(end.X - from.X, end.Y - from.Y);
            float sine = (float)global::System.Math.Sin(angle + HalfPi);
            float cosine = (float)global::System.Math.Cos(angle + HalfPi);
            Vector side = new(sine * width, cosine * width, 0.0f);

            _vertices![_nextVertex++] = new LineVertex { Position = from, Color = color };
            _vertices[_nextVertex++] = new LineVertex { Position = new Vector(from.X + side.X, from.Y + side.Y, from.Z), Color = edgeColor };
            _vertices[_nextVertex++] = new LineVertex { Position = end, Color = color };
            _vertices[_nextVertex++] = new LineVertex { Position = new Vector(end.X + side.X, end.Y + side.Y, end.Z), Color = edgeColor };
            _vertices[_nextVertex++] = new LineVertex { Position = from, Color = color };
            _vertices[_nextVertex++] = new LineVertex { Position = new Vector(from.X - side.X, from.Y - side.Y, from.Z), Color = edgeColor };
            _vertices[_nextVertex++] = new LineVertex { Position = end, Color = color };
            _vertices[_nextVertex++] = new LineVertex { Position = new Vector(end.X - side.X, end.Y - side.Y, end.Z), Color = edgeColor };
        }

        public void Initialize()
        {
            _vertices = new LineVertex[MaxVertices];
            Indices = new ushort[MaxIndices];
            VertexCount = 0;
            IndexCount = 0;
            if (VertexBuffer == null)
            {
                VertexBuffer = RenderHost.Pipeline;
            }
            if (IndexBuffer == null)
            {
                IndexBuffer = RenderHost.Pipeline;
            }
            if (Draw == null)
            {
                Draw = RenderHost.Pipeline;
            }
        }

        public void Release()
        {
            _vertices = null;
            Indices = null;
            if (VertexBuffer != null)
            {
                VertexBuffer = null;
            }
            if (IndexBuffer != null)
            {
                IndexBuffer = null;
            }
            if (Draw != null)
            {
                Draw = null;
            }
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
                OpenGl.Disable(OpenGl.Lighting);
                OpenGl.Disable(OpenGl.DepthTest);
                OpenGl.Disable(OpenGl.CullFace);
                OpenGl.Disable(OpenGl.Texture2D);
                OpenGl.Enable(OpenGl.Blend);
                OpenGl.BlendFunction(OpenGl.SourceAlpha, OpenGl.OneMinusSourceAlpha);
            }
            else
            {
                OpenGl.Disable(OpenGl.Lighting);
                OpenGl.Disable(OpenGl.Texture2D);
                OpenGl.Disable(OpenGl.CullFace);
                OpenGl.Disable(OpenGl.DepthTest);
                OpenGl.Disable(OpenGl.Fog);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode,
                    global::Liberty.Graphics.D3D8Values.CullNone);
                OpenGl.OrthoCamera(WindowManager.Camera);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
                OpenGl.Enable(OpenGl.Blend);
                OpenGl.BlendFunction(OpenGl.SourceAlpha, OpenGl.OneMinusSourceAlpha);
            }

            global::Liberty.Graphics.VertexBufferDescription vertexDescription = new();
            vertexDescription.Flags = global::Liberty.Graphics.VertexDescriptionFlags.ArrayOfStructures;
            vertexDescription.Positions = vertexDescription.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(_vertices!, 0) };
            vertexDescription.Positions = vertexDescription.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            vertexDescription.Positions = vertexDescription.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            vertexDescription.Colors = vertexDescription.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(_vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            vertexDescription.Colors = vertexDescription.Colors with { Size = sizeof(uint) };
            vertexDescription.Colors = vertexDescription.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            vertexDescription.Format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            vertexDescription.VertexCount = VertexCount;

            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);
            {
                using ScopedRenderState lighting = new(RenderHost.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);

                uint firstVertex = 0;
                uint firstIndex = 0;
                if (VertexBuffer!.CopyVertices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstVertex, vertexDescription, 0,
                        (uint)VertexCount) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    IndexBuffer!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstIndex, Indices,
                        (uint)IndexCount) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    VertexBuffer.SelectVertexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId) ==
                        global::Liberty.Graphics.GraphicsResult.Ok &&
                    IndexBuffer.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, firstVertex) ==
                        global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    Draw!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, firstIndex, (uint)IndexCount);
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
