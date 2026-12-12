using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class FlashLight : Effect
{
    public override bool IsActive()
    {
        return ShownThisFrame;
    }

    public ArchetypeClient.Light? Equipment;
    public float OnFraction;
    public float Rate;
    public float Phase;
    public float Intensity;
    public bool Headlight;
    public QuadImage Image = new();
    public HeadLight? Light;

    public FlashLight(bool headlight) : base(EffectTypes.Flashlight)
    {
        this.Headlight = headlight;
        Light = null;
    }

    protected override void Destruct()
    {
        if (Light != null)
        {
            Light.Disable();
            Light.Release();
            Light = null;
        }
        base.Destruct();
    }

    public bool Init(ArchetypeClient.Light? equipment)
    {
        Equipment = equipment;
        Rate = 0.0f;
        OnFraction = 1.0f;

        float delay = Equipment.AverageDelay * SpaceRandom.Range(0.9f, 1.1f);
        if (delay > 0.0f)
        {
            Rate = 1.0f / delay;
            OnFraction = Rate * (delay < Equipment.BlinkDuration ? delay : Equipment.BlinkDuration);
        }

        Phase = (float)SpaceRandom.NextFraction();
        Intensity = 1.0f;

        Image.CopyFrom(new QuadImage());
        Shape? shape = ShapeMap.Effects.FindShape("shine");
        if (shape != null)
        {
            RenderHost.Textures!.GetFrame(shape.Texture, 0, out global::Liberty.Graphics.Textures.TextureFrame frame);
            Image.CopyFrom(QuadImage.FromFrame(frame));
        }

        if (Equipment.Intensity > 0.0f)
        {
            if (Rate != 0.0f)
            {
                GameLog.Warning("FlashLight: real light sources no longer blink");
            }

            if (Headlight)
            {
                Light = new HeadLight(this);
                if (!Light.Setup(Equipment))
                {
                    Light.Release();
                    Light = null;
                }
            }
        }
        return true;
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        bool shown = ShownThisFrame;
        ShownThisFrame = false;
        return shown;
    }

    public override bool Update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (Rate != 0.0f)
        {
            Phase += seconds * Rate;
            if (Phase >= 1.0f)
            {
                Phase = Phase - global::System.MathF.Floor(Phase);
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

    public void DrawFlare(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        QuadCache.GetBatch(Image, 1, true);

        float alpha = 1.0f;
        if (Equipment.FlareConeMin > Equipment.FlareConeMax)
        {
            Vector direction = world.Translation - camera.Position;
            float inverseLength = (float)(1.0f / global::System.Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z));
            direction.X *= inverseLength;
            direction.Y *= inverseLength;
            direction.Z *= inverseLength;
            float cosine = Vector.Dot(direction, world.Orientation.GetK());
            if (cosine < Equipment.FlareConeMax)
            {
                alpha = 0.0f;
            }
            else if (cosine < Equipment.FlareConeMin)
            {
                alpha = (cosine - Equipment.FlareConeMax) / (Equipment.FlareConeMin - Equipment.FlareConeMax);
            }
        }

        Vector glow = Equipment.GlowColor * Intensity;
        Vector color = Equipment.MinColor + (Equipment.Color - Equipment.MinColor) * Intensity;
        glow *= alpha;
        QuadCache.AddFlare(camera, world.Translation, stackalloc float[] { color.X, color.Y, color.Z }, stackalloc float[] { glow.X, glow.Y, glow.Z },
            Equipment.BulbSize, Equipment.GlowSize);
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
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
        return Equipment.GlowSize > Equipment.BulbSize ? Equipment.GlowSize : Equipment.BulbSize;
    }
}
