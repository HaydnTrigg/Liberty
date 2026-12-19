using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Client.Images;
using Liberty.Engine.Cameras;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Common;

public static class QuadCache
{
    public class BatchList
    {
        public QuadCache.Batch GetBatch(QuadImage image, QuadBlend blend, bool search)
        {
            Image.CopyFrom(image);
            if (Current != null && (Current.Texture != Image.Texture || Current.Blend != blend))
            {
                Current = null;
                if (search)
                {
                    foreach (var batch in Active)
                    {
                        if (batch.Texture == Image.Texture && batch.Blend == blend)
                        {
                            Current = batch;
                            break;
                        }
                    }
                }
            }
            if (Current == null)
            {
                if (Spare.Count == 0)
                {
                    Current = new QuadCache.Batch();
                }
                else
                {
                    Current = Spare[^1];
                    Spare.RemoveAt(Spare.Count - 1);
                }
                Active.Add(Current);
                Current.Init(Image.Texture, blend);
            }
            return Current;
        }

        public void Draw()
        {
            foreach (var batch in Active)
            {
                if (batch.VertexCount() != 0)
                {
                    batch.Render(RenderHost.Pipeline);
                }
                Spare.Add(batch);
            }
            Active.Clear();
            Current = null;
        }

        public readonly List<QuadCache.Batch> Spare = [];
        public readonly List<QuadCache.Batch> Active = [];
        public QuadCache.Batch? Current;
        public QuadCache.Batch RequiredCurrent => Current ?? throw new InvalidOperationException("No batch is current in the quad group.");
        public readonly QuadImage Image = new();
    }

    public static void SetGroup(QuadGroup group)
    {
        if (s_currentGroup != group)
        {
            s_currentGroup = group;
            s_currentList = null;
        }
    }

    public static void Clear()
    {
        s_lists.Clear();
        s_currentGroup = NoGroup;
        s_currentList = null;
    }

    public static QuadCache.Batch GetBatch(QuadImage image, QuadBlend blend, bool search) => GetList().GetBatch(image, blend, search);

    public static void AddBillboard(IRenderCamera camera, in Vector position, uint color, float size, float angle)
    {
        float screenX = 0.0f, screenY = 0.0f, halfWidth = 0.0f, halfHeight = 0.0f, rhw = 0.0f;
        if (!Project(camera, position, size, ref screenX, ref screenY, ref halfWidth, ref halfHeight, ref rhw))
        {
            return;
        }

        QuadCache.BatchList list = GetList();
        ViewPane pane = camera.Pane;
        float depth = 1.0f - camera.ZNear * rhw;

        if (!(MathF.Abs(angle) > 0.00001f))
        {
            QuadRect uv = list.Image.Uv;
            QuadRect rect = default;
            rect.X0 = (float)(screenX - halfWidth + 0.5);
            rect.X1 = (float)(screenX + halfWidth + 0.5);
            rect.Y0 = (float)(screenY - halfHeight + 0.5);
            rect.Y1 = (float)(screenY + halfHeight + 0.5);

            if (!Clip(ref rect.X0, ref rect.X1, ref uv.X0, ref uv.X1, (float)pane.Left, (float)pane.Right, halfWidth + halfWidth) ||
                !Clip(ref rect.Y0, ref rect.Y1, ref uv.Y0, ref uv.Y1, (float)pane.Top, (float)pane.Bottom, halfHeight + halfHeight))
            {
                return;
            }

            Quad quad = list.RequiredCurrent.AddQuad();
            quad.Rect = rect;
            quad.Z = depth;
            quad.Rhw = rhw;
            quad.Uv = uv;
            quad.Color = color;
        }
        else
        {
            float cosine = MathF.Cos(angle);
            float sine = MathF.Sin(angle);
            float widthCos = cosine * halfWidth;
            float widthSin = halfWidth * sine;
            float heightCos = cosine * halfHeight;
            float heightSin = sine * halfHeight;

            Span<float> cornerX = stackalloc float[4];
            Span<float> cornerY = stackalloc float[4];
            cornerX[0] = screenX - widthCos - heightSin;
            cornerY[0] = widthSin + screenY - heightCos;
            cornerX[1] = screenX - widthCos + heightSin;
            cornerY[1] = heightCos + widthSin + screenY;
            cornerX[2] = heightSin + widthCos + screenX;
            cornerY[2] = screenY - widthSin + heightCos;
            cornerX[3] = widthCos + screenX - heightSin;
            cornerY[3] = screenY - widthSin - heightCos;

            for (int corner = 0; corner < 4; corner++)
            {
                if (cornerX[corner] < pane.Left || cornerX[corner] >= pane.Right || cornerY[corner] < pane.Top || cornerY[corner] >= pane.Bottom)
                {
                    return;
                }
            }

            ref QuadRect uv = ref list.Image.Uv;
            Span<QuadCache.Vertex> vertices = list.RequiredCurrent.AddVertices(4);
            vertices[0].Set(cornerX[0], cornerY[0], depth, rhw, color, uv.X0, uv.Y0);
            vertices[1].Set(cornerX[1], cornerY[1], depth, rhw, color, uv.X0, uv.Y1);
            vertices[2].Set(cornerX[2], cornerY[2], depth, rhw, color, uv.X1, uv.Y1);
            vertices[3].Set(cornerX[3], cornerY[3], depth, rhw, color, uv.X1, uv.Y0);
        }
    }

    public static void AddFlare(IRenderCamera? view, in Vector position, ReadOnlySpan<float> firstColor, ReadOnlySpan<float> secondColor, float firstSize, float secondSize)
    {
        IRenderCamera camera = Require(view);
        Vector viewPoint = camera.InverseTransform.RotateTranslate(position);
        viewPoint.Z = (float)(viewPoint.Z - viewPoint.Z * 0.001);
        if (viewPoint.Z - camera.ZNear >= 0.0f)
        {
            return;
        }

        float rhw = -1.0f / viewPoint.Z;
        float pixelsPerUnitX = camera.HorizontalProjectionConstant * camera.ZNear;
        float pixelsPerUnitY = camera.VerticalProjectionConstant * camera.ZNear;

        float firstHalfWidth = pixelsPerUnitX * rhw * firstSize;
        float firstHalfHeight = MathF.Abs(pixelsPerUnitY * rhw * firstSize);
        float secondHalfWidth = pixelsPerUnitX * rhw * secondSize;
        float secondHalfHeight = MathF.Abs(pixelsPerUnitY * rhw * secondSize);
        if (firstHalfWidth < 1.0f && secondHalfWidth < 1.0f)
        {
            return;
        }

        ViewPane pane = camera.Pane;
        float width = (float)(pane.Right - pane.Left);
        float height = (float)(pane.Bottom - pane.Top);
        float screenX = width * 0.5f + viewPoint.X * pixelsPerUnitX * rhw + pane.Left;
        float screenY = height * 0.5f + viewPoint.Y * pixelsPerUnitY * rhw + pane.Top;
        float depth = 1.0f - camera.ZNear * rhw;

        QuadCache.BatchList list = GetList();
        if (firstHalfWidth > 1.0f)
        {
            AddFlareQuad(list, pane, firstColor, screenX, screenY, depth, rhw, firstHalfWidth, firstHalfHeight);
        }
        if (secondHalfWidth > 1.0f)
        {
            AddFlareQuad(list, pane, secondColor, screenX, screenY, depth, rhw, secondHalfWidth, secondHalfHeight);
        }
    }

    public static void Flush(RenderPipeline pipeline, QuadGroup group)
    {
        using ScopedState<bool> clipping = new(ref pipeline.States.Clipping, false);
        using ScopedState<uint> ambient = new(ref pipeline.States.Ambient, 0xFFFFFFFF);
        using ScopedState<CullMode> cullModeState = new(ref pipeline.States.CullMode, CullMode.None);
        Set2DStates(pipeline);

        if (group == CurrentGroupKey)
        {
            GetList().Draw();
        }
        else
        {
            if (s_lists.TryGetValue(group, out QuadCache.BatchList? list))
            {
                list.Draw();
            }
        }

        Reset2DStates(pipeline);
        SetGroup(NoGroup);
    }

    public static bool Clip(ref float low, ref float high, ref float textureLow, ref float textureHigh, float min, float max, float size)
    {
        if (high < min || low >= max)
        {
            return false;
        }

        float range = textureHigh - textureLow;
        float overshoot = min - low;
        if (overshoot > 0.0f)
        {
            low = low + overshoot;
            textureLow = textureLow + range * (overshoot / size);
        }

        overshoot = max - high;
        if (overshoot < 0.0f)
        {
            high = high + overshoot;
            textureHigh = textureHigh + range * (overshoot / size);
        }
        return true;
    }

    public static void DrawImage(PipelineTexture texture, uint color, BigImageRectangle rect, Span<BigImageUv> tileUvs)
    {
        RenderPipeline pipeline = RenderHost.Pipeline;

        OpenGl.PushProjection();
        OpenGl.OrthoScreen();

        using ScopedState<bool> clipping = new(ref pipeline.States.Clipping, false);
        using ScopedState<uint> ambient = new(ref pipeline.States.Ambient, 0xFFFFFFFF);
        using ScopedState<CullMode> cullModeState = new(ref pipeline.States.CullMode, CullMode.None);
        Set2DStates(pipeline);

        TextureFilter magnificationFilter = pipeline.Stage(0).MagnificationFilter;
        TextureFilter minificationFilter = pipeline.Stage(0).MinificationFilter;
        pipeline.Stage(0).MagnificationFilter = TextureFilter.Point;
        pipeline.Stage(0).MinificationFilter = TextureFilter.Point;

        using ScopedState<CompareFunction> depthFunctionState = new(ref pipeline.States.ZFunction, CompareFunction.Always);
        using ScopedState<bool> depthWriteState = new(ref pipeline.States.ZWriteEnable, false);

        SetGroup(new QuadGroup("image"));

        QuadImage image = new();
        image.Texture = texture;
        image.Uv.X0 = tileUvs[0].U;
        image.Uv.Y0 = tileUvs[3].V;
        image.Uv.Y1 = tileUvs[0].V;
        image.Uv.X1 = tileUvs[3].U;
        QuadCache.Batch batch = GetBatch(image, QuadBlend.Alpha, false);

        QuadRect screenRect = new QuadRect { X0 = rect.Left, Y0 = rect.Bottom, X1 = rect.Right, Y1 = rect.Top };
        if (Clip(ref screenRect.X0, ref screenRect.X1, ref image.Uv.X0, ref image.Uv.X1, 0.0f, (float)(DisplayManager.ScreenWidth - 1), screenRect.X1 - screenRect.X0) &&
            Clip(ref screenRect.Y0, ref screenRect.Y1, ref image.Uv.Y0, ref image.Uv.Y1, 0.0f, (float)(DisplayManager.ScreenHeight - 1), screenRect.Y1 - screenRect.Y0))
        {
            batch.AddQuad(screenRect, image.Uv, color);
            Flush(pipeline, CurrentGroupKey);
        }

        Reset2DStates(pipeline);
        pipeline.Stage(0).MagnificationFilter = magnificationFilter;
        pipeline.Stage(0).MinificationFilter = minificationFilter;
        OpenGl.PopProjection();
    }

    internal const VertexFormat VertexFormat = VertexFormat.XyzRhw | VertexFormat.Diffuse | VertexFormat.Specular | VertexFormat.Texture1;
    internal static readonly Dictionary<QuadGroup, QuadCache.BatchList> s_lists = [];
    internal static QuadGroup s_currentGroup = QuadCache.NoGroup;
    internal static QuadCache.BatchList? s_currentList;

    internal static QuadCache.BatchList GetList()
    {
        if (s_currentList == null)
        {
            if (!s_lists.TryGetValue(s_currentGroup, out s_currentList))
            {
                s_currentList = new QuadCache.BatchList();
                s_lists.Add(s_currentGroup, s_currentList);
                s_currentList.GetBatch(QuadCache.DefaultImage, QuadBlend.None, true);
            }
        }
        return s_currentList;
    }

    internal static bool Project(IRenderCamera camera, in Vector position, float radius, ref float screenX, ref float screenY, ref float halfWidth, ref float halfHeight, ref float rhw)
    {
        Vector viewPoint = camera.InverseTransform.RotateTranslate(position);
        if (viewPoint.Z - camera.ZNear >= 0.0f)
        {
            return false;
        }

        float inverseDepth = -1.0f / viewPoint.Z;
        rhw = inverseDepth;

        float pixelsPerUnitX = camera.HorizontalProjectionConstant * camera.ZNear;
        float pixelsPerUnitY = camera.VerticalProjectionConstant * camera.ZNear;

        float projectedHalfWidth = pixelsPerUnitX * inverseDepth * radius * 0.5f;
        halfWidth = projectedHalfWidth;
        halfHeight = MathF.Abs(pixelsPerUnitY * inverseDepth * radius * 0.5f);
        if (projectedHalfWidth < 1.0f)
        {
            return false;
        }

        ViewPane pane = camera.Pane;
        float height = (float)(pane.Bottom - pane.Top);
        float width = (float)(pane.Right - pane.Left);
        screenX = width * 0.5f + viewPoint.X * pixelsPerUnitX * inverseDepth + pane.Left;
        screenY = viewPoint.Y * pixelsPerUnitY * inverseDepth + pane.Top + height * 0.5f;
        return true;
    }

    internal static void AddFlareQuad(QuadCache.BatchList list, in ViewPane pane, ReadOnlySpan<float> color, float screenX, float screenY, float depth, float rhw, float halfWidth, float halfHeight)
    {
        uint red = (uint)FloatToInt(color[0] * 255.0f);
        uint green = (uint)FloatToInt(color[1] * 255.0f);
        uint blue = (uint)FloatToInt(color[2] * 255.0f);
        if (red + green + blue <= 1)
        {
            return;
        }

        QuadRect rect = default;
        rect.X0 = screenX - halfWidth;
        rect.X1 = screenX + halfWidth;
        rect.Y0 = screenY - halfHeight;
        rect.Y1 = screenY + halfHeight;
        QuadRect uv = list.Image.Uv;

        if (QuadCache.Clip(ref rect.X0, ref rect.X1, ref uv.X0, ref uv.X1, (float)pane.Left, (float)pane.Right, halfWidth + halfWidth) &&
            QuadCache.Clip(ref rect.Y0, ref rect.Y1, ref uv.Y0, ref uv.Y1, (float)pane.Top, (float)pane.Bottom, halfHeight + halfHeight))
        {
            Quad quad = list.RequiredCurrent.AddQuad();
            quad.Rect = rect;
            quad.Z = depth;
            quad.Rhw = rhw;
            quad.Uv = uv;
            quad.Color = (0xffu << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff);
        }
    }

    internal static void Set2DStates(RenderPipeline pipeline)
    {
        MaterialStates.Unlit(ref pipeline.States, false);
        MaterialStates.VertexColor(ref pipeline.States);
        pipeline.Stage(0).TextureCoordinateIndex = 0;
        MaterialStates.Modulate(ref pipeline.Stage(0));
        MaterialStates.Disable(ref pipeline.Stage(1));
        pipeline.Stage(0).TextureTransformFlags = TextureTransformFlags.Disable;
        pipeline.Stage(0).AddressU = TextureAddress.Clamp;
        pipeline.Stage(0).AddressV = TextureAddress.Clamp;
    }

    internal static void Reset2DStates(RenderPipeline pipeline)
    {
        pipeline.States.ColorVertex = false;
        pipeline.Stage(0).AddressU = TextureAddress.Wrap;
        pipeline.Stage(0).AddressV = TextureAddress.Wrap;
    }

    public class Batch
    {
        public void Render(RenderPipeline pipeline)
        {
            pipeline.SetTexture(0, Texture);
            switch (Blend)
            {
                case QuadBlend.Additive:
                    pipeline.States.SourceBlend = BlendFactor.One;
                    pipeline.States.DestinationBlend = BlendFactor.One;
                    break;
                case QuadBlend.Alpha:
                    pipeline.States.SourceBlend = BlendFactor.SourceAlpha;
                    pipeline.States.DestinationBlend = BlendFactor.InverseSourceAlpha;
                    break;
            }
            pipeline.States.AlphaBlendEnable = Blend != QuadBlend.None;

            int count = VertexCount();
            if (_drawn.Length < count)
            {
                _drawn = new QuadCache.Vertex[count];
            }
            Span<QuadCache.Vertex> vertices = _drawn;
            foreach (var quad in Quads)
            {
                vertices[0].Set(quad.Rect.X0, quad.Rect.Y0, quad.Z, quad.Rhw, quad.Color, quad.Uv.X0, quad.Uv.Y0);
                vertices[1].Set(quad.Rect.X0, quad.Rect.Y1, quad.Z, quad.Rhw, quad.Color, quad.Uv.X0, quad.Uv.Y1);
                vertices[2].Set(quad.Rect.X1, quad.Rect.Y1, quad.Z, quad.Rhw, quad.Color, quad.Uv.X1, quad.Uv.Y1);
                vertices[3].Set(quad.Rect.X1, quad.Rect.Y0, quad.Z, quad.Rhw, quad.Color, quad.Uv.X1, quad.Uv.Y0);
                vertices = vertices.Slice(4);
            }
            CollectionsMarshal.AsSpan(Vertices).CopyTo(vertices);
            int indexCount = count / 4 * 6;
            pipeline.DrawIndexed<QuadCache.Vertex>(PrimitiveType.TriangleList, VertexFormat, _drawn, (uint)count, QuadIndices(indexCount),
                (uint)indexCount);

            pipeline.States.AlphaBlendEnable = false;
        }

        public void Reset()
        {
            Quads.Clear();
            Vertices.Clear();
        }

        public void Init(PipelineTexture texture, QuadBlend blend)
        {
            this.Texture = texture;
            this.Blend = blend;
            Reset();
        }

        private QuadCache.Vertex[] _drawn = [];

        private static ushort[] s_quadIndices = [];

        private static ushort[] QuadIndices(int indexCount)
        {
            if (s_quadIndices.Length < indexCount)
            {
                s_quadIndices = new ushort[indexCount];
                for (int quad = 0; quad < indexCount / 6; quad++)
                {
                    ushort first = (ushort)(quad * 4);
                    int at = quad * 6;
                    s_quadIndices[at] = first;
                    s_quadIndices[at + 1] = (ushort)(first + 1);
                    s_quadIndices[at + 2] = (ushort)(first + 2);
                    s_quadIndices[at + 3] = first;
                    s_quadIndices[at + 4] = (ushort)(first + 2);
                    s_quadIndices[at + 5] = (ushort)(first + 3);
                }
            }
            return s_quadIndices;
        }

        public int VertexCount() => Vertices.Count + Quads.Count * 4;

        public Quad AddQuad()
        {
            Quad quad = new();
            Quads.Add(quad);
            return quad;
        }

        public void AddQuad(in QuadRect rect, in QuadRect uv, uint color)
        {
            Quad quad = AddQuad();
            quad.Rect = rect;
            quad.Z = 1.0f;
            quad.Rhw = 1.0f;
            quad.Uv = uv;
            quad.Color = color;
        }

        public Span<QuadCache.Vertex> AddVertices(int count)
        {
            int first = Vertices.Count;
            CollectionsMarshal.SetCount(Vertices, first + count);
            Span<QuadCache.Vertex> added = CollectionsMarshal.AsSpan(Vertices).Slice(first, count);
            added.Clear();
            return added;
        }

        public readonly List<Quad> Quads = [];
        public readonly List<QuadCache.Vertex> Vertices = [];
        public PipelineTexture Texture = PipelineTexture.None;
        public QuadBlend Blend;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Vertex
    {
        public void Set(float x, float y, float z, float rhw, uint diffuse, float u, float v)
        {
            this.X = x;
            this.Y = y;
            this.Z = z;
            this.Rhw = rhw;
            this.Diffuse = diffuse;
            Specular = 0;
            this.U = u;
            this.V = v;
        }

        public float X;
        public float Y;
        public float Z;
        public float Rhw;
        public uint Diffuse;
        public uint Specular;
        public float U;
        public float V;
    }
    public static readonly QuadGroup NoGroup = new(0u);
    public static readonly QuadGroup CurrentGroupKey = new(0xFFFFFFFFu);
    public static readonly QuadImage DefaultImage = new() { Texture = PipelineTexture.None, Uv = new QuadRect { X0 = 0.0f, Y0 = 0.0f, X1 = 1.0f, Y1 = 1.0f } };
}
