
namespace Liberty.Client;
using static Liberty.Client.PlanetRing_cpp;

public static partial class PlanetaryRings
{
    public partial class Piece
    {
        public int first;
        public int last;
        public Vector center;
        public float radius;
    }

    public partial class PlanetRing : IPlanetRing
    {
        public ShapeMap shapes = new();
        public Universe.IZone? zone;
        public int numSegments;
        public float thicknessEdge;
        public float innerEdge;
        public float outerEdge;
        public float transitionDistance;
        public int vertexCount;
        public Vector[]? vertices;
        public int pieceCount;
        public PlanetaryRings.Piece[]? pieces;
        public Vector color;
        public float opacity;
        public Shape? shape;
        public Shape? detailShape;
        public float detailTileV;
        public int detailTileU;
        public StdList<RingClouds?> clouds = new();
        public float fade;
        public bool loaded;
    }
}

public static partial class PlanetaryRings
{
    public partial class PlanetRing
    {
        public PlanetRing()
        {
            thicknessEdge = innerEdge = outerEdge = 0.1f;
            loaded = false;
            zone = null;
            fade = 0.0f;
            vertexCount = 0;
            vertices = null;
            pieceCount = 0;
            pieces = null;
            numSegments = 32;
            transitionDistance = 150.0f;
            detailTileV = 10.0f;
            detailTileU = 2;
            color = new Vector(1.0f, 1.0f, 1.0f);
            opacity = 1.0f;
            shape = null;
            detailShape = null;
        }

        protected override void Destruct()
        {
            unload();
            shapes.clear();
            base.Destruct();
        }

        public override void load(string? file, string? zoneName)
        {
            if (loaded)
            {
                unload();
            }

            zone = Universe.get_zone(StarSys_GetSystem(), zoneName);

            thicknessEdge = innerEdge = outerEdge = 0.1f;
            opacity = 1.0f;
            shape = null;
            detailShape = null;
            numSegments = 32;
            transitionDistance = 150.0f;

            using INI_Reader ini = new();
            string path = "";
            GetFileSysPath(ref path, file, DALib.Data);
            if (ini.open(path, false))
            {
                while (ini.read_header())
                {
                    if (ini.is_header("TexturePanels"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("file"))
                            {
                                shapes.load(GetFullFilename(ini.get_value_string()), null);
                            }
                        }
                    }
                    else if (ini.is_header("Exterior"))
                    {
                        while (ini.read_value())
                        {
                            if (ini.is_value("color"))
                            {
                                color = ini.get_vector() / 255.0f;
                            }
                            else if (ini.is_value("shape"))
                            {
                                shape = shapes.find_shape(ini.get_value_string());
                                if (shape == null)
                                {
                                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: shape \"%s\" not found for planet rings",
                                        "Lancer/space/PlanetRing.cpp", 205, ini.get_value_string());
                                }
                            }
                            else if (ini.is_value("detail_shape"))
                            {
                                detailShape = shapes.find_shape(ini.get_value_string());
                                if (detailShape == null)
                                {
                                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: shape \"%s\" not found for planet rings",
                                        "Lancer/space/PlanetRing.cpp", 214, ini.get_value_string());
                                }
                            }
                            else if (ini.is_value("detail_tile"))
                            {
                                detailTileV = ini.get_value_float(0);
                                detailTileU = FloatToInt(ini.get_value_float(1));
                            }
                            else if (ini.is_value("opacity"))
                            {
                                opacity = ini.get_value_float(0);
                            }
                            else if (ini.is_value("thickness_edge"))
                            {
                                thicknessEdge = ini.get_value_float(0);
                            }
                            else if (ini.is_value("inner_edge"))
                            {
                                innerEdge = ini.get_value_float(0);
                            }
                            else if (ini.is_value("outer_edge"))
                            {
                                outerEdge = ini.get_value_float(0);
                            }
                            else if (ini.is_value("num_segments"))
                            {
                                numSegments = FloatToInt(ini.get_value_float(0));
                            }
                            else if (ini.is_value("transition_dist"))
                            {
                                transitionDistance = ini.get_value_float(0);
                            }
                        }
                    }
                    else if (ini.is_header("Clouds"))
                    {
                        RingClouds c = new RingClouds();
                        c.load(ini, shapes);
                        c.owner = this;
                        c.fadeFull = 0.5f;
                        c.fadeCount = 0.9f;
                        c.fadeSpawn = 1.1f;
                        clouds.push_back(c);
                    }
                }
            }

            loaded = true;
            if (zone == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/PlanetRing.cpp", 264, "planet ring must have zone");
                return;
            }

            float outer = zone.get_size().X;
            float inner = zone.get_size().Y;
            float step = (float)(2.0 * MathConstants.Pi / numSegments);
            float angle = 0.0f;

            vertexCount = numSegments * 2;
            vertices = new Vector[vertexCount];
            pieceCount = 8;
            pieces = Arrays.New<PlanetaryRings.Piece>(pieceCount);

            Transform xform = zone.get_transform();
            for (int i = 0; i < numSegments; i++)
            {
                float s = global::System.MathF.Sin(angle);
                float c = global::System.MathF.Cos(angle);
                vertices[WrapVertex(2 * i, vertexCount)] = xform.RotateTranslate(new Vector(s * outer, 0.0f, c * outer));
                vertices[WrapVertex(2 * i + 1, vertexCount)] = xform.RotateTranslate(new Vector(s * inner, 0.0f, c * inner));
                angle += step;
            }

            float span = (float)numSegments / pieceCount;
            float end = 0.0f;
            int first = 0;
            for (int j = 0; j < pieceCount; j++)
            {
                end += span;
                pieces[j].first = first;
                first = FloatToInt(0.0001f + end);
                pieces[j].last = first;

                Vector lo = default;
                Vector hi = default;
                int k0 = 2 * pieces[j].first;
                int k1 = 2 * pieces[j].last + 1;
                for (int k = k0; k <= k1; k++)
                {
                    ref readonly Vector v = ref vertices[WrapVertex(k, vertexCount)];
                    if (k == k0)
                    {
                        lo = hi = v;
                    }
                    if (v.X < lo.X)
                    {
                        lo.X = v.X;
                    }
                    else if (v.X > hi.X)
                    {
                        hi.X = v.X;
                    }
                    if (v.Y < lo.Y)
                    {
                        lo.Y = v.Y;
                    }
                    else if (v.Y > hi.Y)
                    {
                        hi.Y = v.Y;
                    }
                    if (v.Z < lo.Z)
                    {
                        lo.Z = v.Z;
                    }
                    else if (v.Z > hi.Z)
                    {
                        hi.Z = v.Z;
                    }
                }

                Vector center = new Vector((hi.X + lo.X) * 0.5f, (hi.Y + lo.Y) * 0.5f, (hi.Z + lo.Z) * 0.5f);
                pieces[j].center = center;
                pieces[j].radius = (hi - center).Magnitude();
            }

            PerfOptions.CallbackClass? detail = PerfOptions.FindCallback(TEXTURE_DETAIL_OPTION);
            if (detail != null && !(detail.applied >= 0.4f))
            {
                detailShape = null;
            }

            if (shape != null && ClientDALib.Pipeline.IsTexture(shape.get_rp_handle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                shape = null;
            }
            if (detailShape != null && ClientDALib.Pipeline.IsTexture(detailShape.get_rp_handle(0)) != global::Liberty.Graphics.GraphicsResult.Ok)
            {
                detailShape = null;
            }

            if (shape != null || detailShape != null)
            {
                set_textures();
                if (ClientDALib.Pipeline.VerifyState() < global::Liberty.Graphics.GraphicsResult.Ok && detailShape != null)
                {
                    detailShape = null;
                    set_textures();
                    if (ClientDALib.Pipeline.VerifyState() < global::Liberty.Graphics.GraphicsResult.Ok)
                    {
                        shape = null;
                    }
                }
                if (detailShape == null)
                {
                    opacity *= 0.5f;
                }
            }
        }

        public override void unload()
        {
            if (loaded)
            {
                foreach (RingClouds? c in clouds)
                {
                    c?.Delete();
                }
                clouds.clear();

                vertexCount = 0;
                vertices = null;
                pieceCount = 0;
                pieces = null;
                shapes.unload();
                zone = null;
                loaded = false;
            }
        }

        public override void update(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
        {
            Vector position = camera!.Position;
            fade = get_immersion(position);
            foreach (RingClouds? c in clouds)
            {
                c!.update(camera, dt, fade, null);
            }
        }

        public bool set_textures()
        {
            if (detailShape != null && shape != null)
            {
                ClientDALib.Pipeline.SetTexture(0, shape.get_rp_handle(0));
                ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
                ClientDALib.Pipeline.SetTexture(1, detailShape.get_rp_handle(0));
                ClientDALib.Pipeline.SetStageState(1, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 1);
                set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
                set_texture_stage_states(ClientDALib.Pipeline, 1, modulate2x_stage_states);
                set_texture_stage_states(ClientDALib.Pipeline, 2, disabled_stage_states);
                set_render_states(ClientDALib.Pipeline, unlit_translucent_states);
                ClientDALib.Pipeline.VerifyState();
                return true;
            }

            if (shape != null)
            {
                ClientDALib.Pipeline.SetTexture(0, shape.get_rp_handle(0));
                ClientDALib.Pipeline.SetStageState(0, global::Liberty.Graphics.StageState.TextureCoordinateIndex, 0);
                set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
                set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
                set_render_states(ClientDALib.Pipeline, unlit_translucent_states);
                return true;
            }

            return false;
        }

        public override void draw_piece(global::Liberty.Engine.Cameras.IRenderCamera? camera, int piece)
        {
            if (!loaded || piece < 0 || piece >= pieceCount)
            {
                return;
            }

            using ScopedRenderState cull = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
            using ScopedRenderState zwrite = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
            using ScopedRenderState zfunc = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);

            new GLTextureClamp().Destruct();

            Transform world = Transform.Identity;
            glWorldTransform(camera, world);

            if (!set_textures())
            {
                return;
            }

            PlanetaryRings.Piece p = pieces![piece];
            builder.SetPipeline(ClientDALib.Pipeline);
            builder.Begin(PB_TRIANGLE_STRIP);
            builder.Color4f(color.X, color.Y, color.Z, opacity);
            for (int k = p.first; k <= p.last; k++)
            {
                ref readonly Vector v0 = ref vertices![WrapVertex(2 * k, vertexCount)];
                ref readonly Vector v1 = ref vertices[WrapVertex(2 * k + 1, vertexCount)];
                float u = (k & 1) != 0 ? shape!.u1 : shape!.u0;
                float tile = (k & 1) != 0 ? (float)detailTileU : 0.0f;

                builder.TexCoord2f(u, shape.v0);
                builder.MultiTexCoord2f(tile, 0.0f);
                builder.Vertex3f(v0.X, v0.Y, v0.Z);
                builder.TexCoord2f(u, shape.v1);
                builder.MultiTexCoord2f(tile, detailTileV);
                builder.Vertex3f(v1.X, v1.Y, v1.Z);
            }
            builder.End();
            builder.SetPipeline(null);

            if (detailShape != null)
            {
                set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);
            }
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0u);
        }

        public override void draw_clouds(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            if (loaded && fade > 0.0f)
            {
                foreach (RingClouds? c in clouds)
                {
                    c!.draw(camera, null);
                }
            }
        }

        public override int get_piece_count()
        {
            return pieceCount;
        }

        public override ref Vector get_piece_position(int piece)
        {
            if (piece < pieceCount)
            {
                return ref pieces![piece].center;
            }

            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/PlanetRing.cpp", 512,
                "piece num specified in plantary ring is out of range");
            return ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>();
        }

        public override float get_piece_radius(int piece)
        {
            if (piece < pieceCount)
            {
                return pieces![piece].radius;
            }

            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/PlanetRing.cpp", 524,
                "piece num specified in plantary ring is out of range");
            return 0.0f;
        }

        public override float get_immersion(in Vector position)
        {
            if (zone == null)
            {
                return 0.0f;
            }

            Vector size = zone.get_size();
            float outer = size.X;
            float inner = size.Y;
            float height = size.Z;
            float outerSq = outer * outer;
            float innerSq = inner * inner;
            float outerFadeSq = (outer + transitionDistance) * (outer + transitionDistance);
            float innerFadeSq = (inner - transitionDistance) * (inner - transitionDistance);

            Transform xform = zone.get_transform();
            Vector local = xform.InverseRotateTranslate(position);

            float vertical;
            float y = global::System.MathF.Abs(local.Y);
            if (y < height)
            {
                vertical = 1.0f;
            }
            else
            {
                vertical = 1.0f - (y - height) / transitionDistance;
            }

            float fade = 0.0f;
            if (vertical > 0.0f)
            {
                float distanceSq = local.Z * local.Z + local.X * local.X;
                if (distanceSq > outerFadeSq)
                {
                    fade = 0.0f;
                }
                else if (distanceSq > outerSq)
                {
                    fade = (outerFadeSq - distanceSq) / (outerFadeSq - outerSq);
                }
                else if (distanceSq > innerSq)
                {
                    fade = 1.0f;
                }
                else if (distanceSq > innerFadeSq)
                {
                    fade = (distanceSq - innerFadeSq) / (innerSq - innerFadeSq);
                }
            }
            return fade * vertical;
        }

        public override float get_fade()
        {
            return fade;
        }

        public override Universe.IZone? get_zone()
        {
            return zone;
        }

        public override float get_sphere(ref Vector center)
        {
            if (zone == null)
            {
                center = new Vector(0.0f, 0.0f, 0.0f);
                return 0.0f;
            }

            center = zone.get_position();
            return zone.get_radius();
        }

        public override void set_intensity(float intensity)
        {
            foreach (RingClouds? c in clouds)
            {
                c!.set_intensity(intensity);
            }
        }
    }
}

public static partial class Globals
{
    public static StdList<IPlanetRing?> PlanetRing_GetRings()
    {
        return planetRings;
    }

    public static void PlanetRing_DrawClouds(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        foreach (IPlanetRing? ring in planetRings)
        {
            ring!.draw_clouds(camera);
        }
    }

    public static void PlanetRing_SetIntensity(float intensity)
    {
        foreach (IPlanetRing? ring in planetRings)
        {
            ring!.set_intensity(intensity);
        }
    }

    public static IPlanetRing? PlanetRing_Create()
    {
        IPlanetRing ring = new PlanetaryRings.PlanetRing();
        planetRings.push_back(ring);
        return ring;
    }

    public static void PlanetRing_DestroyAll()
    {
        foreach (IPlanetRing? ring in planetRings)
        {
            ring?.Delete();
        }
        planetRings.clear();
    }
}

internal static partial class PlanetRing_cpp
{
    internal static StdList<IPlanetRing?> planetRings = new();
    internal static MTPrimitiveBuilder builder = new();
    internal const int TEXTURE_DETAIL_OPTION = 1624;

    internal static int WrapVertex(int index, int count)
    {
        return index >= count ? index - count : index;
    }
}
