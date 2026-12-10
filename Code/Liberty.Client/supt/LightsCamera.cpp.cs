
namespace Liberty.Client;
using static Liberty.Client.LightsCamera_cpp;

public partial class HardpointLight
{
    public HardpointLight(Archetype_Client.CliEQLight? arch, int hardpoint)
    {
        light = new LightBulb(arch);
        this.hardpoint = hardpoint;
        Csys frame = new();
        frame.set_identity();
        light.set_frame(frame);
    }

    public LightBulb light;
    public int hardpoint;
}

public partial class AlchemyEffect
{

    public bool start(VisEffectArch? effect_arch)
    {
        if (ClientDALib.Alchemy == null)
        {
            return false;
        }

        arch = effect_arch;
        arch!.AddRef();

        global::Liberty.Rendering.Alchemy.FxNode node = ClientDALib.Alchemy.CreateNode();
        if ((effect = ClientDALib.FxEffectLibrary!.Create(node, (uint)arch.effect_crc)) != null)
        {
            global::Liberty.Rendering.Alchemy.FxNode @object;
            @object = ClientDALib.Alchemy.Root;
            ClientDALib.Alchemy.AddNode(@object, node);
            node.Release();
            return true;
        }

        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: ParticleEffect could not create Alchemy effect (%s)\n",
            "Lancer/supt/LightsCamera.cpp", 325, (string)arch.nickname);
        arch.Release();
        arch = null;
        node.Release();
        return false;
    }

    public void stop()
    {
        if (effect != null)
        {
            effect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.All);
            effect.Release();
            effect = null;
            arch!.Release();
            arch = null;
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (effect != null && GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_PARTICLES) != 0)
        {
            effect.GetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.World, out Transform transform);
            if (effect.GetBounds(out global::Liberty.Rendering.Alchemy.FxSphere bounds) && IsVisible(camera, bounds.Center, bounds.Radius))
            {
                effect.Draw(camera!);
            }
        }
    }
}

public partial class LightBulb
{
    public LightBulb(in Vector color, in Vector min_color, float delay, float phase, float on_time, float bulb_size, float glow_size)
    {
        this.color = color;
        this.min_color = min_color;
        rate = 0.0f;
        this.phase = phase;
        this.bulb_size = bulb_size;
        this.glow_size = glow_size;
        on_fraction = 1.0f;
        cone_min = 0.0f;
        cone_max = 0.0f;
        if (delay > 0.0f)
        {
            rate = 1.0f / delay;
            on_fraction = rate * (on_time < delay ? on_time : delay);
        }
    }

    public LightBulb(Archetype_Client.CliEQLight? arch)
    {
        color = arch!.color;
        min_color = arch.minColor;
        rate = 0.0f;
        bulb_size = arch.bulbSize;
        glow_size = arch.glowSize;
        on_fraction = 1.0f;
        cone_min = arch.flareConeMin;
        cone_max = arch.flareConeMax;
        float delay = RandRange(0.9f, 1.1f) * arch.avgDelay;
        if (delay > 0.0f)
        {
            rate = 1.0f / delay;
            on_fraction = rate * (arch.blinkDuration > delay ? delay : arch.blinkDuration);
        }
        phase = (float)frand();
    }

    public void set_frame(Csys frame)
    {
        transform = frame.get_transform();
    }

    public void update(float dt)
    {
        bulb_color = color;
        glow_color = color;
        if (rate == 0.0)
        {
            return;
        }

        phase += dt * rate;
        if (phase >= 1.0)
        {
            phase = (float)(phase - global::System.Math.Floor(phase));
        }

        float t = phase;
        if (t > on_fraction)
        {
            t = 0.0f;
        }
        else
        {
            t *= 2.0f / on_fraction;
            if (t > 1.0f)
            {
                t = 2.0f - t;
            }
        }
        glow_color = color * t;
        bulb_color = min_color + (color - min_color) * t;
    }

    public float get_flare_alpha(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (cone_min <= cone_max)
        {
            return 1.0f;
        }

        Vector dir = transform.Translation - camera!.Position;
        float inv_m = (float)(1.0f / global::System.Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y + dir.Z * dir.Z));
        dir.X *= inv_m;
        dir.Y *= inv_m;
        dir.Z *= inv_m;
        float cosine = Vector.Dot(dir, transform.Orientation.GetK());
        if (cosine < cone_max)
        {
            return 0.0f;
        }
        if (cosine < cone_min)
        {
            return (cosine - cone_max) / (cone_min - cone_max);
        }
        return 1.0f;
    }

    public void draw_shine(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (glow_color.X == 0.0 && glow_color.Y == 0.0 && glow_color.Z == 0.0)
        {
            return;
        }

        Vector glow = glow_color * get_flare_alpha(camera);
        glColor3f(glow.X, glow.Y, glow.Z);
        Matrix3 orientation = camera!.Orientation;
        DrawBillboard(transform.Translation, orientation.GetI() * glow_size, orientation.GetJ() * glow_size);
    }

    public void draw_bulb(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (bulb_color.X == 0.0 && bulb_color.Y == 0.0 && bulb_color.Z == 0.0)
        {
            return;
        }

        glColor3f(bulb_color.X, bulb_color.Y, bulb_color.Z);
        Matrix3 orientation = camera!.Orientation;
        DrawBillboard(transform.Translation, orientation.GetI() * bulb_size, orientation.GetJ() * bulb_size);
    }
}

public partial class HardpointLights
{
    protected virtual void Destruct()
    {
        clear();
    }

    public void Delete() => Destruct();

    public void clear()
    {
        lights.clear();
    }

    public void add(Archetype_Client.CliEQLight? light, int hardpoint)
    {
        lights.push_back(new HardpointLight(light, hardpoint));
    }

    public void update(HardpointSummary? hardpoints, float dt)
    {
        foreach (var light in lights)
        {
            Csys instance = DALib_Engine_get_csys(hardpoints!.get_instance(light!.hardpoint));
            global::Liberty.Engine.Scene.HardpointInfo info = hardpoints.get_info(light.hardpoint);
            Csys local = new();
            local.pos = info.Point;
            local.orient = info.Orientation;
            light.light.set_frame(instance.trans_from_frame(local));
            light.light.update(dt);
        }
    }

    public void draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        LightBulb?[] bulbs = new LightBulb?[MAX_HARDPOINT_BULBS];
        int count = 0;
        foreach (var light in lights)
        {
            if (count >= MAX_HARDPOINT_BULBS)
            {
                break;
            }
            bulbs[count++] = light!.light;
        }
        if (count > 0)
        {
            DrawLightBulbs(bulbs, count, camera);
        }
    }
}

public static partial class Globals
{

    public static BaseCamera? BaseCamera_Create(Csys frame, Rect rect, float fov, float znear, float zfar)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = Rect_to_ViewRect(rect);
        BaseCamera camera = new BaseCamera(pane);
        camera.set_fovx(fov);
        camera.set_aspect(rect.width(), rect.height());
        camera.znear = znear;
        camera.update_fov();
        camera.zfar = zfar;
        camera.set_position(frame.pos);
        camera.set_orientation(frame.orient);
        return camera;
    }

    public static BaseCamera? BaseCamera_CreateDefault()
    {
        Csys frame = new();
        frame.set_identity();
        return BaseCamera_Create(frame, new Rect(0, 0, screenWidth, screenHeight), 35.0f, 0.25f, 1000000.0f);
    }

    public static void BaseCamera_Destroy(BaseCamera? camera)
    {
        camera?.Delete();
    }

    public static void BaseCamera_SetPosition(BaseCamera? camera, in Vector position)
    {
        camera!.set_position(position);
    }

    public static void BaseCamera_SetOrientation(BaseCamera? camera, in Matrix3 orientation)
    {
        camera!.set_orientation(orientation);
    }

    public static void BaseCamera_SetTransform(BaseCamera? camera, in Transform transform)
    {
        camera!.set_transform(transform);
    }

    public static void BaseCamera_SetFov(BaseCamera? camera, float fov)
    {
        global::Liberty.Engine.Cameras.ViewPane pane = camera!.get_pane()!.Value;
        camera.set_fov(fov, pane.X1 - pane.X0 + 1, pane.Y1 - pane.Y0 + 1);
    }

    public static void BaseCamera_SetZNear(BaseCamera? camera, float znear)
    {
        camera!.set_znear(znear);
    }

    public static void BaseCamera_SetZFar(BaseCamera? camera, float zfar)
    {
        camera!.set_zfar(zfar);
    }

    public static void LightsCamera_SetAmbient(float r, float g, float b)
    {
        RGB rgb = default;
        if (GetConfigOption((int)CONFIG_LIGHTING) == 0)
        {
            rgb.r = 0xFF;
            rgb.g = 0xFF;
            rgb.b = 0xFF;
        }
        else
        {
            rgb.r = ColorByte(r);
            rgb.g = ColorByte(g);
            rgb.b = ColorByte(b);
        }
        EngineLight.set_ambient(rgb);
    }

    public static SceneLight? CreateSceneLight(Csys frame, global::Liberty.Engine.Thorn.D3DLight values, in Vector direction, byte group)
    {
        SceneLight light = new SceneLight();
        light.light = new EngineLight(EngineLight.INVALID);

        global::Liberty.Engine.Thorn.D3DLight d3d = values;
        if (d3d.Type == global::Liberty.Engine.Thorn.D3DLightType.Point)
        {
            d3d.Theta = MathConstants.Pi;
            d3d.Phi = MathConstants.Pi;
        }
        light.light.set_light(d3d);
        light.light.set_position(frame.pos);
        light.light.set_orientation(LookMatrixYup(frame.orient * direction));
        light.light.enable();
        light.group = group;
        return light;
    }

    public static void DestroySceneLight(ref SceneLight? light)
    {
        if (light != null)
        {
            light.light?.Delete();
            light = null;
        }
    }

    public static void LightsCamera_LightInstance(global::System.Span<SceneLight?> lights, int count, int instance, byte group, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        EngineLight?[] found = new EngineLight?[MAX_FOUND_LIGHTS];
        global::System.Span<float> strengths = stackalloc float[MAX_FOUND_LIGHTS];
        int found_count = MAX_FOUND_LIGHTS;
        Vector position = DALib.Engine.GetPosition(instance);
        SelectLights(lights, count, position, LIGHT_REACH, group, LIGHTS_PER_INSTANCE, found, strengths, ref found_count);
        EngineLight.update_all(found, (uint)found_count, camera, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
    }

    public static void LightsCamera_LightsOff()
    {
        EngineLight.disable_all();
    }

    public static void LightsCamera_LoadBulbTextures()
    {
        int library = LoadTextureLibrary("fx\\efx.txm");
        uint name = 0;
        name = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi("bulb"));
        if (ClientDALib.TextureLib!.GetTextureIdByCrc(name, true, out uint bulbId) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            bulbTexture = bulbId;
        }
        name = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi("shine"));
        if (ClientDALib.TextureLib.GetTextureIdByCrc(name, true, out uint shineId) == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            shineTexture = shineId;
        }
        ClientDALib.TextureLib.FreeLibrary((uint)library);
    }

    public static void LightsCamera_ReleaseBulbTextures()
    {
        if (bulbTexture != 0)
        {
            ClientDALib.TextureLib!.ReleaseTexture(bulbTexture);
            bulbTexture = 0;
        }
        if (shineTexture != 0)
        {
            ClientDALib.TextureLib!.ReleaseTexture(shineTexture);
            shineTexture = 0;
        }
    }

    public static void DrawLightBulbs(global::System.Span<LightBulb?> bulbs, int count, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_EFFECTS) == 0 || GetConfigOption((int)CONFIG_FLASHLIGHTS) == 0 || count == 0)
        {
            return;
        }

        glViewportCamera(camera, "Lancer/supt/LightsCamera.cpp", 501);
        glCamera(camera);
        glDisable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, GL_ONE);
        glDepthMask(0);
        glEnable(GL_DEPTH_TEST);
        glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        glDisable(GL_FOG);

        global::Liberty.Graphics.Textures.TextureFrame shine;
        ClientDALib.TextureLib!.GetFrame(shineTexture, 0, out shine);
        glBindTexture(shine.Texture);
        glBegin(GL_QUADS);
        for (int i = 0; i < count; i++)
        {
            bulbs[i]!.draw_shine(camera);
        }
        glEnd();

        global::Liberty.Graphics.Textures.TextureFrame bulb;
        ClientDALib.TextureLib.GetFrame(bulbTexture, 0, out bulb);
        glBindTexture(bulb.Texture);
        glBegin(GL_QUADS);
        for (int i = 0; i < count; i++)
        {
            bulbs[i]!.draw_bulb(camera);
        }
        glEnd();

        glDepthFunc(global::Liberty.Graphics.D3D8Values.CompareLess);
        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
        glEnable(GL_CULL_FACE);
        glEnable(GL_BLEND);
        glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
    }
}

internal static partial class LightsCamera_cpp
{
    internal const float LIGHT_REACH = 10000.0f;
    internal const int MAX_FOUND_LIGHTS = 64;
    internal const int LIGHTS_PER_INSTANCE = 4;
    internal const int MAX_HARDPOINT_BULBS = 32;
    internal static uint bulbTexture = 0;
    internal static uint shineTexture = 0;

    internal static bool LightStrength(global::Liberty.Engine.Thorn.D3DLight light, in Vector position, in Vector direction, in Vector point, float radius, ref float strength)
    {
        if (light.Type == global::Liberty.Engine.Thorn.D3DLightType.Directional)
        {
            strength = 3.0f;
            return true;
        }

        double range_sq = light.Range * light.Range;
        if ((float)range_sq == 0.0f)
        {
            strength = 0.0f;
            return false;
        }

        Vector d = point - position;
        float dist_sq = d.MagnitudeSquared();
        float scale = 2.0f;
        if (light.Type != global::Liberty.Engine.Thorn.D3DLightType.Point && dist_sq >= 0.00001)
        {
            float cosine = (float)(Vector.Dot(direction, d) / global::System.Math.Sqrt(dist_sq));
            if (global::System.Math.Cos(light.Phi * 0.5f) >= cosine)
            {
                scale = cosine;
            }
        }
        strength = (float)(scale - dist_sq / range_sq);
        return true;
    }

    internal static void SelectLights(global::System.Span<SceneLight?> lights, int count, in Vector point, float radius, byte group, int max, global::System.Span<EngineLight?> found, global::System.Span<float> strengths, ref int found_count)
    {
        int size = found_count;
        for (int i = 0; i < size; i++)
        {
            found[i] = null;
            strengths[i] = 0.0f;
        }
        found_count = 0;

        for (int i = 0; i < count; i++)
        {
            SceneLight? light = lights[i];
            if (light == null || light.light == null || light.group != group)
            {
                continue;
            }

            float strength = 0;
            EngineLight engine_light = light.light;
            if (!LightStrength(engine_light.light, engine_light.transform.Translation,
                engine_light.get_direction(in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>()), point, radius, ref strength))
            {
                continue;
            }

            int j = 0;
            while (j < found_count && strength < strengths[j])
            {
                j++;
            }
            if (j == size)
            {
                continue;
            }
            if (found_count < size)
            {
                found_count++;
            }
            for (int k = found_count - 1; k > j; k--)
            {
                found[k] = found[k - 1];
                strengths[k] = strengths[k - 1];
            }
            found[j] = engine_light;
            strengths[j] = strength;
        }

        if (found_count > max)
        {
            found_count = max;
        }
    }

    internal static void DrawBillboard(in Vector center, in Vector right, in Vector up)
    {
        Vector v;
        glTexCoord2f(0.0f, 0.0f);
        v = center - right + up;
        glVertex3fv(v);
        glTexCoord2f(1.0f, 0.0f);
        v = center + right + up;
        glVertex3fv(v);
        glTexCoord2f(1.0f, 1.0f);
        v = center + right - up;
        glVertex3fv(v);
        glTexCoord2f(0.0f, 1.0f);
        v = center - right - up;
        glVertex3fv(v);
    }
}
