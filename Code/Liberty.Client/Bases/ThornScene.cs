using Liberty.Client.Audio;
using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ThornScene : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public global::Liberty.Engine.Thorn.LightRgb Ambient;

    public ThornScene(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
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

    public override void SetFogMode(bool table, uint mode)
    {
        if (table)
        {
            s_fog.TableMode = mode;
            s_fog.VertexMode = 0;
        }
        else
        {
            s_fog.TableMode = 0;
            s_fog.VertexMode = mode;
        }
    }

    public override void GetFogMode(ref bool table, ref uint mode)
    {
        if (s_fog.VertexMode != 0)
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

    public override void SetReverb(uint environment, float volume, float decay, float damping)
    {
        if (ClientSoundManager.Current != null)
        {
            ClientSoundManager.Current.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public override void GetReverb(ref uint environment, ref float volume, ref float decay, ref float damping)
    {
        if (ClientSoundManager.Current != null)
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
            TableMode = 0;
            VertexMode = 0;
        }

        public bool IsActive()
        {
            bool active = Enabled && ClientConfig.IsOptionOn(ConfigOption.Effects) && ClientConfig.IsOptionOn(ConfigOption.Nebula);
            if (active && TableMode != 0)
            {
                uint fogW = 0;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.FogW, out fogW);
                active = fogW != 0;
            }
            return active;
        }

        public void Apply()
        {
            uint active = IsActive() ? 1u : 0u;
            if (active != 0)
            {
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, active);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, Color);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, global::System.BitConverter.SingleToUInt32Bits(Start));
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, global::System.BitConverter.SingleToUInt32Bits(End));
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogDensity, global::System.BitConverter.SingleToUInt32Bits(Density));
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, TableMode);
                RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, VertexMode);
            }
            else
            {
                OpenGl.Disable(OpenGl.Fog);
            }
        }

        public bool Enabled = false;

        public uint Color = 0;

        public float Start = 0;

        public float End = 0;

        public float Density = 0;

        public uint TableMode = 0;

        public uint VertexMode = 0;
    }

    internal static SceneFog s_fog = new();
}
