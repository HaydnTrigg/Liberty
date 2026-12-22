use liberty_files::profile::ProfileSection;

use crate::RenderPipeline;

#[derive(Clone, Debug)]
pub(crate) struct PipelineOptions {
    pub textures: bool,
    pub texture_levels: bool,
    pub last_stage: u32,
    pub view_space_lights: bool,
    pub clear_color: u32,
    pub clear_depth: f32,
    pub broken_modulate_2x: bool,
    pub broken_flip: bool,
}

impl PipelineOptions {
    pub fn read(profile: &ProfileSection) -> PipelineOptions {
        PipelineOptions {
            textures: profile.get_bool("TEXTURE", true),
            texture_levels: profile.get_bool("TEXTURE_LOD", true),
            last_stage: profile
                .get_unsigned(
                    "BROKEN_MULTITEXTURE",
                    RenderPipeline::STAGE_COUNT as u32 - 1,
                )
                .min(RenderPipeline::STAGE_COUNT as u32 - 1),
            view_space_lights: profile.get_bool("VIEWSPACE_LIGHTS", true),
            clear_color: profile.get_unsigned("CLEAR_COLOR", 0),
            clear_depth: profile.get_float("CLEAR_ZDEPTH", 1.0),
            broken_modulate_2x: profile.get_bool("BROKEN_MOD2X", false),
            broken_flip: profile.get_bool("BROKEN_FLIP", false),
        }
    }
}
