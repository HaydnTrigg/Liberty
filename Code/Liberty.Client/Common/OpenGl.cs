namespace Liberty.Client.Common;

public static class OpenGl
{
    internal static float s_lastOverflowWarningTime = 0.0f;

    public static void Init()
    {
        s_state.Reset();
    }

    public static void FrameReset()
    {
        s_cacheProjection = !ClientConfig.IsOptionOn(ConfigOption.LikePetal);
    }

    public static void ClearColor(float r, float g, float b, float a)
    {
        uint color = (uint)(((ColorComponent(a) & 0xff) << 24) | ((ColorComponent(r) & 0xff) << 16) | ((ColorComponent(g) & 0xff) << 8) | (ColorComponent(b) & 0xff));
        RenderHost.Pipeline.SetPipelineState(global::Liberty.Graphics.PipelineState.ClearColor, color);
    }

    public static void Clear(bool color, bool depth)
    {
        RenderHost.Pipeline.SetDepthRange(0.0f, 1.0f);
        RenderHost.Pipeline.Clear(color, depth);
    }

    public static void SetViewport(int left, int bottom, int width, int height)
    {
        s_viewportX = left;
        s_viewportY = bottom;
        s_viewportWidth = width;
        s_viewportHeight = height;
        RenderHost.Pipeline.SetViewport(left, DisplayManager.ScreenHeight - bottom - height, width, height);
    }

    public static void Begin(PrimitiveMode mode)
    {
        s_state.Mode = mode;
        s_state.IndexCount = 0;
        if (!s_state.UsesCallerIndices)
        {
            s_state.VertexCount = 0;
        }
    }

    public static void End()
    {
        RenderHost.Pipeline.SetClipping(true);
        ApplyTexture();

        if (s_state.VertexCount > 0)
        {
            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);

            global::Liberty.Graphics.StateValue lighting;
            ushort[] indices = new ushort[LocalIndexCount];
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
            RenderHost.Pipeline.SetLighting(s_state.Lighting);
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, s_state.ModelView);

            switch (s_state.Mode)
            {
                case PrimitiveMode.Points:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.PointList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case PrimitiveMode.Lines:
                    if (s_state.UsesCallerIndices)
                    {
                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Files.PrimitiveType.LineList, VertexLayout, s_state._vertices, s_state.VertexCount, s_state.Indices, s_state.IndexCount);
                    }
                    else
                    {
                        RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.LineList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    }
                    break;

                case PrimitiveMode.LineStrip:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.LineStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case PrimitiveMode.LineLoop:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.LineStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    indices[0] = (ushort)(s_state.VertexCount - 1);
                    indices[1] = 0;
                    RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Files.PrimitiveType.LineList, VertexLayout, s_state._vertices, s_state.VertexCount, indices, 2);
                    break;

                case PrimitiveMode.Triangles:
                    if (s_state.UsesCallerIndices)
                    {
                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Files.PrimitiveType.TriangleList, VertexLayout, s_state._vertices, s_state.VertexCount, s_state.Indices, s_state.IndexCount);
                    }
                    else
                    {
                        RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.TriangleList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    }
                    break;

                case PrimitiveMode.TriangleStrip:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.TriangleStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case PrimitiveMode.Quads:
                    {
                        int count = (int)s_state.IndexCount;
                        if (count >= MaxQuadIndices)
                        {
                            count = MaxQuadIndices;
                        }

                        int triangleIndexCount = 0;
                        for (int quadIndex = 0; quadIndex + 3 < count; quadIndex += 4, triangleIndexCount += 6)
                        {
                            indices[triangleIndexCount + 0] = s_state.Indices[quadIndex + 0];
                            indices[triangleIndexCount + 1] = s_state.Indices[quadIndex + 1];
                            indices[triangleIndexCount + 2] = s_state.Indices[quadIndex + 2];
                            indices[triangleIndexCount + 3] = s_state.Indices[quadIndex + 0];
                            indices[triangleIndexCount + 4] = s_state.Indices[quadIndex + 2];
                            indices[triangleIndexCount + 5] = s_state.Indices[quadIndex + 3];
                        }

                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Files.PrimitiveType.TriangleList, VertexLayout, s_state._vertices, s_state.VertexCount, indices, (uint)triangleIndexCount);
                    }
                    break;

                case PrimitiveMode.TriangleFan:
                case PrimitiveMode.Polygon:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Files.PrimitiveType.TriangleFan, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                default:
                    GameLog.Warning($"GL: End with an invalid vertex mode ({s_state.Mode?.ToString() ?? "none"})");
                    break;
            }

            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        }

        s_state.Mode = null;
        s_state.VertexCount = 0;
        s_state.IndexCount = 0;
        s_state.UsesCallerIndices = false;
        s_state.TextureEnabled = false;
        s_state.Texture = 0;
        RenderHost.Pipeline.SetTexture(0, 0);
    }

    public static void Color3ub(byte r, byte g, byte b)
    {
        s_state.Color = (uint)((0xff << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff));
    }

    public static void Color3ubv(global::System.ReadOnlySpan<byte> rgb)
    {
        s_state.Color = (uint)((0xff << 24) | ((rgb[0] & 0xff) << 16) | ((rgb[1] & 0xff) << 8) | (rgb[2] & 0xff));
    }

    public static void Color3f(float r, float g, float b)
    {
        byte blueByte = ColorComponent(b);
        byte greenByte = ColorComponent(g);
        byte redByte = ColorComponent(r);
        Color3ub(redByte, greenByte, blueByte);
    }

    public static void Color4ub(byte r, byte g, byte b, byte a)
    {
        s_state.Color = (uint)(((a & 0xff) << 24) | ((r & 0xff) << 16) | ((g & 0xff) << 8) | (b & 0xff));
    }

    public static void Color4ubv(global::System.ReadOnlySpan<byte> rgba)
    {
        s_state.Color = (uint)(((rgba[3] & 0xff) << 24) | ((rgba[0] & 0xff) << 16) | ((rgba[1] & 0xff) << 8) | (rgba[2] & 0xff));
    }

    public static void Color4f(float r, float g, float b, float a)
    {
        byte alphaByte = ColorComponent(a);
        byte blueByte = ColorComponent(b);
        byte greenByte = ColorComponent(g);
        byte redByte = ColorComponent(r);
        Color4ub(redByte, greenByte, blueByte, alphaByte);
    }

    public static void TexCoord2f(float u, float v)
    {
        s_state.U = u;
        s_state.V = v;
    }

    public static void Vertex3f(float x, float y, float z)
    {
        if (s_state.IndexCount < s_state.MaxIndices && s_state.VertexCount < s_state.MaxVertices)
        {
            s_state.Indices[s_state.IndexCount++] = (ushort)s_state.VertexCount;
            ref Vertex vertex = ref s_state._vertices[s_state.VertexCount++];
            vertex.X = x;
            vertex.Y = y;
            vertex.Z = z;
            vertex.Color = s_state.Color;
            vertex.U = s_state.U;
            vertex.V = s_state.V;
            return;
        }

        float now = (float)FrameTiming.GetTotalTime();
        if (now - s_lastOverflowWarningTime > 1.0f)
        {
            s_lastOverflowWarningTime = now;
            GameLog.Warning("GL: Vertex3f overflow");
        }
    }

    public static void Vertex3fv(in Vector point)
    {
        Vertex3f(point.X, point.Y, point.Z);
    }

    public static void Enable(GlCapability capability)
    {
        switch (capability)
        {
            case GlCapability.CullFace:
                RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.Clockwise);
                break;

            case GlCapability.Lighting:
                s_state.Lighting = true;
                break;

            case GlCapability.DepthTest:
                s_state.DepthTest = true;
                ApplyDepth();
                break;

            case GlCapability.Blend:
                s_state.BlendEnable = true;
                RenderHost.Pipeline.SetAlphaBlendEnable(true);
                break;

            case GlCapability.Texture2D:
                s_state.TextureEnabled = true;
                break;

            default:
                GameLog.Warning("GL: Enable - invalid");
                break;
        }
    }

    public static void Disable(GlCapability capability)
    {
        switch (capability)
        {
            case GlCapability.CullFace:
                RenderHost.Pipeline.SetCullMode(global::Liberty.Graphics.CullMode.None);
                break;

            case GlCapability.Lighting:
                s_state.Lighting = false;
                break;

            case GlCapability.Fog:
                RenderHost.Pipeline.SetFogEnable(false);
                RenderHost.Pipeline.SetFogTableMode(global::Liberty.Files.FogMode.None);
                RenderHost.Pipeline.SetFogVertexMode(global::Liberty.Files.FogMode.None);
                RenderHost.Pipeline.SetFogColor(0u);
                RenderHost.Pipeline.SetFogStart(0.0f);
                RenderHost.Pipeline.SetFogEnd(0.0f);
                RenderHost.Pipeline.SetFogDensity(0.0f);
                break;

            case GlCapability.DepthTest:
                s_state.DepthTest = false;
                ApplyDepth();
                break;

            case GlCapability.Blend:
                s_state.BlendEnable = false;
                RenderHost.Pipeline.SetAlphaBlendEnable(false);
                break;

            case GlCapability.Texture2D:
                s_state.TextureEnabled = false;
                RenderHost.Pipeline.SetTexture(0, 0);
                break;

            default:
                GameLog.Warning("GL: Disable - invalid");
                break;
        }
    }

    public static void BindTexture(uint texture)
    {
        s_state.Texture = texture;
        s_state.TextureEnabled = true;
    }

    public static void BlendFunction(global::Liberty.Graphics.BlendFactor source, global::Liberty.Graphics.BlendFactor destination)
    {
        s_state.SourceBlend = source;
        s_state.DestinationBlend = destination;
        RenderHost.Pipeline.SetSourceBlend(s_state.SourceBlend);
        RenderHost.Pipeline.SetDestinationBlend(s_state.DestinationBlend);
        RenderHost.Pipeline.SetAlphaBlendEnable(s_state.BlendEnable);
    }

    public static void DepthFunction(global::Liberty.Graphics.CompareFunction function)
    {
        s_state.DepthFunction = function;
        ApplyDepth();
    }

    public static void DepthMask(bool write)
    {
        s_state.DepthWrite = write;
        ApplyDepth();
    }

    public static void Ortho(float left, float right, float bottom, float top, float nearPlane, float farPlane)
    {
        Transform identity = Transform.Identity;
        s_state.ModelView = identity;

        uint viewSpaceLights = 1;
        if (RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint queried) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewSpaceLights = queried;
        }
        if (viewSpaceLights != 0)
        {
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, identity);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetWorld(RenderHost.Pipeline, identity);
            global::Liberty.Rendering.PipelineExtensions.SetView(RenderHost.Pipeline, identity);
        }

        if (s_cacheProjection)
        {
            global::System.ReadOnlySpan<float> parameters = stackalloc float[] { left, right, bottom, top, nearPlane, farPlane };
            if (!CacheProjection(ProjectionType.Ortho, parameters, 6))
            {
                return;
            }
        }

        RenderHost.Pipeline.SetOrthographic(left, right, bottom, top, nearPlane, farPlane);
    }

    public static void GetViewport(global::System.Span<int> viewport)
    {
        viewport[0] = s_viewportX;
        viewport[1] = s_viewportY;
        viewport[2] = s_viewportWidth;
        viewport[3] = s_viewportHeight;
    }

    public static void SetFog(global::System.ReadOnlySpan<float> color, float start, float end)
    {
        byte red = ColorComponent(color[0]);
        byte green = ColorComponent(color[1]);
        byte blue = ColorComponent(color[2]);

        uint fogPerPixel = 0;
        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.FogW, out fogPerPixel);
        if (fogPerPixel == 0)
        {
            RenderHost.Pipeline.SetFogTableMode(global::Liberty.Files.FogMode.None);
            RenderHost.Pipeline.SetFogVertexMode(global::Liberty.Files.FogMode.Linear);
        }
        else
        {
            RenderHost.Pipeline.SetFogTableMode(global::Liberty.Files.FogMode.Linear);
            RenderHost.Pipeline.SetFogVertexMode(global::Liberty.Files.FogMode.None);
            RenderHost.Pipeline.SetRangeFogEnable(false);
        }

        RenderHost.Pipeline.SetFogColor((uint)((0xff << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff)));
        RenderHost.Pipeline.SetFogStart(start);
        RenderHost.Pipeline.SetFogEnd(end);
        RenderHost.Pipeline.SetFogEnable(true);
    }

    public static void OrthoScreen()
    {
        Ortho(0.0f, (float)DisplayManager.ScreenWidth, (float)DisplayManager.ScreenHeight, 0.0f, -1.0f, 1.0f);
    }

    public static void SetViewportToCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        int left, top, width, height;
        if (camera != null)
        {
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            left = pane.Left;
            top = pane.Top;
            width = pane.Right - pane.Left + 1;
            height = pane.Bottom - pane.Top + 1;
        }
        else
        {
            left = 0;
            top = 0;
            width = DisplayManager.ScreenWidth;
            height = DisplayManager.ScreenHeight;
        }

        SetViewport(left, DisplayManager.ScreenHeight - top - height, width, height);
    }

    public static void WorldTransform(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Transform world)
    {
        if (camera != null)
        {
            s_state.ModelView = camera.InverseTransform * world;
        }
        else
        {
            s_state.ModelView = world;
        }

        uint viewSpaceLights = 1;
        if (RenderHost.Pipeline.GetPipelineState(global::Liberty.Graphics.PipelineState.ViewSpaceLights, out uint queried) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            viewSpaceLights = queried;
        }
        if (viewSpaceLights != 0)
        {
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, s_state.ModelView);
        }
        else
        {
            if (camera != null)
            {
                global::Liberty.Rendering.PipelineExtensions.SetView(RenderHost.Pipeline, camera.InverseTransform);
            }
            else
            {
                global::Liberty.Rendering.PipelineExtensions.SetView(RenderHost.Pipeline, Transform.Identity);
            }

            global::Liberty.Rendering.PipelineExtensions.SetWorld(RenderHost.Pipeline, world);
        }
    }

    public static void BeginFlatDraw(in Transform transform)
    {
        WorldTransform(null, transform);
        RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.FlatBlend);
    }

    public static void OrthoCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = Require(camera).Pane;
        Ortho(0.0f, (float)(pane.Right - pane.Left + 1), (float)(pane.Bottom - pane.Top + 1), 0.0f, -1.0f, 1.0f);
    }

    public static void Perspective(float fovY, float aspect, float nearPlane, float farPlane)
    {
        if (s_cacheProjection)
        {
            global::System.ReadOnlySpan<float> parameters = stackalloc float[] { fovY, aspect, nearPlane, farPlane };
            if (!CacheProjection(ProjectionType.Perspective, parameters, 4))
            {
                return;
            }
        }

        RenderHost.Pipeline.SetPerspective(fovY, aspect, nearPlane, farPlane);
    }

    public static void PerspectiveCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        global::Liberty.Engine.Cameras.IRenderCamera drawn = Require(camera);
        Perspective(drawn.FovY, drawn.Aspect, drawn.ZNear, drawn.ZFar);
    }

    public static void SetCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        PerspectiveCamera(camera);
        WorldTransform(null, Require(camera).InverseTransform);
    }

    public static void PushProjection()
    {
        if (s_cacheProjection)
        {
            s_state.SavedProjection = s_state.CachedProjection;
            global::System.Array.Copy(s_state.CachedProjectionParameters, s_state.SavedProjectionParameters, s_state.SavedProjectionParameters.Length);
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.GetProjection(RenderHost.Pipeline, out s_savedProjection);
        }
    }

    public static void PopProjection()
    {
        if (s_cacheProjection)
        {
            if (s_state.SavedProjection == ProjectionType.Perspective)
            {
                Perspective(s_state.SavedProjectionParameters[0], s_state.SavedProjectionParameters[1], s_state.SavedProjectionParameters[2], s_state.SavedProjectionParameters[3]);
            }
            else if (s_state.SavedProjection == ProjectionType.Ortho)
            {
                Ortho(s_state.SavedProjectionParameters[0], s_state.SavedProjectionParameters[1], s_state.SavedProjectionParameters[2], s_state.SavedProjectionParameters[3], s_state.SavedProjectionParameters[4], s_state.SavedProjectionParameters[5]);
            }

            s_state.SavedProjection = ProjectionType.None;
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetProjection(RenderHost.Pipeline, s_savedProjection);
        }
    }


    [global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential)]
    public struct Vertex
    {
        public float X;
        public float Y;
        public float Z;
        public uint Color;
        public float U;
        public float V;
    }

    internal const global::Liberty.Platform.VertexFormat VertexLayout = global::Liberty.Platform.VertexFormat.Xyz | global::Liberty.Platform.VertexFormat.Diffuse | global::Liberty.Platform.VertexFormat.Texture1;
    internal const uint VertexCapacity = 0x3000;
    internal const int LocalIndexCount = 0x1000;
    internal const int MaxQuadIndices = 2730;

    public enum ProjectionType
    {
        None,
        Perspective,
        Ortho,
    }

    public class LayerState
    {
        public LayerState()
        {
            Reset();
        }

        public void Reset()
        {
            Mode = null;
            MaxVertices = VertexCapacity;
            VertexCount = 0;
            UsesCallerIndices = false;
            MaxIndices = VertexCapacity;
            IndexCount = 0;
            ModelView = Transform.Identity;
            SourceBlend = global::Liberty.Graphics.BlendFactor.One;
            DestinationBlend = global::Liberty.Graphics.BlendFactor.One;
            BlendEnable = false;
            DepthTest = true;
            DepthWrite = true;
            DepthFunction = global::Liberty.Graphics.CompareFunction.LessEqual;
            TextureEnabled = false;
            Texture = 0;
            Lighting = false;
            CachedProjection = ProjectionType.None;
            SavedProjection = ProjectionType.None;
        }

        public PrimitiveMode? Mode;
        public uint Color;
        public float U = 0.0f;
        public float V = 0.0f;
        public uint MaxVertices;
        public uint VertexCount;
        public bool UsesCallerIndices;
        public uint MaxIndices;
        public uint IndexCount;
        internal Vertex[] _vertices = new Vertex[12288];
        public ushort[] Indices = new ushort[12288];
        public bool BlendEnable;
        public global::Liberty.Graphics.BlendFactor SourceBlend;
        public global::Liberty.Graphics.BlendFactor DestinationBlend;
        public bool DepthTest;
        public bool DepthWrite;
        public global::Liberty.Graphics.CompareFunction DepthFunction;
        public bool TextureEnabled;
        public uint Texture;
        public bool Lighting;
        public Transform ModelView = Transform.Identity;
        public ProjectionType CachedProjection;
        public float[] CachedProjectionParameters = new float[6];
        public ProjectionType SavedProjection;
        public float[] SavedProjectionParameters = new float[6];
    }

    internal static LayerState s_state = new();
    internal static global::Liberty.Engine.Mathematics.Matrix4 s_savedProjection;
    internal static bool s_cacheProjection = true;
    internal static int s_viewportX = 0;
    internal static int s_viewportY = 0;
    internal static int s_viewportWidth = 0;
    internal static int s_viewportHeight = 0;

    internal static byte ColorComponent(float component)
    {
        return Rgba.ClampByte(FloatToInt(component * 255.0f));
    }

    internal static uint FloatBits(float number)
    {
        uint bits;
        bits = global::System.BitConverter.SingleToUInt32Bits(number);
        return bits;
    }

    internal static void ApplyTexture()
    {
        if (s_state.TextureEnabled)
        {
            if (RenderHost.Pipeline.IsTexture(s_state.Texture) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                RenderHost.Pipeline.SetTexture(0, s_state.Texture);
                RenderHost.Pipeline.SetTextureCoordinateIndex(0, 0);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
            }
            else
            {
                RenderHost.Pipeline.SetTexture(0, 0);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);
                s_state.Texture = 0;
            }
        }
        else
        {
            RenderHost.Pipeline.SetTexture(0, 0);
            RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.DisabledStage);
        }
    }

    internal static void ApplyDepth()
    {
        RenderHost.Pipeline.SetZFunction(s_state.DepthFunction);
        RenderHost.Pipeline.SetZEnable(s_state.DepthTest);
        RenderHost.Pipeline.SetZWriteEnable(s_state.DepthWrite);
    }

    internal static bool CacheProjection(ProjectionType type, global::System.ReadOnlySpan<float> parameters, int count)
    {
        bool changed = s_state.CachedProjection != type;
        for (int parameterIndex = 0; parameterIndex < count; parameterIndex++)
        {
            changed = changed || s_state.CachedProjectionParameters[parameterIndex] != parameters[parameterIndex];
            s_state.CachedProjectionParameters[parameterIndex] = parameters[parameterIndex];
        }

        if (!changed)
        {
            return false;
        }

        s_state.CachedProjection = type;
        return true;
    }
}
