
namespace Liberty.Client;
using static Liberty.Client.ScriptScene_cpp;

public partial class Thorn_Scene
{
    public Thorn_Scene(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        ambient = ((global::Liberty.Engine.Thorn.ThornSceneEntity)entity).Props.Ambient;
    }

    public override void SetFogOn(bool on)
    {
        bool enabled = RtcSlider.is_enabled("fog");
        fog.on = on && enabled;
    }

    public override void get_fog_on(ref bool on)
    {
        on = fog.is_active();
    }

    public override void SetFogColor(global::Liberty.Engine.Thorn.LightRgb color)
    {
        fog.color = (uint)((color.R & 0xFF) << 16 | (color.G & 0xFF) << 8 | (color.B & 0xFF));
    }

    public override void get_fog_color(ref global::Liberty.Engine.Thorn.LightRgb color)
    {
        color.R = (int)((fog.color >> 16) & 0xFF);
        color.G = (int)((fog.color >> 8) & 0xFF);
        color.B = (int)(fog.color & 0xFF);
    }

    public override void SetFogRange(float start, float end, float density)
    {
        fog.start = start;
        fog.end = end;
        fog.density = density;
    }

    public override void get_fog_range(ref float start, ref float end, ref float density)
    {
        start = fog.start;
        end = fog.end;
        density = fog.density;
    }

    public override void SetFogMode(bool table, uint mode)
    {
        if (table)
        {
            fog.table_mode = mode;
            fog.vertex_mode = 0;
        }
        else
        {
            fog.table_mode = 0;
            fog.vertex_mode = mode;
        }
    }

    public override void get_fog_mode(ref bool table, ref uint mode)
    {
        if (fog.vertex_mode != 0)
        {
            table = false;
            mode = fog.vertex_mode;
        }
        else
        {
            table = true;
            mode = fog.table_mode;
        }
    }

    public override void GetFogProperties(ref global::Liberty.Engine.Thorn.ThornFogProperties props)
    {
        get_fog_on(ref props.FogOn);
        get_fog_color(ref props.FogColor);
        get_fog_range(ref props.FogStart, ref props.FogEnd, ref props.FogDensity);
        get_fog_mode(ref props.FogTable, ref props.FogMode);
    }

    public virtual void set_ambient(global::Liberty.Engine.Thorn.LightRgb ambient)
    {
        this.ambient = ambient;
    }

    public virtual void get_ambient(ref global::Liberty.Engine.Thorn.LightRgb ambient)
    {
        ambient = this.ambient;
    }

    public override void SetReverb(uint environment, float volume, float decay, float damping)
    {
        if (ClientDALib.Sound != null)
        {
            ClientDALib.Sound.SetMasterReverb(environment, volume, decay, damping);
        }
    }

    public override void GetReverb(ref uint environment, ref float volume, ref float decay, ref float damping)
    {
        if (ClientDALib.Sound != null)
        {
            ClientDALib.Sound.GetMasterReverb(out environment, out volume, out decay, out damping);
        }
    }
}

public static partial class Globals
{
    public static void SceneFog_Reset()
    {
        fog.reset();
    }

    public static bool SceneFog_IsOn()
    {
        return fog.is_active();
    }

    public static void SceneFog_Apply()
    {
        fog.apply();
    }
}

internal static partial class ScriptScene_cpp
{
    public partial class SceneFog
    {
        public void reset()
        {
            on = false;
            color = 0;
            start = 0;
            end = 0;
            density = 0;
            table_mode = 0;
            vertex_mode = 0;
        }

        public bool is_active()
        {
            bool active = on && GetConfigOption((int)CONFIG_EFFECTS) != 0 && GetConfigOption((int)CONFIG_NEBULA) != 0;
            if (active && table_mode != 0)
            {
                uint w = 0;
                ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.FogW, out w);
                active = w != 0;
            }
            return active;
        }

        public void apply()
        {
            uint active = is_active() ? 1u : 0u;
            if (active != 0)
            {
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnable, active);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogColor, color);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogStart, global::System.BitConverter.SingleToUInt32Bits(start));
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogEnd, global::System.BitConverter.SingleToUInt32Bits(end));
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogDensity, global::System.BitConverter.SingleToUInt32Bits(density));
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogTableMode, table_mode);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.FogVertexMode, vertex_mode);
            }
            else
            {
                glDisable(GL_FOG);
            }
        }

        public bool on = false;
        public uint color = 0;
        public float start = 0;
        public float end = 0;
        public float density = 0;
        public uint table_mode = 0;
        public uint vertex_mode = 0;
    }

    internal static SceneFog fog = new();
}
