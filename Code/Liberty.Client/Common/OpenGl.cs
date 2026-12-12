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

    public static void Clear(global::Liberty.Graphics.ClearFlags flags)
    {
        RenderHost.Pipeline.SetDepthRange(0.0f, 1.0f);
        RenderHost.Pipeline.Clear(flags, null);
    }

    public static void SetViewport(int left, int bottom, int width, int height)
    {
        s_viewportX = left;
        s_viewportY = bottom;
        s_viewportWidth = width;
        s_viewportHeight = height;
        RenderHost.Pipeline.SetViewport(left, DisplayManager.ScreenHeight - bottom - height, width, height);
    }

    public static void Begin(uint mode)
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
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Clipping, 1u);
        ApplyTexture();

        if (s_state.VertexCount > 0)
        {
            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.VertexColor);

            uint lighting;
            ushort[] indices = new ushort[LocalIndexCount];
            RenderHost.Pipeline.GetRenderState(global::Liberty.Graphics.RenderState.Lighting, out lighting);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, s_state.Lighting ? 1u : 0u);
            global::Liberty.Rendering.PipelineExtensions.SetModelView(RenderHost.Pipeline, s_state.ModelView);

            switch (s_state.Mode)
            {
                case Points:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitivePointList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case Lines:
                    if (s_state.UsesCallerIndices)
                    {
                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, VertexLayout, s_state._vertices, s_state.VertexCount, s_state.Indices, s_state.IndexCount);
                    }
                    else
                    {
                        RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    }
                    break;

                case LineStrip:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case LineLoop:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    indices[0] = (ushort)(s_state.VertexCount - 1);
                    indices[1] = 0;
                    RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveLineList, VertexLayout, s_state._vertices, s_state.VertexCount, indices, 2);
                    break;

                case Triangles:
                    if (s_state.UsesCallerIndices)
                    {
                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, VertexLayout, s_state._vertices, s_state.VertexCount, s_state.Indices, s_state.IndexCount);
                    }
                    else
                    {
                        RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, VertexLayout, s_state._vertices, s_state.VertexCount);
                    }
                    break;

                case TriangleStrip:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleStrip, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                case Quads:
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

                        RenderHost.Pipeline.DrawIndexed<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, VertexLayout, s_state._vertices, s_state.VertexCount, indices, (uint)triangleIndexCount);
                    }
                    break;

                case TriangleFan:
                case Polygon:
                    RenderHost.Pipeline.Draw<Vertex>(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleFan, VertexLayout, s_state._vertices, s_state.VertexCount);
                    break;

                default:
                    GameLog.Warning($"GL: End with an invalid vertex mode (0x{s_state.Mode:X})");
                    break;
            }

            RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.NoVertexColor);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, lighting);
        }

        s_state.Mode = unchecked((uint)-1);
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

    public static void Enable(uint capability)
    {
        switch (capability)
        {
            case CullFace:
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
                break;

            case Lighting:
                s_state.Lighting = true;
                break;

            case DepthTest:
                s_state.DepthTest = true;
                ApplyDepth();
                break;

            case Blend:
                s_state.BlendEnable = 1;
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1u);
                break;

            case Texture2D:
                s_state.TextureEnabled = true;
                break;

            default:
                GameLog.Warning("GL: Enable - invalid");
                break;
        }
    }

    public static void Disable(uint capability)
    {
        switch (capability)
        {
            case CullFace:
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
                break;

            case Lighting:
                s_state.Lighting = false;
                break;

            case Fog:
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogNone);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogNone);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, 0u);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogDensity, 0u);
                break;

            case DepthTest:
                s_state.DepthTest = false;
                ApplyDepth();
                break;

            case Blend:
                s_state.BlendEnable = 0;
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
                break;

            case Texture2D:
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

    public static void BlendFunction(uint source, uint destination)
    {
        s_state.SourceBlend = source;
        s_state.DestinationBlend = destination;
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.SourceBlend, s_state.SourceBlend);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.DestinationBlend, s_state.DestinationBlend);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, s_state.BlendEnable);
    }

    public static void DepthFunction(uint function)
    {
        s_state.DepthFunction = function;
        ApplyDepth();
    }

    public static void DepthMask(uint write)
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

    public static void GetIntegerv(uint parameterName, global::System.Span<int> parameters)
    {
        if (parameterName == Viewport)
        {
            parameters[0] = s_viewportX;
            parameters[1] = s_viewportY;
            parameters[2] = s_viewportWidth;
            parameters[3] = s_viewportHeight;
        }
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
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogNone);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogLinear);
        }
        else
        {
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, global::Liberty.Graphics.D3D8Values.FogLinear);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, global::Liberty.Graphics.D3D8Values.FogNone);
            RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.RangeFogEnable, 0u);
        }

        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, (uint)((0xff << 24) | ((red & 0xff) << 16) | ((green & 0xff) << 8) | (blue & 0xff)));
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, FloatBits(start));
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, FloatBits(end));
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, 1u);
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
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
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
        Perspective(camera.FovY, camera.Aspect, camera.ZNear, camera.ZFar);
    }

    public static void SetCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        PerspectiveCamera(camera);
        WorldTransform(null, camera.InverseTransform);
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
            if (s_state.SavedProjection == (int)ProjectionType.Perspective)
            {
                Perspective(s_state.SavedProjectionParameters[0], s_state.SavedProjectionParameters[1], s_state.SavedProjectionParameters[2], s_state.SavedProjectionParameters[3]);
            }
            else if (s_state.SavedProjection == (int)ProjectionType.Ortho)
            {
                Ortho(s_state.SavedProjectionParameters[0], s_state.SavedProjectionParameters[1], s_state.SavedProjectionParameters[2], s_state.SavedProjectionParameters[3], s_state.SavedProjectionParameters[4], s_state.SavedProjectionParameters[5]);
            }

            s_state.SavedProjection = (int)ProjectionType.None;
        }
        else
        {
            global::Liberty.Rendering.PipelineExtensions.SetProjection(RenderHost.Pipeline, s_savedProjection);
        }
    }

    public const uint Points = 1;
    public const uint Lines = 2;
    public const uint LineStrip = 3;
    public const uint Triangles = 4;
    public const uint TriangleStrip = 5;
    public const uint TriangleFan = 6;
    public const uint LineLoop = 7;
    public const uint Quads = 8;
    public const uint Polygon = 9;
    public const uint One = 2;
    public const uint SourceAlpha = 5;
    public const uint OneMinusSourceAlpha = 6;
    public const uint CullFace = 0x0B44;
    public const uint Lighting = 0x0B50;
    public const uint Fog = 0x0B60;
    public const uint DepthTest = 0x0B71;
    public const uint Viewport = 0x0BA2;
    public const uint Blend = 0x0BE2;
    public const uint Texture2D = 0x0DE1;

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

    internal const global::Liberty.Graphics.VertexFormat VertexLayout = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse | global::Liberty.Graphics.VertexFormat.Texture1;
    internal const uint VertexCapacity = 0x3000;
    internal const int LocalIndexCount = 0x1000;
    internal const int MaxQuadIndices = 2730;

    public enum ProjectionType
    {
        None = 0,
        Perspective = 1,
        Ortho = 2,
    }

    public class LayerState
    {
        public LayerState()
        {
            Reset();
        }

        public void Reset()
        {
            Mode = unchecked((uint)-1);
            MaxVertices = VertexCapacity;
            VertexCount = 0;
            UsesCallerIndices = false;
            MaxIndices = VertexCapacity;
            IndexCount = 0;
            ModelView = Transform.Identity;
            SourceBlend = global::Liberty.Graphics.D3D8Values.BlendOne;
            DestinationBlend = global::Liberty.Graphics.D3D8Values.BlendOne;
            BlendEnable = 0;
            DepthTest = true;
            DepthWrite = 1;
            DepthFunction = global::Liberty.Graphics.D3D8Values.CompareLessEqual;
            TextureEnabled = false;
            Texture = 0;
            Lighting = false;
            CachedProjection = (int)ProjectionType.None;
            SavedProjection = (int)ProjectionType.None;
        }

        public uint Mode;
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
        public uint BlendEnable;
        public uint SourceBlend;
        public uint DestinationBlend;
        public bool DepthTest;
        public uint DepthWrite;
        public uint DepthFunction;
        public bool TextureEnabled;
        public uint Texture;
        public bool Lighting;
        public Transform ModelView = Transform.Identity;
        public int CachedProjection;
        public float[] CachedProjectionParameters = new float[6];
        public int SavedProjection;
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
                RenderHost.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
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
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, s_state.DepthFunction);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, s_state.DepthTest ? 1u : 0u);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, s_state.DepthWrite);
    }

    internal static bool CacheProjection(ProjectionType type, global::System.ReadOnlySpan<float> parameters, int count)
    {
        bool changed = s_state.CachedProjection != (int)type;
        for (int parameterIndex = 0; parameterIndex < count; parameterIndex++)
        {
            changed = changed || s_state.CachedProjectionParameters[parameterIndex] != parameters[parameterIndex];
            s_state.CachedProjectionParameters[parameterIndex] = parameters[parameterIndex];
        }

        if (!changed)
        {
            return false;
        }

        s_state.CachedProjection = (int)type;
        return true;
    }
}
