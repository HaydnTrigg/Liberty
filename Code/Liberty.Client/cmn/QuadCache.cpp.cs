
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace Liberty.Client;
using static Liberty.Client.QuadCache_cpp;

public static partial class QuadCache
{
    public partial class BatchList
    {
        public QuadCache.Batch? get_batch(QuadImage img, int blend, bool search)
        {
            image.CopyFrom(img);
            if (current != null && (current.texture != image.texture || current.blend != blend))
            {
                current = null;
                if (search)
                {
                    foreach (var batch in active)
                    {
                        if (batch.texture == image.texture && batch.blend == blend)
                        {
                            current = batch;
                            break;
                        }
                    }
                }
            }
            if (current == null)
            {
                if (spare.Count == 0)
                {
                    current = new QuadCache.Batch();
                }
                else
                {
                    current = spare[^1];
                    spare.RemoveAt(spare.Count - 1);
                }
                active.Add(current);
                current.init(image.texture, blend);
            }
            return current;
        }

        public void draw()
        {
            foreach (var batch in active)
            {
                if (batch.num_vertices() != 0)
                {
                    batch.render(RenderHost.Pipeline, RenderHost.Pipeline, RenderHost.Pipeline, RenderHost.Pipeline);
                }
                spare.Add(batch);
            }
            active.Clear();
            current = null;
        }

        public List<QuadCache.Batch> spare = [];
        public List<QuadCache.Batch> active = [];
        public QuadCache.Batch? current;
        public QuadImage image = new();
    }

    public static void SetGroup(QuadGroup group)
    {
        if (currentGroup != group)
        {
            currentGroup = group;
            currentList = null;
        }
    }

    public static void Clear()
    {
        lists.Clear();
        currentGroup = noGroup;
        currentList = null;
    }

    public static QuadCache.Batch? GetBatch(QuadImage image, int blend, bool search)
    {
        return GetList().get_batch(image, blend, search);
    }

    public static void AddBillboard(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector pos, uint color, float size, float angle)
    {
        float x = 0.0f, y = 0.0f, sx = 0.0f, sy = 0.0f, rhw = 0.0f;
        if (!Project(camera, pos, size, ref x, ref y, ref sx, ref sy, ref rhw))
        {
            return;
        }

        QuadCache.BatchList? list = GetList();
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float z = 1.0f - camera.ZNear * rhw;

        if (!(global::System.MathF.Abs(angle) > 0.00001f))
        {
            QuadRect uv = list.image.uv;
            QuadRect r = default;
            r.x0 = (float)(x - sx + 0.5);
            r.x1 = (float)(x + sx + 0.5);
            r.y0 = (float)(y - sy + 0.5);
            r.y1 = (float)(y + sy + 0.5);

            if (Clip(ref r.x0, ref r.x1, ref uv.x0, ref uv.x1, (float)pane.X0, (float)pane.X1, sx + sx) == 0 ||
                Clip(ref r.y0, ref r.y1, ref uv.y0, ref uv.y1, (float)pane.Y0, (float)pane.Y1, sy + sy) == 0)
            {
                return;
            }

            Quad? q = list.current.add_quad();
            q.rect = r;
            q.z = z;
            q.rhw = rhw;
            q.uv = uv;
            q.color = color;
        }
        else
        {
            float c = global::System.MathF.Cos(angle);
            float s = global::System.MathF.Sin(angle);
            float cx = c * sx;
            float sx2 = sx * s;
            float cy = c * sy;
            float sy2 = s * sy;

            global::System.Span<float> xs = stackalloc float[4];
            global::System.Span<float> ys = stackalloc float[4];
            xs[0] = x - cx - sy2;
            ys[0] = sx2 + y - cy;
            xs[1] = x - cx + sy2;
            ys[1] = cy + sx2 + y;
            xs[2] = sy2 + cx + x;
            ys[2] = y - sx2 + cy;
            xs[3] = cx + x - sy2;
            ys[3] = y - sx2 - cy;

            for (int i = 0; i < 4; i++)
            {
                if (xs[i] < pane.X0 || xs[i] >= pane.X1 || ys[i] < pane.Y0 || ys[i] >= pane.Y1)
                {
                    return;
                }
            }

            ref QuadRect uv = ref list.image.uv;
            global::System.Span<QuadCache.Vertex> v = list.current.add_vertices(4);
            v[0].set(xs[0], ys[0], z, rhw, color, uv.x0, uv.y0);
            v[1].set(xs[1], ys[1], z, rhw, color, uv.x0, uv.y1);
            v[2].set(xs[2], ys[2], z, rhw, color, uv.x1, uv.y1);
            v[3].set(xs[3], ys[3], z, rhw, color, uv.x1, uv.y0);
        }
    }

    public static void AddFlare(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector pos, global::System.ReadOnlySpan<float> color1, global::System.ReadOnlySpan<float> color2, float size1, float size2)
    {
        Vector p = camera.InverseTransform.RotateTranslate(pos);
        p.Z = (float)(p.Z - p.Z * 0.001);
        if (p.Z - camera.ZNear >= 0.0f)
        {
            return;
        }

        float rhw = -1.0f / p.Z;
        float px = camera.Hpc * camera.ZNear;
        float py = camera.Vpc * camera.ZNear;

        float sx1 = px * rhw * size1;
        float sy1 = global::System.MathF.Abs(py * rhw * size1);
        float sx2 = px * rhw * size2;
        float sy2 = global::System.MathF.Abs(py * rhw * size2);
        if (sx1 < 1.0f && sx2 < 1.0f)
        {
            return;
        }

        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float width = (float)(pane.X1 - pane.X0);
        float height = (float)(pane.Y1 - pane.Y0);
        float x = width * 0.5f + p.X * px * rhw + pane.X0;
        float y = height * 0.5f + p.Y * py * rhw + pane.Y0;
        float z = 1.0f - camera.ZNear * rhw;

        QuadCache.BatchList? list = GetList();
        if (sx1 > 1.0f)
        {
            AddFlareQuad(list, pane, color1, x, y, z, rhw, sx1, sy1);
        }
        if (sx2 > 1.0f)
        {
            AddFlareQuad(list, pane, color2, x, y, z, rhw, sx2, sy2);
        }
    }

    public static void Flush(global::Liberty.Graphics.RenderPipeline? rp, QuadGroup group)
    {
        using ScopedRenderState clipping = new(rp, global::Liberty.Graphics.RenderState.Clipping, 0u);
        using ScopedRenderState ambient = new(rp, global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        using ScopedRenderState cull = new(rp, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        Set2DStates(rp);

        if (group == currentGroupKey)
        {
            GetList().draw();
        }
        else
        {
            if (lists.TryGetValue(group, out QuadCache.BatchList? list))
            {
                list.draw();
            }
        }

        Reset2DStates(rp);
        SetGroup(noGroup);
    }

    public static int Clip(ref float lo, ref float hi, ref float tlo, ref float thi, float min, float max, float size)
    {
        if (hi < min || lo >= max)
        {
            return 0;
        }

        int result = 1;
        float range = thi - tlo;
        float d = min - lo;
        if (d > 0.0f)
        {
            lo = lo + d;
            tlo = tlo + range * (d / size);
            result = -1;
        }

        d = max - hi;
        if (d < 0.0f)
        {
            hi = hi + d;
            thi = thi + range * (d / size);
            result = -1;
        }
        return result;
    }

    public static void DrawImage(uint texture, uint color, global::Liberty.Client.Ximage.BIGIMAGERECT? rect, global::System.Span<global::Liberty.Client.Ximage.BIGIMAGEUV> uv)
    {
        global::Liberty.Graphics.RenderPipeline? rp = RenderHost.Pipeline;

        glPushProjection();
        glOrthoScreen();

        using ScopedRenderState clipping = new(rp, global::Liberty.Graphics.RenderState.Clipping, 0u);
        using ScopedRenderState ambient = new(rp, global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
        using ScopedRenderState cull = new(rp, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        Set2DStates(rp);

        uint mag_filter;
        uint min_filter;
        rp.GetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, out mag_filter);
        rp.GetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, out min_filter);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, global::Liberty.Graphics.D3D8Values.FilterPoint);

        using ScopedRenderState zfunc = new(rp, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        using ScopedRenderState zwrite = new(rp, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);

        SetGroup(new QuadGroup("image"));

        QuadImage image = new();
        image.texture = texture;
        image.uv.x0 = uv[0].u;
        image.uv.y0 = uv[3].v;
        image.uv.y1 = uv[0].v;
        image.uv.x1 = uv[3].u;
        QuadCache.Batch? batch = GetBatch(image, 2, false);

        QuadRect r = new QuadRect { x0 = rect.left, y0 = rect.bottom, x1 = rect.right, y1 = rect.top };
        if (Clip(ref r.x0, ref r.x1, ref image.uv.x0, ref image.uv.x1, 0.0f, (float)(screenWidth - 1), r.x1 - r.x0) != 0 &&
            Clip(ref r.y0, ref r.y1, ref image.uv.y0, ref image.uv.y1, 0.0f, (float)(screenHeight - 1), r.y1 - r.y0) != 0)
        {
            batch.add_quad(r, image.uv, color);
            Flush(rp, currentGroupKey);
        }

        Reset2DStates(rp);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.MagnificationFilter, mag_filter);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.MinificationFilter, min_filter);
        glPopProjection();
    }
}

public static partial class QuadCache
{
    public partial class Batch
    {
        public void render(global::Liberty.Graphics.RenderPipeline? rp, global::Liberty.Graphics.RenderPipeline? vbm, global::Liberty.Graphics.RenderPipeline? ib, global::Liberty.Graphics.RenderPipeline? draw)
        {
            rp.SetTexture(0, texture);
            switch (blend)
            {
                case 1:
                    rp.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
                    rp.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendOne);
                    break;
                case 2:
                    rp.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendSourceAlpha);
                    rp.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
                    break;
            }
            rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, blend != 0 ? 1u : 0u);

            uint count = (uint)num_vertices();
            global::Liberty.Graphics.VertexAcquire vb;
            if (count != 0 && vbm.AcquireVertexBuffer(VERTEX_FORMAT, count, out vb) >= global::Liberty.Graphics.GraphicsResult.Ok)
            {
                global::System.Span<QuadCache.Vertex> v = vb.Locked<QuadCache.Vertex>((int)count);
                foreach (var q in quads)
                {
                    v[0].set(q.rect.x0, q.rect.y0, q.z, q.rhw, q.color, q.uv.x0, q.uv.y0);
                    v[1].set(q.rect.x0, q.rect.y1, q.z, q.rhw, q.color, q.uv.x0, q.uv.y1);
                    v[2].set(q.rect.x1, q.rect.y1, q.z, q.rhw, q.color, q.uv.x1, q.uv.y1);
                    v[3].set(q.rect.x1, q.rect.y0, q.z, q.rhw, q.color, q.uv.x1, q.uv.y0);
                    v = v.Slice(4);
                }
                CollectionsMarshal.AsSpan(verts).CopyTo(v);
                vbm.ReleaseVertexBuffer(vb.VertexBuffer);

                uint num_quads = count / 4;
                uint num_indices = num_quads * 6;
                uint start = 0;
                if (ib.LockIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, ref start, num_indices, out global::System.Memory<ushort> locked) >= global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    global::System.Span<ushort> indices = locked.Span;
                    ushort index = 0;
                    for (uint i = 0; i < num_quads; i++)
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
                    ib.UnlockIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId);
                    if (ib.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, vb.Offset) >= global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        draw.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, start, num_indices);
                    }
                }
            }

            rp.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        }
    }
}

internal static partial class QuadCache_cpp
{
    internal const global::Liberty.Graphics.VertexFormat VERTEX_FORMAT = global::Liberty.Graphics.VertexFormat.XyzRhw | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Specular | global::Liberty.Graphics.VertexFormat.Texture1;
    internal static Dictionary<QuadGroup, QuadCache.BatchList> lists = [];
    internal static QuadGroup currentGroup = QuadCache.noGroup;
    internal static QuadCache.BatchList? currentList;

    internal static QuadCache.BatchList? GetList()
    {
        if (currentList == null)
        {
            if (!lists.TryGetValue(currentGroup, out currentList))
            {
                currentList = new QuadCache.BatchList();
                lists.Add(currentGroup, currentList);
                currentList.get_batch(QuadCache.defaultImage, 0, true);
            }
        }
        return currentList;
    }

    internal static bool Project(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector pos, float radius, ref float x, ref float y, ref float sx, ref float sy, ref float rhw)
    {
        Vector v = camera.InverseTransform.RotateTranslate(pos);
        if (v.Z - camera.ZNear >= 0.0f)
        {
            return false;
        }

        float w = -1.0f / v.Z;
        rhw = w;

        float px = camera.Hpc * camera.ZNear;
        float py = camera.Vpc * camera.ZNear;

        float hx = px * w * radius * 0.5f;
        sx = hx;
        sy = global::System.MathF.Abs(py * w * radius * 0.5f);
        if (hx < 1.0f)
        {
            return false;
        }

        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        float height = (float)(pane.Y1 - pane.Y0);
        float width = (float)(pane.X1 - pane.X0);
        x = width * 0.5f + v.X * px * w + pane.X0;
        y = v.Y * py * w + pane.Y0 + height * 0.5f;
        return true;
    }

    internal static void AddFlareQuad(QuadCache.BatchList? list, in global::Liberty.Engine.Cameras.ViewPane pane, global::System.ReadOnlySpan<float> color, float x, float y, float z, float rhw, float sx, float sy)
    {
        uint r = (uint)FloatToInt(color[0] * 255.0f);
        uint g = (uint)FloatToInt(color[1] * 255.0f);
        uint b = (uint)FloatToInt(color[2] * 255.0f);
        if (r + g + b <= 1)
        {
            return;
        }

        QuadRect q = default;
        q.x0 = x - sx;
        q.x1 = x + sx;
        q.y0 = y - sy;
        q.y1 = y + sy;
        QuadRect uv = list.image.uv;

        if (QuadCache.Clip(ref q.x0, ref q.x1, ref uv.x0, ref uv.x1, (float)pane.X0, (float)pane.X1, sx + sx) != 0 &&
            QuadCache.Clip(ref q.y0, ref q.y1, ref uv.y0, ref uv.y1, (float)pane.Y0, (float)pane.Y1, sy + sy) != 0)
        {
            Quad? quad = list.current.add_quad();
            quad.rect = q;
            quad.z = z;
            quad.rhw = rhw;
            quad.uv = uv;
            quad.color = (0xffu << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff);
        }
    }

    internal static void Set2DStates(global::Liberty.Graphics.RenderPipeline? rp)
    {
        set_render_states(rp, unlit_opaque_states);
        set_render_states(rp, vertex_color_states);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
        set_texture_stage_states(rp, 0, modulate_stage_states);
        set_texture_stage_states(rp, 1, disabled_stage_states);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.TextureTransformFlags, global::Liberty.Graphics.D3D8Values.TextureTransformDisable);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressClamp);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressClamp);
    }

    internal static void Reset2DStates(global::Liberty.Graphics.RenderPipeline? rp)
    {
        set_render_states(rp, no_vertex_color_states);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
        rp.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
    }
}
