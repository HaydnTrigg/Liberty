using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Rendering.Materials;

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

    public class PlanetRing : Universe.ZoneImmersion
    {
        public readonly ShapeMap Shapes = new();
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
        public readonly List<RingClouds> Clouds = [];
        public float CameraImmersion;
        public bool Loaded;

        internal static readonly MultiTexturePrimitiveBuilder s_builder = new();
        internal const StringId TextureDetailOption = (StringId)1624;

        internal static int WrapVertex(int index, int count) => index >= count ? index - count : index;

        public PlanetRing()
        {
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
            string path = DataFolder.Path(file);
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
                                Shapes.Load(DataFolder.FullPath(ini.GetValueString()));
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
                                    Log.Error($"shape \"{ini.GetValueString()}\" not found for planet rings");
                                }
                            }
                            else if (ini.IsValue("detail_shape"))
                            {
                                DetailShape = Shapes.FindShape(ini.GetValueString());
                                if (DetailShape == null)
                                {
                                    Log.Error($"shape \"{ini.GetValueString()}\" not found for planet rings");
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
                Log.Error("planet ring must have zone");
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
                float sine = MathF.Sin(angle);
                float cosine = MathF.Cos(angle);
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

            if (Shape != null && !Shape.GetPipelineHandle(0).IsLive)
            {
                Shape = null;
            }
            if (DetailShape != null && !DetailShape.GetPipelineHandle(0).IsLive)
            {
                DetailShape = null;
            }

            if (Shape != null || DetailShape != null)
            {
                SetTextures();
                if (!RenderHost.Pipeline.VerifyState() && DetailShape != null)
                {
                    DetailShape = null;
                    SetTextures();
                    if (!RenderHost.Pipeline.VerifyState())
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

        public void Update(IRenderCamera? camera, float seconds)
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
                RenderHost.Pipeline.Stage(0).TextureCoordinateIndex = 0;
                RenderHost.Pipeline.SetTexture(1, DetailShape.GetPipelineHandle(0));
                RenderHost.Pipeline.Stage(1).TextureCoordinateIndex = 1;
                MaterialStates.Modulate(ref RenderHost.Pipeline.Stage(0));
                MaterialStates.Detail(ref RenderHost.Pipeline.Stage(1));
                MaterialStates.Disable(ref RenderHost.Pipeline.Stage(2));
                MaterialStates.Unlit(ref RenderHost.Pipeline.States, true);
                RenderHost.Pipeline.VerifyState();
                return true;
            }

            if (Shape != null)
            {
                RenderHost.Pipeline.SetTexture(0, Shape.GetPipelineHandle(0));
                RenderHost.Pipeline.Stage(0).TextureCoordinateIndex = 0;
                MaterialStates.Modulate(ref RenderHost.Pipeline.Stage(0));
                MaterialStates.Disable(ref RenderHost.Pipeline.Stage(1));
                MaterialStates.Unlit(ref RenderHost.Pipeline.States, true);
                return true;
            }

            return false;
        }

        public void DrawPiece(IRenderCamera camera, int piece)
        {
            if (!Loaded || piece < 0 || piece >= PieceCount)
            {
                return;
            }

            using ScopedState<CullMode> cull = new(ref RenderHost.Pipeline.States.CullMode, CullMode.None);
            using ScopedState<bool> depthWrite = new(ref RenderHost.Pipeline.States.ZWriteEnable, false);
            using ScopedState<CompareFunction> depthFunction = new(ref RenderHost.Pipeline.States.ZFunction, CompareFunction.LessEqual);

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
                MaterialStates.Disable(ref RenderHost.Pipeline.Stage(1));
            }
            RenderHost.Pipeline.States.AlphaBlendEnable = false;
        }

        public void DrawClouds(IRenderCamera camera)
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

        public Vector? GetPiecePosition(int piece)
        {
            if (piece < PieceCount)
            {
                return Pieces[piece].Center;
            }

            Log.Error("piece num specified in plantary ring is out of range");
            return null;
        }

        public float GetPieceRadius(int piece)
        {
            if (piece < PieceCount)
            {
                return Pieces[piece].Radius;
            }

            Log.Error("piece num specified in plantary ring is out of range");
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
            float fromPlane = MathF.Abs(local.Y);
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

        public void SetIntensity(float intensity)
        {
            foreach (RingClouds clouds in Clouds)
            {
                clouds.SetIntensity(intensity);
            }
        }
    }

    public static void DrawClouds(IRenderCamera camera)
    {
        foreach (PlanetaryRings.PlanetRing ring in Rings)
        {
            ring.DrawClouds(camera);
        }
    }

    public static void SetIntensity(float intensity)
    {
        foreach (PlanetaryRings.PlanetRing ring in Rings)
        {
            ring.SetIntensity(intensity);
        }
    }

    public static PlanetaryRings.PlanetRing Create()
    {
        PlanetaryRings.PlanetRing ring = new();
        Rings.Add(ring);
        return ring;
    }

    public static void DestroyAll()
    {
        foreach (PlanetaryRings.PlanetRing ring in Rings)
        {
            ring?.Delete();
        }
        Rings.Clear();
    }

    public static List<PlanetaryRings.PlanetRing> Rings { get; internal set; } = [];
}
