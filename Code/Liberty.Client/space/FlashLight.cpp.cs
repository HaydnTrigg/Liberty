
namespace Liberty.Client;
using static Liberty.Client.FlashLight_cpp;

public partial class FlashLight
{
    public FlashLight(bool headlight) : base(EFT_FLASHLIGHT)
    {
        this.headlight = headlight;
        light = null;
    }

    protected override void Destruct()
    {
        if (light != null)
        {
            light.disable();
            light.release();
            light = null;
        }
        base.Destruct();
    }

    public bool init(Archetype_Client.CliEQLight? equipment)
    {
        arch = equipment;
        rate = 0.0f;
        onFraction = 1.0f;

        float delay = arch.avgDelay * RandRange(0.9f, 1.1f);
        if (delay > 0.0f)
        {
            rate = 1.0f / delay;
            onFraction = rate * (delay < arch.blinkDuration ? delay : arch.blinkDuration);
        }

        phase = (float)frand();
        intensity = 1.0f;

        image.CopyFrom(new QuadImage());
        Shape? shape = effectShapes.find_shape("shine");
        if (shape != null)
        {
            ClientDALib.TextureLib!.GetFrame(shape.texture, 0, out global::Liberty.Graphics.Textures.TextureFrame frame);
            image.CopyFrom(ToQuadImage(frame));
        }

        if (arch.intensity > 0.0f)
        {
            if (rate != 0.0f)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/FlashLight.cpp", 95,
                    "CliEquipLight: real light sources so no longer blink");
            }

            if (headlight)
            {
                light = new HeadLight(this);
                if (!light.setup(arch))
                {
                    light.release();
                    light = null;
                }
            }
        }
        return true;
    }

    public override bool update_visibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        bool shown = thisFrame;
        thisFrame = false;
        return shown;
    }

    public override bool update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (rate != 0.0f)
        {
            phase += seconds * rate;
            if (phase >= 1.0f)
            {
                phase = phase - global::System.MathF.Floor(phase);
            }

            float t = phase;
            if (t > onFraction)
            {
                t = 0.0f;
            }
            else
            {
                t *= 2.0f / onFraction;
                if (t > 1.0f)
                {
                    t = 2.0f - t;
                }
            }
            intensity = t;
        }
        return true;
    }

    public bool draw_flare(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Transform world = Transform.Identity;
        get_world_transform(ref world);
        QuadCache.GetBatch(image, 1, true);

        float alpha = 1.0f;
        if (arch.flareConeMin > arch.flareConeMax)
        {
            Vector dir = world.Translation - camera.Position;
            float inv_m = (float)(1.0f / global::System.Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y + dir.Z * dir.Z));
            dir.X *= inv_m;
            dir.Y *= inv_m;
            dir.Z *= inv_m;
            float cosine = Vector.Dot(dir, world.Orientation.GetK());
            if (cosine < arch.flareConeMax)
            {
                alpha = 0.0f;
            }
            else if (cosine < arch.flareConeMin)
            {
                alpha = (cosine - arch.flareConeMax) / (arch.flareConeMin - arch.flareConeMax);
            }
        }

        Vector glow = arch.glowColor * intensity;
        Vector color = arch.minColor + (arch.color - arch.minColor) * intensity;
        glow *= alpha;
        QuadCache.AddFlare(camera, world.Translation, stackalloc float[] { color.X, color.Y, color.Z }, stackalloc float[] { glow.X, glow.Y, glow.Z },
            arch.bulbSize, arch.glowSize);
        return true;
    }

    public override bool draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption((int)CONFIG_FLASHLIGHTS) == 0)
        {
            return false;
        }
        if (intensity < 0.0f)
        {
            return false;
        }
        if (GetConfigOption((int)CONFIG_FLASHLIGHTS) == 1)
        {
            return draw_flare(camera);
        }
        return true;
    }

    public override float get_sphere(ref Vector center)
    {
        Transform world = Transform.Identity;
        get_world_transform(ref world);
        center = world.Translation;
        return arch.glowSize > arch.bulbSize ? arch.glowSize : arch.bulbSize;
    }
}

public partial class HeadLight
{
    public bool setup(Archetype_Client.CliEQLight? arch)
    {
        RGB rgb = default;
        rgb.r = ColorByte(arch.color.X);
        rgb.g = ColorByte(arch.color.Y);
        rgb.b = ColorByte(arch.color.Z);
        set_color(rgb);
        set_falloff(arch.intensity);
        if (arch.lightsourceCone < 180.0f)
        {
            set_type(EngineLight.SPOT, true);
            set_cone(arch.lightsourceCone);
        }
        else
        {
            set_type(EngineLight.POINT, true);
        }
        return enable();
    }

    public override void update(float seconds)
    {
        base.update(seconds);
        Transform world = Transform.Identity;
        owner.get_world_transform(ref world);
        set_transform(world);
    }
}

internal static partial class FlashLight_cpp
{
}
