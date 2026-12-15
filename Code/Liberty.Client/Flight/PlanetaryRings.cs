using System;
using System.Collections.Generic;
using Liberty.Client.Common;

using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Flight;

public static class PlanetaryRings
{
    public class Piece
    {
        public int FirstSegment;
        public int LastSegment;
        public Vector Center;
        public float Radius;
    }

    public class PlanetRing : Universe.ZoneImmersion, IPlanetRing
    {
        public ShapeMap Shapes = new();
        public Universe.Zone? Zone;
        public int SegmentCount;
        public float TransitionDistance;
        public int VertexCount;
        public Vector[] Vertices = [];
        public int PieceCount;
        public PlanetaryRings.Piece[] Pieces = [];
        public Vector Color;
        public float Opacity;
        public Shape? Shape;
        public Shape? DetailShape;
        public float DetailTileV;
        public int DetailTileU;
        public List<RingClouds> Clouds = [];
        public float CameraImmersion;
        public bool Loaded;

        internal static MultiTexturePrimitiveBuilder s_builder = new();
        internal const StringId TextureDetailOption = (StringId)1624;

        internal static int WrapVertex(int index, int count)
        {
            return index >= count ? index - count : index;
        }

        public PlanetRing()
        {
            Loaded = false;
            Zone = null;
            CameraImmersion = 0.0f;
            VertexCount = 0;
            Vertices = [];
            PieceCount = 0;
            Pieces = [];
            SegmentCount = 32;
            TransitionDistance = 150.0f;
            DetailTileV = 10.0f;
            DetailTileU = 2;
            Color = new Vector(1.0f, 1.0f, 1.0f);
            Opacity = 1.0f;
            Shape = null;
            DetailShape = null;
        }

        public void Delete()
        {
            Unload();
            Shapes.Clear();
        }

        public void Load(string? file, string? zoneName)
        {
            if (Loaded)
            {
                Unload();
            }

            Zone = Universe.GetZone(zoneName);

            Opacity = 1.0f;
            Shape = null;
            DetailShape = null;
            SegmentCount = 32;
            TransitionDistance = 150.0f;

            IniFileReader ini = new();
            string path = "";
            GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);
            if (ini.Open(path))
            {
                while (ini.ReadHeader())
                {
                    if (ini.IsHeader("TexturePanels"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("file"))
                            {
                                Shapes.Load(GamePaths.GetFullFileName(ini.GetValueString()), null);
                            }
                        }
                    }
                    else if (ini.IsHeader("Exterior"))
                    {
                        while (ini.ReadValue())
                        {
                            if (ini.IsValue("color"))
                            {
                                Color = ini.GetVector() / 255.0f;
                            }
                            else if (ini.IsValue("shape"))
                            {
                                Shape = Shapes.FindShape(ini.GetValueString());
                                if (Shape == null)
                                {
                                    GameLog.Error($"shape \"{ini.GetValueString()}\" not found for planet rings");
                                }
                            }
                            else if (ini.IsValue("detail_shape"))
                            {
                                DetailShape = Shapes.FindShape(ini.GetValueString());
                                if (DetailShape == null)
                                {
                                    GameLog.Error($"shape \"{ini.GetValueString()}\" not found for planet rings");
                                }
                            }
                            else if (ini.IsValue("detail_tile"))
                            {
                                DetailTileV = ini.GetValueFloat(0);
                                DetailTileU = FloatToInt(ini.GetValueFloat(1));
                            }
                            else if (ini.IsValue("opacity"))
                            {
                                Opacity = ini.GetValueFloat(0);
                            }
                            else if (ini.IsValue("num_segments"))
                            {
                                SegmentCount = FloatToInt(ini.GetValueFloat(0));
                            }
                            else if (ini.IsValue("transition_dist"))
                            {
                                TransitionDistance = ini.GetValueFloat(0);
                            }
                        }
                    }
                    else if (ini.IsHeader("Clouds"))
                    {
                        RingClouds clouds = new RingClouds();
                        clouds.Load(ini, Shapes);
                        clouds.Owner = this;
                        clouds.FullAlphaFogAmount = 0.5f;
                        clouds.AllPuffsFogAmount = 0.9f;
                        clouds.SpawnAnywhereFogAmount = 1.1f;
                        Clouds.Add(clouds);
                    }
                }
            }

            Loaded = true;
            if (Zone == null)
            {
                GameLog.Error("planet ring must have zone");
                return;
            }

            float outer = Zone.GetSize().X;
            float inner = Zone.GetSize().Y;
            float step = (float)(2.0 * MathConstants.Pi / SegmentCount);
            float angle = 0.0f;

            VertexCount = SegmentCount * 2;
            Vertices = new Vector[VertexCount];
            PieceCount = 8;
            Pieces = Arrays.New<PlanetaryRings.Piece>(PieceCount);

            Transform zoneTransform = Zone.GetTransform();
            for (int segmentIndex = 0; segmentIndex < SegmentCount; segmentIndex++)
            {
                float sine = global::System.MathF.Sin(angle);
                float cosine = global::System.MathF.Cos(angle);
                Vertices[WrapVertex(2 * segmentIndex, VertexCount)] = zoneTransform.RotateTranslate(new Vector(sine * outer, 0.0f, cosine * outer));
                Vertices[WrapVertex(2 * segmentIndex + 1, VertexCount)] = zoneTransform.RotateTranslate(new Vector(sine * inner, 0.0f, cosine * inner));
                angle += step;
            }

            float segmentsPerPiece = (float)SegmentCount / PieceCount;
            float end = 0.0f;
            int first = 0;
            for (int pieceIndex = 0; pieceIndex < PieceCount; pieceIndex++)
            {
                end += segmentsPerPiece;
                Pieces[pieceIndex].FirstSegment = first;
                first = FloatToInt(0.0001f + end);
                Pieces[pieceIndex].LastSegment = first;

                Vector low = default;
                Vector high = default;
                int firstVertex = 2 * Pieces[pieceIndex].FirstSegment;
                int lastVertex = 2 * Pieces[pieceIndex].LastSegment + 1;
                for (int vertexIndex = firstVertex; vertexIndex <= lastVertex; vertexIndex++)
                {
                    ref readonly Vector vertex = ref Vertices[WrapVertex(vertexIndex, VertexCount)];
                    if (vertexIndex == firstVertex)
                    {
                        low = high = vertex;
                    }
                    if (vertex.X < low.X)
                    {
                        low.X = vertex.X;
                    }
                    else if (vertex.X > high.X)
                    {
                        high.X = vertex.X;
                    }
                    if (vertex.Y < low.Y)
                    {
                        low.Y = vertex.Y;
                    }
                    else if (vertex.Y > high.Y)
                    {
                        high.Y = vertex.Y;
                    }
                    if (vertex.Z < low.Z)
                    {
                        low.Z = vertex.Z;
                    }
                    else if (vertex.Z > high.Z)
                    {
                        high.Z = vertex.Z;
                    }
                }

                Vector center = new Vector((high.X + low.X) * 0.5f, (high.Y + low.Y) * 0.5f, (high.Z + low.Z) * 0.5f);
                Pieces[pieceIndex].Center = center;
                Pieces[pieceIndex].Radius = (high - center).Magnitude();
            }

            PerformanceOptions.CallbackClass? textureDetail = PerformanceOptions.FindCallback(TextureDetailOption);
            if (textureDetail != null && !(textureDetail.Applied >= 0.4f))
            {
                DetailShape = null;
            }

            if (Shape != null && RenderHost.Pipeline.IsTexture(Shape.GetPipelineHandle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                Shape = null;
            }
            if (DetailShape != null && RenderHost.Pipeline.IsTexture(DetailShape.GetPipelineHandle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                DetailShape = null;
            }

            if (Shape != null || DetailShape != null)
            {
                SetTextures();
                if (RenderHost.Pipeline.VerifyState() < global::Liberty.Graphics.GraphicsResult.Ok && DetailShape != null)
                {
                    DetailShape = null;
                    SetTextures();
                    if (RenderHost.Pipeline.VerifyState() < global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        Shape = null;
                    }
                }
                if (DetailShape == null)
                {
                    Opacity *= 0.5f;
                }
            }
        }

        public void Unload()
        {
            if (Loaded)
            {
                foreach (RingClouds? clouds in Clouds)
                {
                    clouds?.Delete();
                }
                Clouds.Clear();

                VertexCount = 0;
                Vertices = [];
                PieceCount = 0;
                Pieces = [];
                Shapes.Unload();
                Zone = null;
                Loaded = false;
            }
        }

        public void Update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float seconds)
        {
            ArgumentNullException.ThrowIfNull(camera);
            Vector position = camera.Position;
            CameraImmersion = GetImmersion(position);
            foreach (RingClouds? clouds in Clouds)
            {
                clouds.Update(camera, seconds, CameraImmersion, null);
            }
        }

        [MemberNotNullWhen(true, nameof(Shape))]
        public bool SetTextures()
        {
            if (DetailShape != null && Shape != null)
            {
                RenderHost.Pipeline.SetTexture(0, Shape.GetPipelineHandle(0));
                RenderHost.Pipeline.SetTextureCoordinateIndex(0, 0);
                RenderHost.Pipeline.SetTexture(1, DetailShape.GetPipelineHandle(0));
                RenderHost.Pipeline.SetTextureCoordinateIndex(1, 1);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.Modulate2xStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 2, RenderStateLists.DisabledStage);
                RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.UnlitTranslucent);
                RenderHost.Pipeline.VerifyState();
                return true;
            }

            if (Shape != null)
            {
                RenderHost.Pipeline.SetTexture(0, Shape.GetPipelineHandle(0));
                RenderHost.Pipeline.SetTextureCoordinateIndex(0, 0);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 0, RenderStateLists.ModulateStage);
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
                RenderStateLists.Apply(RenderHost.Pipeline, RenderStateLists.UnlitTranslucent);
                return true;
            }

            return false;
        }

        public void DrawPiece(global::Liberty.Engine.Cameras.IRenderCamera camera, int piece)
        {
            if (!Loaded || piece < 0 || piece >= PieceCount)
            {
                return;
            }

            using global::Liberty.Graphics.ScopedRenderState cull = global::Liberty.Graphics.ScopedRenderState.SetCullMode(RenderHost.Pipeline, global::Liberty.Graphics.CullMode.None);
            using global::Liberty.Graphics.ScopedRenderState depthWrite = global::Liberty.Graphics.ScopedRenderState.SetZWriteEnable(RenderHost.Pipeline, false);
            using global::Liberty.Graphics.ScopedRenderState depthFunction = global::Liberty.Graphics.ScopedRenderState.SetZFunction(RenderHost.Pipeline, global::Liberty.Graphics.CompareFunction.LessEqual);

            new ScopedTextureClamp().Destruct();

            Transform world = Transform.Identity;
            OpenGl.WorldTransform(camera, world);

            if (!SetTextures())
            {
                return;
            }

            PlanetaryRings.Piece bandPiece = Pieces[piece];
            s_builder.SetPipeline(RenderHost.Pipeline);
            s_builder.Begin(PrimitiveMode.TriangleStrip);
            s_builder.Color4f(Color.X, Color.Y, Color.Z, Opacity);
            for (int segmentIndex = bandPiece.FirstSegment; segmentIndex <= bandPiece.LastSegment; segmentIndex++)
            {
                ref readonly Vector outerVertex = ref Vertices[WrapVertex(2 * segmentIndex, VertexCount)];
                ref readonly Vector innerVertex = ref Vertices[WrapVertex(2 * segmentIndex + 1, VertexCount)];
                float textureU = (segmentIndex & 1) != 0 ? Shape.U1 : Shape.U0;
                float detailU = (segmentIndex & 1) != 0 ? (float)DetailTileU : 0.0f;

                s_builder.TexCoord2f(textureU, Shape.V0);
                s_builder.MultiTexCoord2f(detailU, 0.0f);
                s_builder.Vertex3f(outerVertex.X, outerVertex.Y, outerVertex.Z);
                s_builder.TexCoord2f(textureU, Shape.V1);
                s_builder.MultiTexCoord2f(detailU, DetailTileV);
                s_builder.Vertex3f(innerVertex.X, innerVertex.Y, innerVertex.Z);
            }
            s_builder.End();
            s_builder.SetPipeline(null);

            if (DetailShape != null)
            {
                RenderStateLists.ApplyToStage(RenderHost.Pipeline, 1, RenderStateLists.DisabledStage);
            }
            RenderHost.Pipeline.SetAlphaBlendEnable(false);
        }

        public void DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera camera)
        {
            if (Loaded && CameraImmersion > 0.0f)
            {
                foreach (RingClouds clouds in Clouds)
                {
                    clouds.Draw(camera, null);
                }
            }
        }

        public Universe.Zone RequiredZone => Zone ?? throw new InvalidOperationException("The ring has no zone.");

        public int GetPieceCount()
        {
            return PieceCount;
        }

        public Vector? GetPiecePosition(int piece)
        {
            if (piece < PieceCount)
            {
                return Pieces[piece].Center;
            }

            GameLog.Error("piece num specified in plantary ring is out of range");
            return null;
        }

        public float GetPieceRadius(int piece)
        {
            if (piece < PieceCount)
            {
                return Pieces[piece].Radius;
            }

            GameLog.Error("piece num specified in plantary ring is out of range");
            return 0.0f;
        }

        public override float GetImmersion(in Vector position)
        {
            if (Zone == null)
            {
                return 0.0f;
            }

            Vector size = Zone.GetSize();
            float outer = size.X;
            float inner = size.Y;
            float height = size.Z;
            float outerSquared = outer * outer;
            float innerSquared = inner * inner;
            float outerFadeSquared = (outer + TransitionDistance) * (outer + TransitionDistance);
            float innerFadeSquared = (inner - TransitionDistance) * (inner - TransitionDistance);

            Transform zoneTransform = Zone.GetTransform();
            Vector local = zoneTransform.InverseRotateTranslate(position);

            float verticalFade;
            float fromPlane = global::System.MathF.Abs(local.Y);
            if (fromPlane < height)
            {
                verticalFade = 1.0f;
            }
            else
            {
                verticalFade = 1.0f - (fromPlane - height) / TransitionDistance;
            }

            float fade = 0.0f;
            if (verticalFade > 0.0f)
            {
                float distanceSquared = local.Z * local.Z + local.X * local.X;
                if (distanceSquared > outerFadeSquared)
                {
                    fade = 0.0f;
                }
                else if (distanceSquared > outerSquared)
                {
                    fade = (outerFadeSquared - distanceSquared) / (outerFadeSquared - outerSquared);
                }
                else if (distanceSquared > innerSquared)
                {
                    fade = 1.0f;
                }
                else if (distanceSquared > innerFadeSquared)
                {
                    fade = (distanceSquared - innerFadeSquared) / (innerSquared - innerFadeSquared);
                }
            }
            return fade * verticalFade;
        }

        public Universe.Zone? GetZone()
        {
            return Zone;
        }

        public void SetIntensity(float intensity)
        {
            foreach (RingClouds clouds in Clouds)
            {
                clouds.SetIntensity(intensity);
            }
        }
    }

    public static List<IPlanetRing> GetRings()
    {
        return s_rings;
    }

    public static void DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        foreach (IPlanetRing ring in s_rings)
        {
            ring.DrawClouds(camera);
        }
    }

    public static void SetIntensity(float intensity)
    {
        foreach (IPlanetRing ring in s_rings)
        {
            ring.SetIntensity(intensity);
        }
    }

    public static IPlanetRing Create()
    {
        IPlanetRing ring = new PlanetaryRings.PlanetRing();
        s_rings.Add(ring);
        return ring;
    }

    public static void DestroyAll()
    {
        foreach (IPlanetRing ring in s_rings)
        {
            ring?.Delete();
        }
        s_rings.Clear();
    }

    internal static List<IPlanetRing> s_rings = [];
}
