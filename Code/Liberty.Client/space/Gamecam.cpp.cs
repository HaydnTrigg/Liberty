
namespace Liberty.Client;
using static Liberty.Client.Gamecam_cpp;

public partial class GameCamera
{
    public GameCamera()
    {
        unknownF0 = 0;
        unknownEC = 0;
        target.CopyFrom((IObjRW?)null);
        clearColor = false;
        clearDepth = false;
        unknownF4 = false;
        unknownF5 = false;
        unknownF6 = false;
        fov = 35.0f;
        set_fovx(35.0f);
        velocity = default;
        lastPosition = default;
    }

    public virtual string? get_name()
    {
        return "GameCamera";
    }

    public virtual void set_target(IObjRW? @object)
    {
        target.CopyFrom(@object);
    }

    public override bool set_parameter(string? name, string? value)
    {
        if (!base.set_parameter(name, value))
        {
            return false;
        }
        if (CRuntime.StrICmp(name, "fovx") == 0 || CRuntime.StrICmp(name, "fovy") == 0)
        {
            fov = FovX;
        }
        return true;
    }

    public virtual bool activate(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        bool result = set_viewport(pane!.Value);
        if (result)
        {
            set_view_pane(pane);
        }
        return result;
    }

    public virtual void deactivate()
    {
    }

    public virtual void set_view_pane(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        set_pane(pane!.Value, false);
        Letterbox_Refresh();
    }

    public void setup()
    {
        Letterbox_Update(this, (float)Timing_GetDelta());
        if (clearColor || clearDepth)
        {
            clear();
        }
        glViewportCamera(this, "Lancer/space/Gamecam.cpp", 223);
        glCamera(this);
    }

    public void clear()
    {
        uint mask = 0;
        bool letterbox = false;
        float red = 0.0f;
        float green = 0.0f;
        float blue = 0.0f;
        if (clearColor)
        {
            red = (float)(clearRed * (1.0 / 255.0));
            green = (float)(clearGreen * (1.0 / 255.0));
            blue = (float)(clearBlue * (1.0 / 255.0));
            if (Letterbox_IsOn())
            {
                letterbox = clearRed != 0 || clearGreen != 0 || clearBlue != 0;
            }
            if (letterbox)
            {
                glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            }
            else
            {
                glClearColor(red, green, blue, 1.0f);
            }
            mask = GL_COLOR_BUFFER_BIT;
        }
        if (clearDepth)
        {
            mask |= GL_DEPTH_BUFFER_BIT;
        }
        if (mask != 0)
        {
            glViewportCamera(null, "Lancer/space/Gamecam.cpp", 261);
            glClear(mask);
            if (clearColor && letterbox)
            {
                glViewportCamera(this, "Lancer/space/Gamecam.cpp", 265);
                glClearColor(red, green, blue, 1.0f);
                glClear(GL_COLOR_BUFFER_BIT);
            }
        }
    }

    public virtual void update(float dt)
    {
        Vector position = Position;
        if (dt != 0.0f)
        {
            velocity = (position - lastPosition) / dt;
        }
        lastPosition = position;
    }

    public override Vector get_look_pos()
    {
        return velocity;
    }

    public void find_nebulae()
    {
        float fadeDistanceSq = cameraFadeDistance * cameraFadeDistance;
        cameraNebula = null;
        cameraNebulaState = NEBULA_NONE;
        cameraNebulaFadeSq = 0.0f;
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0 || GetConfigOption((int)CONFIG_NEBULA) == 0)
        {
            return;
        }

        foreach (INebula? nebula in StarSys_GetNebulae())
        {
            float distance = EdgeDistanceSquared(nebula!.get_zone(), Position, 0.0f);

            if (cameraNebulaState == NEBULA_NONE)
            {
                float immersion = nebula.get_immersion(Position);
                if (immersion >= 1.0f)
                {
                    cameraNebulaState = NEBULA_INSIDE;
                    cameraNebula = nebula;
                    float fade = nebula.get_fade_distance();
                    cameraNebulaFadeSq = fade * fade;
                    ZItem.zitemList.clear();
                    return;
                }
                if (immersion > 0.0f)
                {
                    if (cameraNebula != null)
                    {
                        ZItem.zitemList.add_list2(new ZItemNebula(cameraNebula, fadeDistanceSq));
                    }
                    cameraNebulaState = NEBULA_NEAR;
                    cameraNebula = nebula;
                    float fade = nebula.get_fade_distance();
                    cameraNebulaFadeSq = fade * fade;
                    continue;
                }
            }
            if (cameraNebulaState == NEBULA_NONE && distance < fadeDistanceSq)
            {
                if (cameraNebula != null)
                {
                    ZItem.zitemList.add_list2(new ZItemNebula(cameraNebula, fadeDistanceSq));
                }
                fadeDistanceSq = distance;
                cameraNebula = nebula;
                continue;
            }
            ZItem.zitemList.add_list2(new ZItemNebula(nebula, distance));
        }
    }

    public void find_asteroid_fields()
    {
        float fadeSq = cameraFadeDistance * cameraFadeDistance;
        float nearSq = (float)((cameraFadeDistance * 0.25) * (cameraFadeDistance * 0.25));
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0 || GetConfigOption((int)CONFIG_ASTEROID_EXT) == 0)
        {
            return;
        }

        foreach (AsteroidField? field in Asteroid_GetFields())
        {
            int count = field!.get_cube_count();
            if (count == 1)
            {
                float distance = EdgeDistanceSquared(field.zone, Position, nearSq);
                if (distance < nearSq)
                {
                    distance = nearSq;
                }
                if (distance < fadeSq)
                {
                    ZItem.zitemList.add_list0(new ZItemAsteroidField(field, distance, 0));
                }
                else
                {
                    ZItem.zitemList.add_list2(new ZItemAsteroidField(field, distance, 0));
                }
                continue;
            }

            Vector camera = Position;
            Transform inverse = InverseTransform;
            for (int i = 0; i < count; i++)
            {
                Vector position = field.get_piece_pos(i);
                if (ObjectVisibility(inverse.RotateTranslate(position), field.get_piece_radius(i)) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
                {
                    continue;
                }
                double distance = (position - camera).MagnitudeSquared();
                if (fadeSq < distance)
                {
                    ZItem.zitemList.add_list2(new ZItemAsteroidField(field, (float)distance, i));
                }
                else
                {
                    if (nearSq > distance)
                    {
                        distance = (nearSq - distance) * 0.05f + nearSq;
                    }
                    ZItem.zitemList.add_list0(new ZItemAsteroidField(field, (float)distance, i));
                }
            }
        }
    }

    public void find_planet_rings()
    {
        float fadeSq = (cameraFadeDistance - 5000.0f) * (cameraFadeDistance - 5000.0f);
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0)
        {
            return;
        }

        foreach (IPlanetRing? ring in PlanetRing_GetRings())
        {
            int count = ring!.get_piece_count();
            if (count == 1)
            {
                float distance = EdgeDistanceSquared(ring.get_zone(), Position, 1.0f);
                if (distance < 1.0f)
                {
                    distance = 1.0f;
                }
                if (distance < fadeSq)
                {
                    ZItem.zitemList.add_list0(new ZItemPlanetRing(ring, distance, 0));
                }
                else
                {
                    ZItem.zitemList.add_list2(new ZItemPlanetRing(ring, distance, 0));
                }
                continue;
            }

            Vector camera = Position;
            Transform inverse = InverseTransform;
            for (int i = 0; i < count; i++)
            {
                float radius = ring.get_piece_radius(i);
                ref Vector position = ref ring.get_piece_position(i);
                if (global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref position))
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/Gamecam.cpp", 444,
                        "ring piece returned null position pointer");
                    continue;
                }
                if (ObjectVisibility(inverse.RotateTranslate(position), radius) < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
                {
                    continue;
                }
                double distance = (position - camera).MagnitudeSquared();
                if (distance > fadeSq)
                {
                    ZItem.zitemList.add_list2(new ZItemPlanetRing(ring, (float)distance, i));
                }
                else
                {
                    float radiusSq = radius * radius;
                    if (distance < radiusSq)
                    {
                        distance = 0.0;
                    }
                    else
                    {
                        distance -= radiusSq;
                    }
                    ZItem.zitemList.add_list0(new ZItemPlanetRing(ring, (float)distance, i));
                }
            }
        }
    }

    public virtual void render(uint flags, uint unknown)
    {
        render_Own(flags, unknown);
    }

    public void render_Own(uint flags, uint unknown)
    {
        Ship? player = (Ship?)Space_GetPlayer();
        if (player != null && (player.jumpState == 2 || player.jumpState == 3))
        {
            cameraNebula = null;
            set_clip(ZNear, cameraFarDistance);
            if (FovX != fov)
            {
                set_fovx(fov);
            }
            player.jumpEffect!.draw(this);
            player.draw(this, new ObjectLod((ushort)global::Liberty.Engine.Cameras.Visibility.Unknown, -1), in global::System.Runtime.CompilerServices.Unsafe.NullRef<Transform>(), null);
            if (GetConfigOption((int)CONFIG_EFFECTS) != 0)
            {
                Effect_DrawList(this, (float)Timing_GetDelta(), EFT_JUMP_EFFECTS);
                Effect_DrawList(this, (float)Timing_GetDelta(), EFT_ENGINE_FIRE);
            }
            RGB? color = player.jumpEffect.get_color();
            if (color != null)
            {
                set_clear_color(color.Value.r, color.Value.g, color.Value.b);
            }
            cut = false;
            return;
        }

        ZItem.zitemList.clear();
        ZItem.zitemList.flags = flags;
        ZItem.zitemList.unknown04 = unknown;
        find_nebulae();
        if (cameraNebulaState != NEBULA_INSIDE)
        {
            set_clip(ZNear, cameraMaxZFar);
            find_asteroid_fields();
            find_planet_rings();
            set_clip(ZNear, cameraFarDistance);
        }

        float farClip;
        if (cameraNebulaState != NEBULA_INSIDE)
        {
            farClip = cameraFarDistance;
        }
        else
        {
            farClip = cameraNebula!.get_far_clip(cameraFarDistance);
            if (farClip > cameraFarDistance)
            {
                farClip = cameraFarDistance;
            }
        }
        set_clip(ZNear, farClip);
        ZItem.zitemList.farDistance = farClip;

        if (GetConfigOption((int)CONFIG_OBJECTS) != 0 && GetConfigOption((int)CONFIG_SOLAR) != 0)
        {
            ISpatialPartition? spatial = clientObjDB!.get_spatial(OBJ_SOLARS);
            if (spatial != null)
            {
                ISpatialPartition.Result_2048 result = new ISpatialPartition.Result_2048();
                if (spatial.query(new Geometry.Sphere(Position, objectRange), result) > 0)
                {
                    for (uint i = 0; i < result.count; i++)
                    {
                        GameObject? @object = result[i] as GameObject;
                        if (@object != null && !ObjDB_IsLargeObject(@object))
                        {
                            ZItem.zitemList.add_object(@object, this);
                        }
                    }
                }
            }
            int count = HUD_GetObjectCount();
            for (int i = 0; i < count; i++)
            {
                ZItem.zitemList.add_object(HUD_GetObject(i), this);
            }
        }
        if ((flags & (uint)RenderFlags.RENDER_LARGE_OBJECTS) != 0 && GetConfigOption((int)CONFIG_SOLAR) != 0 && GetConfigOption((int)CONFIG_OBJECTS) != 0)
        {
            ObjDB_LargeObjects objects = new ObjDB_LargeObjects();
            for (GameObject? @object = objects.first(); @object != null; @object = objects.next())
            {
                if (GetConfigOption((int)CONFIG_PLANETS) != 0 || !CSolar.cast(@object)!.is_planetary())
                {
                    ZItem.zitemList.add_object(@object, this);
                }
            }
        }
        if (GetConfigOption((int)CONFIG_OBJECTS) != 0)
        {
            if ((flags & (uint)RenderFlags.RENDER_SHIPS) != 0 && GetConfigOption((int)CONFIG_SHIPS) != 0)
            {
                ZItem.zitemList.add_objects((int)OBJDB_SHIP, this);
            }
            if ((flags & (uint)RenderFlags.RENDER_PROJECTILES) != 0 && GetConfigOption((int)CONFIG_PROJECTILES) != 0)
            {
                ZItem.zitemList.add_objects((int)OBJDB_GUIDED, this);
                ZItem.zitemList.add_objects((int)OBJDB_MINE, this);
                ZItem.zitemList.add_objects((int)OBJDB_COUNTERMEASURE, this);
            }
            if ((flags & (uint)RenderFlags.RENDER_LOOT) != 0 && GetConfigOption((int)CONFIG_DEBRIS) != 0)
            {
                ZItem.zitemList.add_objects((int)OBJDB_LOOT, this);
            }
            if ((flags & (uint)RenderFlags.RENDER_OBJECTS) != 0 && GetConfigOption((int)CONFIG_DEBRIS) != 0)
            {
                ZItem.zitemList.add_objects((int)OBJDB_OBJECT, this);
            }
        }
        ZItem.zitemList.sort();

        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullClockwise);
        if (cameraNebulaState != NEBULA_INSIDE && GetConfigOption((int)CONFIG_BACKGROUND) != 0 && (flags & (uint)RenderFlags.RENDER_BACKGROUND) != 0)
        {
            StarSys_DrawBackground(this);
        }
        ZItem.zitemList.draw_far(this);
        ZItem.zitemList.draw(this);

        if ((flags & (uint)RenderFlags.RENDER_EFFECTS) != 0)
        {
            EngineLight.disable_all();
            ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Lighting, 0u);
            if (GetConfigOption((int)CONFIG_EFFECTS) != 0)
            {
                if (cameraNebulaState != NEBULA_NONE)
                {
                    global::System.ReadOnlySpan<float> black = [0.0f, 0.0f, 0.0f];
                    float fogEnd = cameraNebula!.get_fog_end(Position);
                    float fogStart = cameraNebula.get_fog_start();
                    glFog(black, fogStart, fogEnd);
                }
                else
                {
                    glDisable(GL_FOG);
                }
                set_clip(ZNear, farClip);
                Effect_DrawList(this, (float)Timing_GetDelta(), -1);
                glDisable(GL_FOG);
            }
            draw_stars();
        }
        ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFFu);

        RGB color2 = StarSys_GetBackgroundColor();
        if (cameraNebula != null && cameraNebula.get_fog_amount() >= 1.0f)
        {
            Vector fog = cameraNebula.get_fog_color();
            color2.r = (byte)FloatToInt(fog.X * 255.0f);
            color2.g = (byte)FloatToInt(fog.Y * 255.0f);
            color2.b = (byte)FloatToInt(fog.Z * 255.0f);
        }
        set_clear_color(color2.r, color2.g, color2.b);
        cut = false;
    }

    public virtual void draw_stars()
    {
        draw_stars_first();
        draw_stars_second();
    }

    public void draw_stars_first()
    {
        if (!StarsShown())
        {
            return;
        }
        foreach (StarEffects.Star? star in StarEffects_GetStars()!)
        {
            if (cameraNebulaState != NEBULA_INSIDE)
            {
                star!.draw_first(this, 1.0f);
            }
            else
            {
                star!.alpha = 1.0f;
            }
        }
    }

    public void draw_stars_second()
    {
        if (!StarsShown())
        {
            return;
        }
        foreach (StarEffects.Star? star in StarEffects_GetStars()!)
        {
            star!.draw_second(this, 1.0f);
        }
    }

    public virtual int get_view_mode()
    {
        return 1;
    }
}

internal static partial class Gamecam_cpp
{
    public enum RenderFlags : uint
    {
        RENDER_BACKGROUND = 0x0001,
        RENDER_SHIPS = 0x0020,
        RENDER_LARGE_OBJECTS = 0x0040,
        RENDER_PROJECTILES = 0x0080,
        RENDER_EFFECTS = 0x0100,
        RENDER_OBJECTS = 0x0400,
        RENDER_LOOT = 0x0800,
    }

    public partial class ZItemNebula : ZItem.Zitem
    {
        public ZItemNebula(INebula? nebula, float distance)
        {
            this.nebula = nebula;
            this.distance = distance;
        }

        public override void render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            nebula!.draw_exterior(camera);
            nebula.draw_interior(camera);
        }

        public override int get_type()
        {
            return 2;
        }

        public INebula? nebula;
    }

    public partial class ZItemAsteroidField : ZItem.Zitem
    {
        public ZItemAsteroidField(AsteroidField? field, float distance, int cube)
        {
            this.field = field;
            this.cube = cube;
            this.distance = distance;
        }

        public override void render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            field!.draw_cube(camera, cube);
        }

        public override int get_type()
        {
            return 2;
        }

        public AsteroidField? field;
        public int cube;
    }

    public partial class ZItemPlanetRing : ZItem.Zitem
    {
        public ZItemPlanetRing(IPlanetRing? ring, float distance, int piece)
        {
            this.ring = ring;
            this.piece = piece;
            this.distance = distance;
        }

        public override void render(global::Liberty.Engine.Cameras.IRenderCamera? camera)
        {
            ring!.draw_piece(camera, piece);
        }

        public override int get_type()
        {
            return 2;
        }

        public IPlanetRing? ring;
        public int piece;
    }

    internal static bool StarsShown()
    {
        return GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_SUN) != 0 && GetConfigOption((int)CONFIG_SUN_EFFECTS) != 0;
    }

    internal static float EdgeDistanceSquared(Universe.IZone? zone, in Vector from, float inside)
    {
        Vector direction = zone!.get_position() - from;
        float length = fast_length(direction);
        direction /= length;
        float edge = zone.get_edge_distance(direction);
        if (length <= edge)
        {
            return inside;
        }
        float outside = length - edge;
        return outside * outside;
    }
}
