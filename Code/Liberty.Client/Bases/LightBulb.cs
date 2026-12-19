using System;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Engine.Cameras;
using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Client.Bases;

public class LightBulb
{
    public Vector Color;

    public Vector MinColor;

    public Vector BulbColor;

    public Vector GlowColor;

    public float Rate;

    public float Phase;

    public float BulbSize;

    public float GlowSize;

    public float OnFraction;

    public float ConeMin;

    public float ConeMax;

    public Transform Transform = Transform.Identity;

    public static void LoadTextures()
    {
        using TextureSet library = ModelLoader.LoadTextureLibrary("fx\\efx.txm");
        s_bulbTexture = RenderHost.Textures.Acquire(DacomCrc.Compute("bulb"));
        s_shineTexture = RenderHost.Textures.Acquire(DacomCrc.Compute("shine"));
    }

    public static void ReleaseTextures()
    {
        s_bulbTexture.Dispose();
        s_bulbTexture = TextureLease.None;
        s_shineTexture.Dispose();
        s_shineTexture = TextureLease.None;
    }

    public static void DrawAll(ReadOnlySpan<LightBulb> bulbs, IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Effects) || !ClientConfig.IsOptionOn(ConfigOption.FlashLights) || bulbs.Length == 0)
        {
            return;
        }

        OpenGl.SetViewportToCamera(camera);
        OpenGl.SetCamera(camera);
        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(BlendFactor.One, BlendFactor.One);
        OpenGl.DepthMask(false);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthFunction(CompareFunction.LessEqual);
        OpenGl.Disable(GlCapability.Fog);

        TextureFrame shine = s_shineTexture.Texture.Frame(0);
        OpenGl.BindTexture(shine.Texture);
        OpenGl.Begin(PrimitiveMode.Quads);
        for (int bulbIndex = 0; bulbIndex < bulbs.Length; bulbIndex++)
        {
            bulbs[bulbIndex].DrawShine(camera);
        }
        OpenGl.End();

        TextureFrame bulb = s_bulbTexture.Texture.Frame(0);
        OpenGl.BindTexture(bulb.Texture);
        OpenGl.Begin(PrimitiveMode.Quads);
        for (int bulbIndex = 0; bulbIndex < bulbs.Length; bulbIndex++)
        {
            bulbs[bulbIndex].DrawBulb(camera);
        }
        OpenGl.End();

        OpenGl.DepthFunction(CompareFunction.Less);
        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
        OpenGl.Enable(GlCapability.CullFace);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha);
    }

    internal static TextureLease s_bulbTexture = TextureLease.None;

    internal static TextureLease s_shineTexture = TextureLease.None;

    internal static void DrawBillboard(in Vector center, in Vector right, in Vector upward)
    {
        Vector value;
        OpenGl.TexCoord2f(0.0f, 0.0f);
        value = center - right + upward;
        OpenGl.Vertex3fv(value);
        OpenGl.TexCoord2f(1.0f, 0.0f);
        value = center + right + upward;
        OpenGl.Vertex3fv(value);
        OpenGl.TexCoord2f(1.0f, 1.0f);
        value = center + right - upward;
        OpenGl.Vertex3fv(value);
        OpenGl.TexCoord2f(0.0f, 1.0f);
        value = center - right - upward;
        OpenGl.Vertex3fv(value);
    }

    public LightBulb(in Vector color, in Vector minColor, float delay, float phase, float onTime, float bulbSize, float glowSize)
    {
        this.Color = color;
        this.MinColor = minColor;
        this.Phase = phase;
        this.BulbSize = bulbSize;
        this.GlowSize = glowSize;
        OnFraction = 1.0f;
        if (delay > 0.0f)
        {
            Rate = 1.0f / delay;
            OnFraction = Rate * (onTime < delay ? onTime : delay);
        }
    }

    public LightBulb(ArchetypeClient.Light archetype)
    {
        Color = archetype.Color;
        MinColor = archetype.MinColor;
        BulbSize = archetype.BulbSize;
        GlowSize = archetype.GlowSize;
        OnFraction = 1.0f;
        ConeMin = archetype.FlareConeMin;
        ConeMax = archetype.FlareConeMax;
        float delay = SpaceRandom.Range(0.9f, 1.1f) * archetype.AverageDelay;
        if (delay > 0.0f)
        {
            Rate = 1.0f / delay;
            OnFraction = Rate * (archetype.BlinkDuration > delay ? delay : archetype.BlinkDuration);
        }
        Phase = (float)SpaceRandom.NextFraction();
    }

    public void SetFrame(Csys frame) => Transform = frame.GetTransform();

    public void Update(float elapsed)
    {
        BulbColor = Color;
        GlowColor = Color;
        if (Rate == 0.0)
        {
            return;
        }

        Phase += elapsed * Rate;
        if (Phase >= 1.0)
        {
            Phase = (float)(Phase - Math.Floor(Phase));
        }

        float phase = Phase;
        if (phase > OnFraction)
        {
            phase = 0.0f;
        }
        else
        {
            phase *= 2.0f / OnFraction;
            if (phase > 1.0f)
            {
                phase = 2.0f - phase;
            }
        }
        GlowColor = Color * phase;
        BulbColor = MinColor + (Color - MinColor) * phase;
    }

    public float GetFlareAlpha(IRenderCamera camera)
    {
        if (ConeMin <= ConeMax)
        {
            return 1.0f;
        }

        Vector direction = Transform.Translation - camera.Position;
        NormalizeByDoubleRoot(ref direction);
        float cosine = Vector.Dot(direction, Transform.Orientation.GetK());
        if (cosine < ConeMax)
        {
            return 0.0f;
        }
        if (cosine < ConeMin)
        {
            return (cosine - ConeMax) / (ConeMin - ConeMax);
        }
        return 1.0f;
    }

    private static void NormalizeByDoubleRoot(ref Vector direction)
    {
        float inverseMagnitude = (float)(1.0f / Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z));
        direction.X *= inverseMagnitude;
        direction.Y *= inverseMagnitude;
        direction.Z *= inverseMagnitude;
    }

    public void DrawShine(IRenderCamera camera)
    {
        if (GlowColor.X == 0.0 && GlowColor.Y == 0.0 && GlowColor.Z == 0.0)
        {
            return;
        }

        Vector glow = GlowColor * GetFlareAlpha(camera);
        OpenGl.Color3f(glow.X, glow.Y, glow.Z);
        Matrix3 orientation = camera.Orientation;
        DrawBillboard(Transform.Translation, orientation.GetI() * GlowSize, orientation.GetJ() * GlowSize);
    }

    public void DrawBulb(IRenderCamera camera)
    {
        if (BulbColor.X == 0.0 && BulbColor.Y == 0.0 && BulbColor.Z == 0.0)
        {
            return;
        }

        OpenGl.Color3f(BulbColor.X, BulbColor.Y, BulbColor.Z);
        Matrix3 orientation = camera.Orientation;
        DrawBillboard(Transform.Translation, orientation.GetI() * BulbSize, orientation.GetJ() * BulbSize);
    }
}
