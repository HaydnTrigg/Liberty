
namespace Liberty.Client;

public partial class RenderStateValue
{
    public uint state;
    public uint value;
}

public partial class ScopedRenderState : global::System.IDisposable
{
    public ScopedRenderState(global::Liberty.Graphics.RenderPipeline? rp, global::Liberty.Graphics.RenderState state, uint value)
    {
        this.rp = rp;
        this.state = state;
        rp.GetRenderState(state, out old_value);
        rp.SetRenderState(state, value);
    }

    protected virtual void Destruct()
    {
        rp.SetRenderState(state, old_value);
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public global::Liberty.Graphics.RenderPipeline? rp;
    public global::Liberty.Graphics.RenderState state;
    public uint old_value;
}

public static partial class Globals
{
    public static readonly RenderStateValue[] lit_opaque_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.Lighting, value = 1 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, value = 0 },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] lit_translucent_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.Lighting, value = 1 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, value = 1 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SourceBlend, value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { state = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] unlit_opaque_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.Lighting, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, value = 0 },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] unlit_translucent_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.Lighting, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SpecularEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, value = 1 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SourceBlend, value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { state = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] vertex_color_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.ColorVertex, value = 1 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.DiffuseMaterialSource, value = global::Liberty.Graphics.D3D8Values.MaterialSourceColor1 },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] no_vertex_color_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.ColorVertex, value = 0 },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] flat_blend_states =
    {
        new() { state = (uint)global::Liberty.Graphics.RenderState.ZEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.ZWriteEnable, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.CullMode, value = global::Liberty.Graphics.D3D8Values.CullNone },
        new() { state = (uint)global::Liberty.Graphics.RenderState.Lighting, value = 0 },
        new() { state = (uint)global::Liberty.Graphics.RenderState.SourceBlend, value = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha },
        new() { state = (uint)global::Liberty.Graphics.RenderState.DestinationBlend, value = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha },
        new() { state = (uint)global::Liberty.Graphics.RenderState.AlphaBlendEnable, value = 1 },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] modulate_stage_states =
    {
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentDiffuse },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentDiffuse },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] modulate2x_stage_states =
    {
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Modulate2X },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Modulate },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { state = 0, value = 0 },
    };
    public static readonly RenderStateValue[] disabled_stage_states =
    {
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Disable },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.ColorArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaOperation, value = (uint)global::Liberty.Graphics.TextureOperation.Disable },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument1, value = global::Liberty.Graphics.D3D8Values.ArgumentTexture },
        new() { state = (uint)global::Liberty.Graphics.StageState.AlphaArgument2, value = global::Liberty.Graphics.D3D8Values.ArgumentCurrent },
        new() { state = 0, value = 0 },
    };

    public static void set_render_states(global::Liberty.Graphics.RenderPipeline? rp, RenderStateValue[] states)
    {
        for (int i = 0; states[i].state != 0; i++)
        {
            rp.SetRenderState((global::Liberty.Graphics.RenderState)states[i].state, states[i].value);
        }
    }

    public static void set_texture_stage_states(global::Liberty.Graphics.RenderPipeline? rp, uint stage, RenderStateValue[] states)
    {
        for (int i = 0; states[i].state != 0; i++)
        {
            rp.SetStageState(stage, (global::Liberty.Graphics.StageState)states[i].state, states[i].value);
        }
    }
}
