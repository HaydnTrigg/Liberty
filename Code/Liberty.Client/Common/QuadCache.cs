using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Client.Common;

public static class QuadCache
{
    public class BatchList
    {
        public QuadCache.Batch? GetBatch(QuadImage image, int blend, bool search)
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
                    batch.Render(RenderHost.Pipeline, RenderHost.Pipeline, RenderHost.Pipeline, RenderHost.Pipeline);
                }
                Spare.Add(batch);
            }
            Active.Clear();
            Current = null;
        }

        public List<QuadCache.Batch> Spare = [];
        public List<QuadCache.Batch> Active = [];
        public QuadCache.Batch? Current;
        public QuadImage Image = new();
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

    public static QuadCache.Batch? GetBatch(QuadImage image, int blend, bool search)
    {
        return GetList().GetBatch(image, blend, search);
    }

    public static void AddBillboard(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector position, uint color, float size, float angle)
    {
        float screenX = 0.0f, screenY = 0.0f, halfWidth = 0.0f, halfHeight = 0.0f, rhw = 0.0f;
        if (!Project(camera, position, size, ref screenX, ref screenY, ref halfWidth, ref halfHeight, ref rhw))
        {
            return;
        }

        QuadCache.BatchList? list = GetList();
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float depth = 1.0f - camera.ZNear * rhw;

        if (!(global::System.MathF.Abs(angle) > 0.00001f))
        {
            QuadRect uv = list.Image.Uv;
            QuadRect rect = default;
            rect.X0 = (float)(screenX - halfWidth + 0.5);
            rect.X1 = (float)(screenX + halfWidth + 0.5);
            rect.Y0 = (float)(screenY - halfHeight + 0.5);
            rect.Y1 = (float)(screenY + halfHeight + 0.5);

            if (Clip(ref rect.X0, ref rect.X1, ref uv.X0, ref uv.X1, (float)pane.Left, (float)pane.Right, halfWidth + halfWidth) == 0 ||
                Clip(ref rect.Y0, ref rect.Y1, ref uv.Y0, ref uv.Y1, (float)pane.Top, (float)pane.Bottom, halfHeight + halfHeight) == 0)
            {
                return;
            }

            Quad? quad = list.Current.AddQuad();
            quad.Rect = rect;
            quad.Z = depth;
            quad.Rhw = rhw;
            quad.Uv = uv;
            quad.Color = color;
        }
        else
        {
            float cosine = global::System.MathF.Cos(angle);
            float sine = global::System.MathF.Sin(angle);
            float widthCos = cosine * halfWidth;
            float widthSin = halfWidth * sine;
            float heightCos = cosine * halfHeight;
            float heightSin = sine * halfHeight;

            global::System.Span<float> cornerX = stackalloc float[4];
            global::System.Span<float> cornerY = stackalloc float[4];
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
            global::System.Span<QuadCache.Vertex> vertices = list.Current.AddVertices(4);
            vertices[0].Set(cornerX[0], cornerY[0], depth, rhw, color, uv.X0, uv.Y0);
            vertices[1].Set(cornerX[1], cornerY[1], depth, rhw, color, uv.X0, uv.Y1);
            vertices[2].Set(cornerX[2], cornerY[2], depth, rhw, color, uv.X1, uv.Y1);
            vertices[3].Set(cornerX[3], cornerY[3], depth, rhw, color, uv.X1, uv.Y0);
        }
    }

    public static void AddFlare(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector position, global::System.ReadOnlySpan<float> firstColor, global::System.ReadOnlySpan<float> secondColor, float firstSize, float secondSize)
    {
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
        float firstHalfHeight = global::System.MathF.Abs(pixelsPerUnitY * rhw * firstSize);
        float secondHalfWidth = pixelsPerUnitX * rhw * secondSize;
        float secondHalfHeight = global::System.MathF.Abs(pixelsPerUnitY * rhw * secondSize);
        if (firstHalfWidth < 1.0f && secondHalfWidth < 1.0f)
        {
            return;
        }

        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float width = (float)(pane.Right - pane.Left);
        float height = (float)(pane.Bottom - pane.Top);
        float screenX = width * 0.5f + viewPoint.X * pixelsPerUnitX * rhw + pane.Left;
        float screenY = height * 0.5f + viewPoint.Y * pixelsPerUnitY * rhw + pane.Top;
        float depth = 1.0f - camera.ZNear * rhw;

        QuadCache.BatchList? list = GetList();
        if (firstHalfWidth > 1.0f)
        {
            AddFlareQuad(list, pane, firstColor, screenX, screenY, depth, rhw, firstHalfWidth, firstHalfHeight);
        }
        if (secondHalfWidth > 1.0f)
        {
            AddFlareQuad(list, pane, secondColor, screenX, screenY, depth, rhw, secondHalfWidth, secondHalfHeight);
        }
    }

    public static void Flush(global::Liberty.Graphics.RenderPipeline? pipeline, QuadGroup group)
    {
        using ScopedRenderState clipping = new(pipeline, global::Liberty.Graphics.RenderState.Clipping, 0u);
        using ScopedRenderState ambient = new(pipeline, global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        using ScopedRenderState cullModeState = new(pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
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

    public static int Clip(ref float low, ref float high, ref float textureLow, ref float textureHigh, float min, float max, float size)
    {
        if (high < min || low >= max)
        {
            return 0;
        }

        int result = 1;
        float range = textureHigh - textureLow;
        float overshoot = min - low;
        if (overshoot > 0.0f)
        {
            low = low + overshoot;
            textureLow = textureLow + range * (overshoot / size);
            result = -1;
        }

        overshoot = max - high;
        if (overshoot < 0.0f)
        {
            high = high + overshoot;
            textureHigh = textureHigh + range * (overshoot / size);
            result = -1;
        }
        return result;
    }

    public static void DrawImage(uint texture, uint color, global::Liberty.Client.Images.BigImageRectangle? rect, global::System.Span<global::Liberty.Client.Images.BigImageUv> tileUvs)
    {
        global::Liberty.Graphics.RenderPipeline? pipeline = RenderHost.Pipeline;

        OpenGl.PushProjection();
        OpenGl.OrthoScreen();

        using ScopedRenderState clipping = new(pipeline, global::Liberty.Graphics.RenderState.Clipping, 0u);
        using ScopedRenderState ambient = new(pipeline, global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        using ScopedRenderState cullModeState = new(pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        Set2DStates(pipeline);

        uint magnificationFilter;
        uint minificationFilter;
        pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, out magnificationFilter);
        pipeline.GetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, out minificationFilter);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);

        using ScopedRenderState depthFunctionState = new(pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        using ScopedRenderState depthWriteState = new(pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);

        SetGroup(new QuadGroup("image"));

        QuadImage image = new();
        image.Texture = texture;
        image.Uv.X0 = tileUvs[0].U;
        image.Uv.Y0 = tileUvs[3].V;
        image.Uv.Y1 = tileUvs[0].V;
        image.Uv.X1 = tileUvs[3].U;
        QuadCache.Batch? batch = GetBatch(image, 2, false);

        QuadRect screenRect = new QuadRect { X0 = rect.Left, Y0 = rect.Bottom, X1 = rect.Right, Y1 = rect.Top };
        if (Clip(ref screenRect.X0, ref screenRect.X1, ref image.Uv.X0, ref image.Uv.X1, 0.0f, (float)(DisplayManager.ScreenWidth - 1), screenRect.X1 - screenRect.X0) != 0 &&
            Clip(ref screenRect.Y0, ref screenRect.Y1, ref image.Uv.Y0, ref image.Uv.Y1, 0.0f, (float)(DisplayManager.ScreenHeight - 1), screenRect.Y1 - screenRect.Y0) != 0)
        {
            batch.AddQuad(screenRect, image.Uv, color);
            Flush(pipeline, CurrentGroupKey);
        }

        Reset2DStates(pipeline);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, magnificationFilter);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, minificationFilter);
        OpenGl.PopProjection();
    }

    internal const global::Liberty.Graphics.VertexFormat VertexFormat = global::Liberty.Graphics.VertexFormat.XyzRhw | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Specular | global::Liberty.Graphics.VertexFormat.Texture1;
    internal static Dictionary<QuadGroup, QuadCache.BatchList> s_lists = [];
    internal static QuadGroup s_currentGroup = QuadCache.NoGroup;
    internal static QuadCache.BatchList? s_currentList;

    internal static QuadCache.BatchList? GetList()
    {
        if (s_currentList == null)
        {
            if (!s_lists.TryGetValue(s_currentGroup, out s_currentList))
            {
                s_currentList = new QuadCache.BatchList();
                s_lists.Add(s_currentGroup, s_currentList);
                s_currentList.GetBatch(QuadCache.DefaultImage, 0, true);
            }
        }
        return s_currentList;
    }

    internal static bool Project(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector position, float radius, ref float screenX, ref float screenY, ref float halfWidth, ref float halfHeight, ref float rhw)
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
        halfHeight = global::System.MathF.Abs(pixelsPerUnitY * inverseDepth * radius * 0.5f);
        if (projectedHalfWidth < 1.0f)
        {
            return false;
        }

        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float height = (float)(pane.Bottom - pane.Top);
        float width = (float)(pane.Right - pane.Left);
        screenX = width * 0.5f + viewPoint.X * pixelsPerUnitX * inverseDepth + pane.Left;
        screenY = viewPoint.Y * pixelsPerUnitY * inverseDepth + pane.Top + height * 0.5f;
        return true;
    }

    internal static void AddFlareQuad(QuadCache.BatchList? list, in global::Liberty.Engine.Cameras.ViewPane pane, global::System.ReadOnlySpan<float> color, float screenX, float screenY, float depth, float rhw, float halfWidth, float halfHeight)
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

        if (QuadCache.Clip(ref rect.X0, ref rect.X1, ref uv.X0, ref uv.X1, (float)pane.Left, (float)pane.Right, halfWidth + halfWidth) != 0 &&
            QuadCache.Clip(ref rect.Y0, ref rect.Y1, ref uv.Y0, ref uv.Y1, (float)pane.Top, (float)pane.Bottom, halfHeight + halfHeight) != 0)
        {
            Quad? quad = list.Current.AddQuad();
            quad.Rect = rect;
            quad.Z = depth;
            quad.Rhw = rhw;
            quad.Uv = uv;
            quad.Color = (0xffu << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff);
        }
    }

    internal static void Set2DStates(global::Liberty.Graphics.RenderPipeline? pipeline)
    {
        RenderStateLists.Apply(pipeline, RenderStateLists.UnlitOpaque);
        RenderStateLists.Apply(pipeline, RenderStateLists.VertexColor);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        RenderStateLists.ApplyToStage(pipeline, 0, RenderStateLists.ModulateStage);
        RenderStateLists.ApplyToStage(pipeline, 1, RenderStateLists.DisabledStage);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureTransformFlags, global::Liberty.Graphics.D3D8Values.TextureTransformDisable);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressClamp);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressClamp);
    }

    internal static void Reset2DStates(global::Liberty.Graphics.RenderPipeline? pipeline)
    {
        RenderStateLists.Apply(pipeline, RenderStateLists.NoVertexColor);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
        pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
    }

    public class Batch
    {
        public void Render(global::Liberty.Graphics.RenderPipeline? pipeline, global::Liberty.Graphics.RenderPipeline? vertexBuffers, global::Liberty.Graphics.RenderPipeline? indexBuffer, global::Liberty.Graphics.RenderPipeline? drawer)
        {
            pipeline.SetTexture(0, Texture);
            switch (Blend)
            {
                case 1:
                    pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
                    pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
                    break;
                case 2:
                    pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendSourceAlpha);
                    pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
                    break;
            }
            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, Blend != 0 ? 1u : 0u);

            uint count = (uint)VertexCount();
            global::Liberty.Graphics.VertexAcquire vertexBuffer;
            if (count != 0 && vertexBuffers.AcquireVertexBuffer(VertexFormat, count, out vertexBuffer) >= global::Liberty.Graphics.GraphicsResult.Ok)
            {
                global::System.Span<QuadCache.Vertex> vertices = vertexBuffer.Locked<QuadCache.Vertex>((int)count);
                foreach (var quad in Quads)
                {
                    vertices[0].Set(quad.Rect.X0, quad.Rect.Y0, quad.Z, quad.Rhw, quad.Color, quad.Uv.X0, quad.Uv.Y0);
                    vertices[1].Set(quad.Rect.X0, quad.Rect.Y1, quad.Z, quad.Rhw, quad.Color, quad.Uv.X0, quad.Uv.Y1);
                    vertices[2].Set(quad.Rect.X1, quad.Rect.Y1, quad.Z, quad.Rhw, quad.Color, quad.Uv.X1, quad.Uv.Y1);
                    vertices[3].Set(quad.Rect.X1, quad.Rect.Y0, quad.Z, quad.Rhw, quad.Color, quad.Uv.X1, quad.Uv.Y0);
                    vertices = vertices.Slice(4);
                }
                CollectionsMarshal.AsSpan(Vertices).CopyTo(vertices);
                vertexBuffers.ReleaseVertexBuffer(vertexBuffer.VertexBuffer);

                uint quadCount = count / 4;
                uint indexCount = quadCount * 6;
                uint start = 0;
                if (indexBuffer.LockIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, indexCount, out global::System.Memory<ushort> locked) >= global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    global::System.Span<ushort> indices = locked.Span;
                    ushort index = 0;
                    for (uint quadIndex = 0; quadIndex < quadCount; quadIndex++)
                    {
                        indices[0] = index;
                        indices[1] = (ushort)(index + 1);
                        indices[2] = (ushort)(index + 2);
                        indices[3] = index;
                        indices[4] = (ushort)(index + 2);
                        indices[5] = (ushort)(index + 3);
                        indices = indices.Slice(6);
                        index += 4;
                    }
                    indexBuffer.UnlockIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId);
                    if (indexBuffer.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vertexBuffer.Offset) >= global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        drawer.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, start, indexCount);
                    }
                }
            }

            pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        }

        public void Reset()
        {
            Quads.Clear();
            Vertices.Clear();
        }

        public void Init(uint texture, int blend)
        {
            this.Texture = texture;
            this.Blend = blend;
            Reset();
        }

        public int VertexCount()
        {
            return Vertices.Count + Quads.Count * 4;
        }

        public Quad? AddQuad()
        {
            Quad quad = new();
            Quads.Add(quad);
            return quad;
        }

        public void AddQuad(in QuadRect rect, in QuadRect uv, uint color)
        {
            Quad? quad = AddQuad();
            quad.Rect = rect;
            quad.Z = 1.0f;
            quad.Rhw = 1.0f;
            quad.Uv = uv;
            quad.Color = color;
        }

        public global::System.Span<QuadCache.Vertex> AddVertices(int count)
        {
            int first = Vertices.Count;
            CollectionsMarshal.SetCount(Vertices, first + count);
            global::System.Span<QuadCache.Vertex> added = CollectionsMarshal.AsSpan(Vertices).Slice(first, count);
            added.Clear();
            return added;
        }

        public List<Quad> Quads = [];
        public List<QuadCache.Vertex> Vertices = [];
        public uint Texture = 0;
        public int Blend = 0;
    }

    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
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
    public static QuadImage DefaultImage = new() { Texture = 0, Uv = new QuadRect { X0 = 0.0f, Y0 = 0.0f, X1 = 1.0f, Y1 = 1.0f } };
}
