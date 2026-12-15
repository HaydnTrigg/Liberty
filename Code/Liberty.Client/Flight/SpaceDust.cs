using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public static class SpaceDust
{
    public static void SetSystem(in CacheString dust)
    {
        s_systemDust = dust;
        s_systemCountHigh = 80;
        s_systemCountLow = 30;
        s_zoneDust.Clear();
        s_zoneCount = 0;
        s_fadingCount = 0;
    }

    public static void Shutdown()
    {
        ReleaseZone();
        Release(ref s_systemEffect);
        s_systemDust.Clear();
        s_systemCountHigh = 0;
    }

    public static void Update(Universe.StarSystem? system, global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Background))
        {
            ReleaseZone();
            Release(ref s_systemEffect);
            return;
        }

        Transform local = Transform.Identity;
        local.Translation = new Vector(0.0f, 0.0f, (float)s_distance);
        Transform world = new Transform(camera.Orientation, camera.Position) * local;

        if (s_detail > 0.75f)
        {
            CacheString dust = new CacheString();
            int count = 0;
            float strength = 1.0f;
            if (system != null)
            {
                Universe.Zone? zone = system.FindZoneWithProperties(world.Translation, ZoneProperties.Spacedust);
                if (zone != null)
                {
                    if (!zone.GetSpacedust(ref dust, ref count))
                    {
                        GameLog.Warning("zone flagged as PROP_DUST_ZONE but has no dust");
                    }
                    if (count == 0)
                    {
                        count = 50;
                    }
                    strength = zone.GetImmersion(world.Translation);
                }
            }

            if (dust.Value != s_zoneDust.Value)
            {
                s_zoneDust = dust;
                if (s_fadingEffect != null)
                {
                    s_fadingEffect.Stop();
                    s_fadingEffect.Release();
                }
                s_fadingEffect = s_zoneEffect;
                s_fadingCount = s_zoneCount;
                s_zoneEffect = null;
                if (dust.Value.Length != 0)
                {
                    Create(ref s_zoneEffect, dust);
                }
            }

            s_zoneCount = count;
            if (s_fadingEffect != null)
            {
                float fading = s_fadingCount * 0.002f * (1.0f - strength);
                if (fading <= 1e-5)
                {
                    Release(ref s_fadingEffect);
                }
                else
                {
                    Show(s_fadingEffect, world, fading);
                }
            }

            if (s_zoneEffect != null)
            {
                Show(s_zoneEffect, world, s_zoneCount * 0.002f * strength);
            }
        }
        else
        {
            ReleaseZone();
        }

        if (s_systemEffect != null)
        {
            Show(s_systemEffect, world, (float)(((1.0 - s_detail) * s_systemCountLow + s_systemCountHigh * s_detail) * 0.002));
        }
        else if (s_systemDust.Value.Length != 0)
        {
            Create(ref s_systemEffect, s_systemDust);
        }
    }

    internal static float s_detail = 1.0f;
    internal static int s_distance = -60;
    internal static CacheString s_systemDust = new();
    internal static CacheString s_zoneDust = new();
    internal static int s_systemCountHigh = 0;
    internal static int s_systemCountLow = 0;
    internal static int s_zoneCount = 0;
    internal static int s_fadingCount = 0;
    internal static Effect? s_systemEffect;
    internal static Effect? s_zoneEffect;
    internal static Effect? s_fadingEffect;

    internal static void Create(ref Effect? effect, in CacheString name)
    {
        effect = new ParticleEffect(EffectType.None);
        EffectArchetype? archetype = EffectArchetype.Find(NicknameId.Create(name.Value));
        if (archetype != null)
        {
            effect.StartEffect(archetype);
        }
        else
        {
            GameLog.Error($"no archetype found for effect named \"{name.Value}\" in space dust");
        }
    }

    internal static void Release(ref Effect? effect)
    {
        if (effect != null)
        {
            effect.Stop();
            effect.Release();
            effect = null;
        }
    }

    internal static void Show(Effect effect, in Transform world, float strength)
    {
        effect.Transform = world;
        effect.SetStrength(strength);
        effect.Show();
    }

    internal static void ReleaseZone()
    {
        Release(ref s_fadingEffect);
        Release(ref s_zoneEffect);
        s_zoneDust.Clear();
        s_zoneCount = 0;
        s_fadingCount = 0;
    }

    internal const StringId DustNameTextId = (StringId)1402;

    public class SpaceDustDetailOption : PerformanceOptions.CallbackClass
    {
        public SpaceDustDetailOption() : base("space_dust_detail")
        {
            NameTextId = DustNameTextId;
        }

        public override void Apply(float setting)
        {
            s_detail = setting;
        }
    }
}
