using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Flight;

public class FlashLight : Effect
{
    public override bool IsActive() => ShownThisFrame;

    public ArchetypeClient.Light Equipment { get => field ?? throw new InvalidOperationException("The flash light has no equipment."); private set; }
    public float OnFraction;
    public float Rate;
    public float Phase;
    public float Intensity;
    public bool Headlight;
    public readonly QuadImage Image = new();
    public HeadLight? Light;

    public FlashLight(bool headlight) : base(EffectType.Flashlight) => this.Headlight = headlight;

    public override void Delete()
    {
        if (Light != null)
        {
            Light.Disable();
            Light.Release();
            Light = null;
        }
        base.Delete();
    }

    public bool Init(ArchetypeClient.Light equipment)
    {
        Equipment = equipment;
        Rate = 0.0f;
        OnFraction = 1.0f;

        ArchetypeClient.Light light = equipment;
        float delay = light.AverageDelay * SpaceRandom.Range(0.9f, 1.1f);
        if (delay > 0.0f)
        {
            Rate = 1.0f / delay;
            OnFraction = Rate * (delay < light.BlinkDuration ? delay : light.BlinkDuration);
        }

        Phase = (float)SpaceRandom.NextFraction();
        Intensity = 1.0f;

        Image.CopyFrom(new QuadImage());
        if (ShapeMap.Effects.FindShape("shine") is { } shape)
        {
            Image.CopyFrom(QuadImage.FromFrame(shape.Texture.Frame(0)));
        }

        if (light.Intensity > 0.0f)
        {
            if (Rate != 0.0f)
            {
                Log.Warning("FlashLight: real light sources no longer blink");
            }

            if (Headlight)
            {
                Light = new HeadLight(this);
                if (!Light.Setup(light))
                {
                    Light.Release();
                    Light = null;
                }
            }
        }
        return true;
    }

    public override bool UpdateVisibility(float seconds, IRenderCamera camera)
    {
        bool shown = ShownThisFrame;
        ShownThisFrame = false;
        return shown;
    }

    public override bool Update(float seconds, IRenderCamera camera)
    {
        if (Rate != 0.0f)
        {
            Phase += seconds * Rate;
            if (Phase >= 1.0f)
            {
                Phase = Phase - MathF.Floor(Phase);
            }

            float brightness = Phase;
            if (brightness > OnFraction)
            {
                brightness = 0.0f;
            }
            else
            {
                brightness *= 2.0f / OnFraction;
                if (brightness > 1.0f)
                {
                    brightness = 2.0f - brightness;
                }
            }
            Intensity = brightness;
        }
        return true;
    }

    public void DrawFlare(IRenderCamera camera)
    {
        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        QuadCache.GetBatch(Image, QuadBlend.Additive, true);

        float alpha = 1.0f;
        ArchetypeClient.Light equipment = Equipment;
        if (equipment.FlareConeMin > equipment.FlareConeMax)
        {
            Vector direction = world.Translation - camera.Position;
            float inverseLength = (float)(1.0f / Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z));
            direction.X *= inverseLength;
            direction.Y *= inverseLength;
            direction.Z *= inverseLength;
            float cosine = Vector.Dot(direction, world.Orientation.GetK());
            if (cosine < equipment.FlareConeMax)
            {
                alpha = 0.0f;
            }
            else if (cosine < equipment.FlareConeMin)
            {
                alpha = (cosine - equipment.FlareConeMax) / (equipment.FlareConeMin - equipment.FlareConeMax);
            }
        }

        Vector glow = equipment.GlowColor * Intensity;
        Vector color = equipment.MinColor + (equipment.Color - equipment.MinColor) * Intensity;
        glow *= alpha;
        QuadCache.AddFlare(camera, world.Translation, stackalloc float[] { color.X, color.Y, color.Z }, stackalloc float[] { glow.X, glow.Y, glow.Z },
            equipment.BulbSize, equipment.GlowSize);
    }

    public override void Draw(IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.FlashLights))
        {
            return;
        }
        if (Intensity < 0.0f)
        {
            return;
        }
        if (ClientConfig.GetOption(ConfigOption.FlashLights) == 1)
        {
            DrawFlare(camera);
        }
    }

    public override float GetSphere(ref Vector center)
    {
        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        center = world.Translation;
        ArchetypeClient.Light equipment = Equipment;
        return equipment.GlowSize > equipment.BulbSize ? equipment.GlowSize : equipment.BulbSize;
    }
}
