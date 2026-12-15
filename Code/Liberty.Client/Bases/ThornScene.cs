using Liberty.Client.Audio;
using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Bases;

public class ThornScene : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public global::Liberty.Engine.Thorn.LightRgb Ambient;

    public ThornScene(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Ambient = ((global::Liberty.Engine.Thorn.ThornSceneEntity)entity).Properties.Ambient;
    }

    public override void SetFogOn(bool isOn)
    {
        bool sliderEnabled = RtcSlider.IsEnabled("fog");
        s_fog.Enabled = isOn && sliderEnabled;
    }

    public override void GetFogOn(ref bool isOn)
    {
        isOn = s_fog.IsActive();
    }

    public override void SetFogColor(global::Liberty.Engine.Thorn.LightRgb color)
    {
        s_fog.Color = (uint)((color.R & 0xFF) << 16 | (color.G & 0xFF) << 8 | (color.B & 0xFF));
    }

    public override void GetFogColor(ref global::Liberty.Engine.Thorn.LightRgb color)
    {
        color.R = (int)((s_fog.Color >> 16) & 0xFF);
        color.G = (int)((s_fog.Color >> 8) & 0xFF);
        color.B = (int)(s_fog.Color & 0xFF);
    }

    public override void SetFogRange(float start, float end, float density)
    {
        s_fog.Start = start;
        s_fog.End = end;
        s_fog.Density = density;
    }

    public override void GetFogRange(ref float start, ref float end, ref float density)
    {
        start = s_fog.Start;
        end = s_fog.End;
        density = s_fog.Density;
    }

    public override void SetFogMode(bool table, global::Liberty.Files.FogMode mode)
    {
        if (table)
        {
            s_fog.TableMode = mode;
            s_fog.VertexMode = global::Liberty.Files.FogMode.None;
        }
        else
        {
            s_fog.TableMode = global::Liberty.Files.FogMode.None;
            s_fog.VertexMode = mode;
        }
    }

    public override void GetFogMode(ref bool table, ref global::Liberty.Files.FogMode mode)
    {
        if (s_fog.VertexMode != global::Liberty.Files.FogMode.None)
        {
            table = false;
            mode = s_fog.VertexMode;
        }
        else
        {
            table = true;
            mode = s_fog.TableMode;
        }
    }

    public override void GetFogProperties(ref global::Liberty.Engine.Thorn.ThornFogProperties properties)
    {
        GetFogOn(ref properties.FogOn);
        GetFogColor(ref properties.FogColor);
        GetFogRange(ref properties.FogStart, ref properties.FogEnd, ref properties.FogDensity);
        GetFogMode(ref properties.FogTable, ref properties.FogMode);
    }

    public override void SetReverb(EaxEnvironment environment, float volume, float decay, float damping)
    {
        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public override void GetReverb(ref EaxEnvironment environment, ref float volume, ref float decay, ref float damping)
    {
        if (ClientSoundManager.IsAvailable)
        {
            ClientSoundManager.Current.GetMasterReverb(out environment, out volume, out decay, out damping);
        }
    }

    public static void ResetFog()
    {
        s_fog.Reset();
    }

    public static bool IsFogOn()
    {
        return s_fog.IsActive();
    }

    public static void ApplyFog()
    {
        s_fog.Apply();
    }

    public class SceneFog
    {
        public void Reset()
        {
            Enabled = false;
            Color = 0;
            Start = 0;
            End = 0;
            Density = 0;
            TableMode = global::Liberty.Files.FogMode.None;
            VertexMode = global::Liberty.Files.FogMode.None;
        }

        public bool IsActive()
        {
            bool active = Enabled && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Nebula);
            if (active && TableMode != global::Liberty.Files.FogMode.None)
            {
                uint fogW = 0;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.FogW, out fogW);
                active = fogW != 0;
            }
            return active;
        }

        public void Apply()
        {
            if (IsActive())
            {
                RenderHost.Pipeline.SetFogEnable(true);
                RenderHost.Pipeline.SetFogColor(Color);
                RenderHost.Pipeline.SetFogStart(Start);
                RenderHost.Pipeline.SetFogEnd(End);
                RenderHost.Pipeline.SetFogDensity(Density);
                RenderHost.Pipeline.SetFogTableMode(TableMode);
                RenderHost.Pipeline.SetFogVertexMode(VertexMode);
            }
            else
            {
                OpenGl.Disable(GlCapability.Fog);
            }
        }

        public bool Enabled = false;

        public uint Color = 0;

        public float Start = 0;

        public float End = 0;

        public float Density = 0;

        public global::Liberty.Files.FogMode TableMode = global::Liberty.Files.FogMode.None;

        public global::Liberty.Files.FogMode VertexMode = global::Liberty.Files.FogMode.None;
    }

    internal static SceneFog s_fog = new();
}
