
namespace Liberty.Client;
using static Liberty.Client.OpenGL_cpp;

public partial struct GLTextureClamp
{
    public GLTextureClamp()
    {
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressClamp);
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressClamp);
    }

    public void Destruct()
    {
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressU, global::Liberty.Graphics.D3D8Values.AddressWrap);
        ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.AddressV, global::Liberty.Graphics.D3D8Values.AddressWrap);
    }
}

public static partial class Globals
{
    public static void glInit(int width, int height)
    {
        gl.reset();
    }

    public static void glFrameReset()
    {
        projectionSets = 0;
        projectionSkips = 0;
        cacheProjection = GetConfigOption((int)CONFIG_LIKE_PETAL) == 0;
    }

    public static void glClearColor(float r, float g, float b, float a)
    {
        uint color = (uint)(((ColorComponent(a) & 0xff) << 24) | ((ColorComponent(r) & 0xff) << 16) | ((ColorComponent(g) & 0xff) << 8) | (ColorComponent(b) & 0xff));
        ClientDALib.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.ClearColor, color);
    }

    public static void glClear(uint mask)
    {
        uint flags = 0;
        if ((mask & GL_COLOR_BUFFER_BIT) != 0)
        {
            flags = (uint)global::Liberty.Graphics.ClearFlags.Color;
        }

        if ((mask & GL_DEPTH_BUFFER_BIT) != 0)
        {
            flags |= (uint)global::Liberty.Graphics.ClearFlags.Depth;
        }

        ClientDALib.Pipeline.SetDepthRange(0.0f, 1.0f);
        ClientDALib.Pipeline.Clear((global::Liberty.Graphics.ClearFlags)flags, null);
    }

    public static void glViewport(int x, int y, int width, int height, string? file, int line)
    {
        viewportX = x;
        viewportY = y;
        viewportWidth = width;
        viewportHeight = height;
        ClientDALib.Pipeline.SetViewport(x, screenHeight - y - height, width, height);
    }

    public static void glBegin(uint mode)
    {
        gl.mode = mode;
        gl.index_count = 0;
        if (!gl.indexed)
        {
            gl.vertex_count = 0;
        }
    }

    public static void glEnd()
    {
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Clipping, 1u);
        ApplyTexture();

        if (gl.vertex_count > 0)
        {
            set_render_states(ClientDALib.Pipeline, vertex_color_states);

            uint lighting;
            ushort[] indices = new ushort[GL_LOCAL_INDICES];
            ClientDALib.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, gl.lighting ? 1u : 0u);
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline!, gl.modelview);

            switch (gl.mode)
            {
                case GL_POINTS:
                    ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitivePointList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    break;

                case GL_LINES:
                    if (gl.indexed)
                    {
                        ClientDALib.Pipeline.DrawIndexed<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, gl.indices, gl.index_count);
                    }
                    else
                    {
                        ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    }
                    break;

                case GL_LINE_STRIP:
                    ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    break;

                case GL_LINE_LOOP:
                    ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    indices[0] = (ushort)(gl.vertex_count - 1);
                    indices[1] = 0;
                    ClientDALib.Pipeline.DrawIndexed<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, indices, 2);
                    break;

                case GL_TRIANGLES:
                    if (gl.indexed)
                    {
                        ClientDALib.Pipeline.DrawIndexed<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, gl.indices, gl.index_count);
                    }
                    else
                    {
                        ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    }
                    break;

                case GL_TRIANGLE_STRIP:
                    ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleStrip, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    break;

                case GL_QUADS:
                    {
                        int count = (int)gl.index_count;
                        if (count >= GL_MAX_QUAD_INDICES)
                        {
                            count = GL_MAX_QUAD_INDICES;
                        }

                        int n = 0;
                        for (int i = 0; i + 3 < count; i += 4, n += 6)
                        {
                            indices[n + 0] = gl.indices[i + 0];
                            indices[n + 1] = gl.indices[i + 1];
                            indices[n + 2] = gl.indices[i + 2];
                            indices[n + 3] = gl.indices[i + 0];
                            indices[n + 4] = gl.indices[i + 2];
                            indices[n + 5] = gl.indices[i + 3];
                        }

                        ClientDALib.Pipeline.DrawIndexed<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count, indices, (uint)n);
                    }
                    break;

                case GL_TRIANGLE_FAN:
                case GL_POLYGON:
                    ClientDALib.Pipeline.Draw<GLVertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleFan, GL_VERTEX_FORMAT, gl.vertices, gl.vertex_count);
                    break;

                default:
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: glEnd invalid vertex mode (0x%X)\n", "Lancer/cmn/OpenGL.cpp", 352, gl.mode);
                    break;
            }

            set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        }

        gl.mode = unchecked((uint)-1);
        gl.vertex_count = 0;
        gl.index_count = 0;
        gl.indexed = false;
        gl.texture_enabled = false;
        gl.texture = 0;
        ClientDALib.Pipeline.SetTexture(0, 0);
    }

    public static void glColor3ub(byte r, byte g, byte b)
    {
        gl.color = (uint)((0xff << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff));
    }

    public static void glColor3ubv(global::System.ReadOnlySpan<byte> v)
    {
        gl.color = (uint)((0xff << 24) | ((v[0] & 0xff) << 16) | ((v[1] & 0xff) << 8) | (v[2] & 0xff));
    }

    public static void glColor3f(float r, float g, float b)
    {
        byte b2 = ColorComponent(b);
        byte g2 = ColorComponent(g);
        byte r2 = ColorComponent(r);
        glColor3ub(r2, g2, b2);
    }

    public static void glColor4ub(byte r, byte g, byte b, byte a)
    {
        gl.color = (uint)(((a & 0xff) << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff));
    }

    public static void glColor4ubv(global::System.ReadOnlySpan<byte> v)
    {
        gl.color = (uint)(((v[3] & 0xff) << 24) | ((v[0] & 0xff) << 16) | ((v[1] & 0xff) << 8) | (v[2] & 0xff));
    }

    public static void glColor4f(float r, float g, float b, float a)
    {
        byte a2 = ColorComponent(a);
        byte b2 = ColorComponent(b);
        byte g2 = ColorComponent(g);
        byte r2 = ColorComponent(r);
        glColor4ub(r2, g2, b2, a2);
    }

    public static void glTexCoord2f(float u, float v)
    {
        gl.u = u;
        gl.v = v;
    }

    internal static float glVertex3f_lastWarning = 0.0f;

    public static void glVertex3f(float x, float y, float z)
    {
        if (gl.index_count < gl.max_indices && gl.vertex_count < gl.max_vertices)
        {
            gl.indices[gl.index_count++] = (ushort)gl.vertex_count;
            ref GLVertex vertex = ref gl.vertices[gl.vertex_count++];
            vertex.x = x;
            vertex.y = y;
            vertex.z = z;
            vertex.color = gl.color;
            vertex.u = gl.u;
            vertex.v = gl.v;
            return;
        }

        float now = (float)Timing_GetTotalTime();
        if (now - glVertex3f_lastWarning > 1.0f)
        {
            glVertex3f_lastWarning = now;
            GLWarning("Lancer/cmn/OpenGL.cpp", 426, "glVertex overflow");
        }
    }

    public static void glEnable(uint cap)
    {
        switch (cap)
        {
            case GL_CULL_FACE:
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
                break;

            case GL_LIGHTING:
                gl.lighting = true;
                break;

            case GL_DEPTH_TEST:
                gl.depth_test = true;
                ApplyDepth();
                break;

            case GL_BLEND:
                gl.blend = 1;
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1u);
                break;

            case GL_TEXTURE_2D:
                gl.texture_enabled = true;
                break;

            default:
                GLWarning("Lancer/cmn/OpenGL.cpp", 457, "glEnable - invalid");
                break;
        }
    }

    public static void glDisable(uint cap)
    {
        switch (cap)
        {
            case GL_CULL_FACE:
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
                break;

            case GL_LIGHTING:
                gl.lighting = false;
                break;

            case GL_FOG:
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogNone);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogNone);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogDensity, 0u);
                break;

            case GL_DEPTH_TEST:
                gl.depth_test = false;
                ApplyDepth();
                break;

            case GL_BLEND:
                gl.blend = 0;
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
                break;

            case GL_TEXTURE_2D:
                gl.texture_enabled = false;
                ClientDALib.Pipeline.SetTexture(0, 0);
                break;

            default:
                GLWarning("Lancer/cmn/OpenGL.cpp", 500, "glDisable");
                break;
        }
    }

    public static void glBindTexture(uint texture)
    {
        gl.texture = texture;
        gl.texture_enabled = true;
    }

    public static void glBlendFunc(uint src, uint dst)
    {
        gl.src_blend = src;
        gl.dst_blend = dst;
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, gl.src_blend);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, gl.dst_blend);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, gl.blend);
    }

    public static void glDepthFunc(uint func)
    {
        gl.depth_func = func;
        ApplyDepth();
    }

    public static void glDepthMask(uint flag)
    {
        gl.depth_mask = flag;
        ApplyDepth();
    }

    public static void glOrtho(float left, float right, float bottom, float top, float znear, float zfar)
    {
        Transform identity = Transform.Identity;
        gl.modelview = identity;

        uint viewspace = 1;
        if (ClientDALib.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewspace = value;
        }
        if (viewspace != 0)
        {
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline!, identity);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(ClientDALib.Pipeline!, identity);
            global::Liberty.Rendering.PipelineExtensions.SetView(ClientDALib.Pipeline!, identity);
        }

        if (cacheProjection)
        {
            global::System.ReadOnlySpan<float> @params = stackalloc float[] { left, right, bottom, top, znear, zfar };
            if (!CacheProjection(GLProjectionType.GL_ORTHO_PROJECTION, @params, 6))
            {
                return;
            }
        }

        ClientDALib.Pipeline.SetOrtho(left, right, bottom, top, znear, zfar);
    }

    public static void glGetIntegerv(uint pname, global::System.Span<int> @params)
    {
        if (pname == GL_VIEWPORT)
        {
            @params[0] = viewportX;
            @params[1] = viewportY;
            @params[2] = viewportWidth;
            @params[3] = viewportHeight;
        }
    }

    public static void glFog(global::System.ReadOnlySpan<float> color, float start, float end)
    {
        byte r = ColorComponent(color[0]);
        byte g = ColorComponent(color[1]);
        byte b = ColorComponent(color[2]);

        uint fogw = 0;
        ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.FogW, out fogw);
        if (fogw == 0)
        {
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogNone);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogLinear);
        }
        else
        {
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogLinear);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogNone);
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.RangeFogEnable, 0u);
        }

        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, (uint)((0xff << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff)));
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, FloatToDWORD(start));
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, FloatToDWORD(end));
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 1u);
    }

    public static void glOrthoScreen()
    {
        glOrtho(0.0f, (float)screenWidth, (float)screenHeight, 0.0f, -1.0f, 1.0f);
    }

    public static void glViewportCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera, string? file, int line)
    {
        int x, y, width, height;
        if (camera != null)
        {
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            x = pane.X0;
            y = pane.Y0;
            width = pane.X1 - pane.X0 + 1;
            height = pane.Y1 - pane.Y0 + 1;
        }
        else
        {
            x = 0;
            y = 0;
            width = screenWidth;
            height = screenHeight;
        }

        glViewport(x, screenHeight - y - height, width, height, file, line);
    }

    public static void glWorldTransform(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform world)
    {
        if (camera != null)
        {
            gl.modelview = camera.InverseTransform * world;
        }
        else
        {
            gl.modelview = world;
        }

        uint viewspace = 1;
        if (ClientDALib.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint value) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewspace = value;
        }
        if (viewspace != 0)
        {
            global::Liberty.Rendering.PipelineExtensions.SetModelView(ClientDALib.Pipeline!, gl.modelview);
        }
        else
        {
            if (camera != null)
            {
                global::Liberty.Rendering.PipelineExtensions.SetView(ClientDALib.Pipeline!, camera.InverseTransform);
            }
            else
            {
                global::Liberty.Rendering.PipelineExtensions.SetView(ClientDALib.Pipeline!, Transform.Identity);
            }

            global::Liberty.Rendering.PipelineExtensions.SetWorld(ClientDALib.Pipeline!, world);
        }
    }

    public static void glBeginFlatDraw(in Transform transform)
    {
        glWorldTransform(null, transform);
        set_render_states(ClientDALib.Pipeline, flat_blend_states);
    }

    public static void glOrthoCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        glOrtho(0.0f, (float)(pane.X1 - pane.X0 + 1), (float)(pane.Y1 - pane.Y0 + 1), 0.0f, -1.0f, 1.0f);
    }

    public static void glPerspective(float fovy, float aspect, float znear, float zfar)
    {
        if (cacheProjection)
        {
            global::System.ReadOnlySpan<float> @params = stackalloc float[] { fovy, aspect, znear, zfar };
            if (!CacheProjection(GLProjectionType.GL_PERSPECTIVE_PROJECTION, @params, 4))
            {
                return;
            }
        }

        ClientDALib.Pipeline.SetPerspective(fovy, aspect, znear, zfar);
    }

    public static void glPerspectiveCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        glPerspective(camera.FovY, camera.Aspect, camera.ZNear, camera.ZFar);
    }

    public static void glCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        glPerspectiveCamera(camera);
        glWorldTransform(null, camera.InverseTransform);
    }

    public static void glMatrixMode(uint mode)
    {
    }

    public static void glPushProjection()
    {
        if (cacheProjection)
        {
            gl.saved_projection = gl.projection;
            global::System.Array.Copy(gl.projection_params, gl.saved_params, gl.saved_params.Length);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.GetProjection(ClientDALib.Pipeline!, out savedProjection);
        }
    }

    public static void glPopProjection()
    {
        if (cacheProjection)
        {
            if (gl.saved_projection == (int)GLProjectionType.GL_PERSPECTIVE_PROJECTION)
            {
                glPerspective(gl.saved_params[0], gl.saved_params[1], gl.saved_params[2], gl.saved_params[3]);
            }
            else if (gl.saved_projection == (int)GLProjectionType.GL_ORTHO_PROJECTION)
            {
                glOrtho(gl.saved_params[0], gl.saved_params[1], gl.saved_params[2], gl.saved_params[3], gl.saved_params[4], gl.saved_params[5]);
            }

            gl.saved_projection = (int)GLProjectionType.GL_NO_PROJECTION;
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetProjection(ClientDALib.Pipeline!, savedProjection);
        }
    }
}

internal static partial class OpenGL_cpp
{
    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
    public partial struct GLVertex
    {
        public float x;
        public float y;
        public float z;
        public uint color;
        public float u;
        public float v;
    }

    internal const uint GL_VERTEX_FORMAT = 322;
    internal const uint GL_MAX_VERTICES = 0x3000;
    internal const int GL_LOCAL_INDICES = 0x1000;
    internal const int GL_MAX_QUAD_INDICES = 2730;

    public enum GLProjectionType
    {
        GL_NO_PROJECTION = 0,
        GL_PERSPECTIVE_PROJECTION = 1,
        GL_ORTHO_PROJECTION = 2,
    }

    public partial class GLState
    {
        public GLState()
        {
            reset();
        }

        public void reset()
        {
            mode = unchecked((uint)-1);
            max_vertices = GL_MAX_VERTICES;
            vertex_count = 0;
            indexed = false;
            max_indices = GL_MAX_VERTICES;
            index_count = 0;
            modelview = Transform.Identity;
            src_blend = global::Liberty.Graphics.D3D8Values.BlendOne;
            dst_blend = global::Liberty.Graphics.D3D8Values.BlendOne;
            blend = 0;
            depth_test = true;
            depth_mask = 1;
            depth_func = global::Liberty.Graphics.D3D8Values.CompareLessEqual;
            texture_enabled = false;
            texture = 0;
            lighting = false;
            projection = (int)GLProjectionType.GL_NO_PROJECTION;
            saved_projection = (int)GLProjectionType.GL_NO_PROJECTION;
        }

        public uint mode;
        public uint color;
        public float u = 0.0f;
        public float v = 0.0f;
        public uint max_vertices;
        public uint vertex_count;
        public bool indexed;
        public uint max_indices;
        public uint index_count;
        internal GLVertex[] vertices = new GLVertex[12288];
        public ushort[] indices = new ushort[12288];
        public uint blend;
        public uint src_blend;
        public uint dst_blend;
        public bool depth_test;
        public uint depth_mask;
        public uint depth_func;
        public bool texture_enabled;
        public uint texture;
        public bool lighting;
        public Transform modelview = Transform.Identity;
        public int projection;
        public float[] projection_params = new float[6];
        public int saved_projection;
        public float[] saved_params = new float[6];
    }

    internal static GLState gl = new();
    internal static global::Liberty.Engine.Mathematics.Matrix4 savedProjection;
    internal static bool cacheProjection = true;
    internal static int projectionSkips = 0;
    internal static int projectionSets = 0;
    internal static int viewportX = 0;
    internal static int viewportY = 0;
    internal static int viewportWidth = 0;
    internal static int viewportHeight = 0;

    internal static void GLWarning(string? file, int line, string? text)
    {
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: GL: %s\n", file, line, text);
    }

    internal static byte ColorComponent(float component)
    {
        return ClampByte(FloatToInt(component * 255.0f));
    }

    internal static uint FloatToDWORD(float f)
    {
        uint value;
        value = global::System.BitConverter.SingleToUInt32Bits(f);
        return value;
    }

    internal static void ApplyTexture()
    {
        if (gl.texture_enabled)
        {
            if (ClientDALib.Pipeline.IsTexture(gl.texture) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                ClientDALib.Pipeline.SetTexture(0, gl.texture);
                ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
                set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
                set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
            }
            else
            {
                ClientDALib.Pipeline.SetTexture(0, 0);
                set_texture_stage_states(ClientDALib.Pipeline, 0, disabled_stage_states);
                gl.texture = 0;
            }
        }
        else
        {
            ClientDALib.Pipeline.SetTexture(0, 0);
            set_texture_stage_states(ClientDALib.Pipeline, 0, disabled_stage_states);
        }
    }

    internal static void ApplyDepth()
    {
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, gl.depth_func);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, gl.depth_test ? 1u : 0u);
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, gl.depth_mask);
    }

    internal static bool CacheProjection(GLProjectionType type, global::System.ReadOnlySpan<float> @params, int count)
    {
        bool changed = gl.projection != (int)type;
        for (int i = 0; i < count; i++)
        {
            changed = changed || gl.projection_params[i] != @params[i];
            gl.projection_params[i] = @params[i];
        }

        if (!changed)
        {
            projectionSkips++;
            return false;
        }

        projectionSets++;
        gl.projection = (int)type;
        return true;
    }
}
