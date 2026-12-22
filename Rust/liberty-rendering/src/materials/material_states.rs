use liberty_graphics::{
    BlendFactor, CullMode, MaterialColorSource, RenderStates, StageStates, TextureArgument,
    TextureOperation,
};

pub struct MaterialStates;

impl MaterialStates {
    pub fn lit(states: &mut RenderStates, blend: bool) {
        Self::shade(states, true, blend);
    }

    pub fn unlit(states: &mut RenderStates, blend: bool) {
        Self::shade(states, false, blend);
    }

    fn shade(states: &mut RenderStates, lighting: bool, blend: bool) {
        if blend {
            Self::blend(
                states,
                lighting,
                BlendFactor::SourceAlpha,
                BlendFactor::InverseSourceAlpha,
            );
            return;
        }
        states.lighting = lighting;
        states.specular_enable = false;
        states.alpha_blend_enable = false;
    }

    pub fn blend(
        states: &mut RenderStates,
        lighting: bool,
        source: BlendFactor,
        destination: BlendFactor,
    ) {
        states.lighting = lighting;
        states.specular_enable = false;
        states.alpha_blend_enable = true;
        states.source_blend = source;
        states.destination_blend = destination;
    }

    pub fn vertex_color(states: &mut RenderStates) {
        states.color_vertex = true;
        states.diffuse_material_source = MaterialColorSource::Diffuse;
    }

    pub fn flat_blend(states: &mut RenderStates) {
        Self::blend(
            states,
            false,
            BlendFactor::SourceAlpha,
            BlendFactor::InverseSourceAlpha,
        );
        states.z_enable = false;
        states.z_write_enable = false;
        states.cull_mode = CullMode::None;
    }

    pub fn modulate(stage: &mut StageStates) {
        Self::combine(
            stage,
            TextureOperation::Modulate,
            TextureOperation::Modulate,
            TextureArgument::Diffuse,
        );
    }

    pub fn select_texture(stage: &mut StageStates) {
        Self::combine(
            stage,
            TextureOperation::SelectArgument1,
            TextureOperation::SelectArgument1,
            TextureArgument::Diffuse,
        );
    }

    pub fn detail(stage: &mut StageStates) {
        Self::combine(
            stage,
            TextureOperation::Modulate2X,
            TextureOperation::Modulate,
            TextureArgument::Current,
        );
    }

    pub fn disable(stage: &mut StageStates) {
        Self::combine(
            stage,
            TextureOperation::Disable,
            TextureOperation::Disable,
            TextureArgument::Current,
        );
    }

    pub fn modulate_current(stage: &mut StageStates) {
        Self::combine(
            stage,
            TextureOperation::Modulate,
            TextureOperation::Modulate,
            TextureArgument::Current,
        );
    }

    pub fn combine(
        stage: &mut StageStates,
        color: TextureOperation,
        alpha: TextureOperation,
        second: TextureArgument,
    ) {
        stage.color_operation = color;
        stage.color_argument1 = TextureArgument::Texture;
        stage.color_argument2 = second;
        stage.alpha_operation = alpha;
        stage.alpha_argument1 = TextureArgument::Texture;
        stage.alpha_argument2 = second;
    }
}
