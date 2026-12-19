using Liberty.Client.Audio;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;
using Liberty.Platform;

namespace Liberty.Client.Bases;

public class ThornScene : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public LightRgb Ambient;

    public ThornScene(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity) =>
        Ambient = ((ThornSceneEntity)entity).Properties.Ambient;

    public override void SetFogOn(bool isOn)
    {
        bool sliderEnabled = RtcSlider.IsEnabled("fog");
        s_fog.Enabled = isOn && sliderEnabled;
    }

    public override void SetFogColor(LightRgb color) => s_fog.Color = (uint)((color.R & 0xFF) << 16 | (color.G & 0xFF) << 8 | (color.B & 0xFF));

    public override void SetFogRange(float start, float end, float density)
    {
        s_fog.Start = start;
        s_fog.End = end;
        s_fog.Density = density;
    }

    public override void SetFogMode(bool table, FogMode mode)
    {
        if (table)
        {
            s_fog.TableMode = mode;
            s_fog.VertexMode = FogMode.None;
        }
        else
        {
            s_fog.TableMode = FogMode.None;
            s_fog.VertexMode = mode;
        }
    }

    public override ThornFogProperties GetFogProperties(ThornFogProperties properties)
    {
        bool vertex = s_fog.VertexMode != FogMode.None;
        return new()
        {
            FogOn = s_fog.IsActive(),
            FogColor = new() { R = (int)((s_fog.Color >> 16) & 0xFF), G = (int)((s_fog.Color >> 8) & 0xFF), B = (int)(s_fog.Color & 0xFF) },
            FogStart = s_fog.Start,
            FogEnd = s_fog.End,
            FogDensity = s_fog.Density,
            FogTable = !vertex,
            FogMode = vertex ? s_fog.VertexMode : s_fog.TableMode,
        };
    }

    public override void SetReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public override ThornReverbProperties GetReverb(ThornReverbProperties reverb)
    {
        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.GetMasterReverb(out reverb.Environment, out reverb.Volume, out reverb.Decay, out reverb.Damping);
        }
        return reverb;
    }

    public static void ResetFog() => s_fog.Reset();

    public static bool IsFogOn() => s_fog.IsActive();

    public static void ApplyFog() => s_fog.Apply();

    public class SceneFog
    {
        public void Reset()
        {
            Enabled = false;
            Color = 0;
            Start = 0;
            End = 0;
            Density = 0;
            TableMode = FogMode.None;
            VertexMode = FogMode.None;
        }

        public bool IsActive()
        {
            bool active = Enabled && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Nebula);
            if (active && TableMode != FogMode.None)
            {
                active = RenderHost.Pipeline.Abilities.FogW;
            }
            return active;
        }

        public void Apply()
        {
            if (IsActive())
            {
                RenderHost.Pipeline.States.FogEnable = true;
                RenderHost.Pipeline.States.FogColor = Color;
                RenderHost.Pipeline.States.FogStart = Start;
                RenderHost.Pipeline.States.FogEnd = End;
                RenderHost.Pipeline.States.FogDensity = Density;
                RenderHost.Pipeline.States.FogTableMode = TableMode;
                RenderHost.Pipeline.States.FogVertexMode = VertexMode;
            }
            else
            {
                OpenGl.Disable(GlCapability.Fog);
            }
        }

        public bool Enabled;

        public uint Color;

        public float Start;

        public float End;

        public float Density;

        public FogMode TableMode;

        public FogMode VertexMode;
    }

    internal static readonly SceneFog s_fog = new();
}
