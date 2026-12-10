
namespace Liberty.Client;
using static Liberty.Client.SpaceDust_cpp;

public static partial class Globals
{
    public static void SpaceDust_SetSystem(in CacheString dust)
    {
        systemDust = dust;
        systemCountHigh = 80;
        systemCountLow = 30;
        zoneDust.clear();
        zoneCount = 0;
        fadingCount = 0;
    }

    public static void SpaceDust_Shutdown()
    {
        ReleaseZoneDust();
        ReleaseDust(ref systemEffect);
        systemDust.clear();
        systemCountHigh = 0;
    }

    public static void SpaceDust_Update(Universe.ISystem? system, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (GetConfigOption(25) == 0)
        {
            ReleaseZoneDust();
            ReleaseDust(ref systemEffect);
            return;
        }

        Transform local = Transform.Identity;
        local.Translation = new Vector(0.0f, 0.0f, (float)distance);
        Transform world = new Transform(camera.Orientation, camera.Position) * local;

        if (detail > 0.75f)
        {
            CacheString dust = new CacheString();
            int count = 0;
            float strength = 1.0f;
            if (system != null)
            {
                Universe.IZone? zone = system.find_zone_with_properties(world.Translation, ZONE_PROPERTY_DUST);
                if (zone != null)
                {
                    if (!zone.get_spacedust(ref dust, ref count))
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s", "Lancer/space/SpaceDust.cpp", 127,
                            "zone flagged as PROP_DUST_ZONE but has no dust");
                    }
                    if (count == 0)
                    {
                        count = 50;
                    }
                    strength = zone.get_immersion(world.Translation);
                }
            }

            if (dust.value != zoneDust.value)
            {
                zoneDust = dust;
                if (fadingEffect != null)
                {
                    fadingEffect.stop();
                    fadingEffect.release();
                }
                fadingEffect = zoneEffect;
                fadingCount = zoneCount;
                zoneEffect = null;
                if (dust.value.Length != 0)
                {
                    CreateDust(ref zoneEffect, dust);
                }
            }

            zoneCount = count;
            if (fadingEffect != null)
            {
                float fading = fadingCount * 0.002f * (1.0f - strength);
                if (fading <= 1e-5)
                {
                    ReleaseDust(ref fadingEffect);
                }
                else
                {
                    ShowDust(fadingEffect, world, fading);
                }
            }

            if (zoneEffect != null)
            {
                ShowDust(zoneEffect, world, zoneCount * 0.002f * strength);
            }
        }
        else
        {
            ReleaseZoneDust();
        }

        if (systemEffect != null)
        {
            ShowDust(systemEffect, world, (float)(((1.0 - detail) * systemCountLow + systemCountHigh * detail) * 0.002));
        }
        else if (systemDust.value.Length != 0)
        {
            CreateDust(ref systemEffect, systemDust);
        }
    }
}

internal static partial class SpaceDust_cpp
{
    internal const uint ZONE_PROPERTY_DUST = 0x200000;
    internal static float detail = 1.0f;
    internal static int distance = -60;
    internal static CacheString systemDust = new();
    internal static CacheString zoneDust = new();
    internal static int systemCountHigh = 0;
    internal static int systemCountLow = 0;
    internal static int zoneCount = 0;
    internal static int fadingCount = 0;
    internal static Effect? systemEffect;
    internal static Effect? zoneEffect;
    internal static Effect? fadingEffect;

    internal static void CreateDust(ref Effect? effect, in CacheString name)
    {
        effect = new ParticleEffect(0);
        EffectArch? arch = EffectArch_Find(CreateID(name.value));
        if (arch != null)
        {
            effect.start_effect(arch);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/space/SpaceDust.cpp", 52,
                CFormat.Sprintf("no archetype found for effect named \"%s\" in space dust", name.value));
        }
    }

    internal static void ReleaseDust(ref Effect? effect)
    {
        if (effect != null)
        {
            effect.stop();
            effect.release();
            effect = null;
        }
    }

    internal static void ShowDust(Effect? effect, in Transform world, float count)
    {
        effect.transform = world;
        effect.set_strength(count);
        effect.show();
    }

    internal static void ReleaseZoneDust()
    {
        ReleaseDust(ref fadingEffect);
        ReleaseDust(ref zoneEffect);
        zoneDust.clear();
        zoneCount = 0;
        fadingCount = 0;
    }

    public partial class SpaceDustPerf : PerfOptions.CallbackClass
    {
        public SpaceDustPerf() : base("space_dust_detail")
        {
            ids_name = 1402;
        }

        public override void apply(float v)
        {
            detail = v;
        }
    }

    internal static PerfOptions.Registrar spaceDustOption;
}
