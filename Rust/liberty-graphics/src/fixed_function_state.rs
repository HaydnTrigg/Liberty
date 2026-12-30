use liberty_files::profile::ProfileSection;
use liberty_platform::{FogMode, Log, LogSeverity, VertexFormat};

use crate::fixed_function::{
    BlendKey, BoundTexture, DepthStencilKey, DrawConstants, FixedFunctionConstants,
    FixedFunctionDevice, LightConstants, LightingConstants, OutputStates, PixelConstants,
    RasterizerKey, SamplerKey, StageConstants, TextureGroupKey, TransformConstants, WorldTransform,
};
use crate::graphics_device::GraphicsDevice;
use crate::interop::{DrawCall, Viewport};
use crate::state_tables::StateTables;
use crate::{
    CompareFunction, Material, MaterialColorSource, PipelineLight, PipelineTexture, RenderPipeline,
    RenderStates, ScreenArea, StageStates, TextureFilter,
};
use glam::{Mat4, Vec4};

const STAGE_COUNT: usize = RenderPipeline::STAGE_COUNT;
const ALL_STAGES: u32 = (1u32 << STAGE_COUNT) - 1;
const POINT_MAGNIFICATION: u32 = 1;
const POINT_MINIFICATION: u32 = 2;

type LightingKey = (
    bool,
    bool,
    bool,
    bool,
    bool,
    u32,
    MaterialColorSource,
    MaterialColorSource,
    MaterialColorSource,
    MaterialColorSource,
);

type PixelKey = (
    (u32, u32, u32, u32, u32, bool),
    (FogMode, FogMode, bool, bool, CompareFunction, u32, bool),
);

pub(crate) struct FixedFunctionState {
    pub render: RenderStates,
    pub stages: [StageStates; STAGE_COUNT],
    defaults: RenderStates,
    flushed_render: RenderStates,
    flushed_stages: [StageStates; STAGE_COUNT],
    texture_transforms: [Mat4; STAGE_COUNT],
    stage_textures: [PipelineTexture; STAGE_COUNT],
    light_slots: Vec<PipelineLight>,
    functions: Option<FixedFunctionDevice>,
    view: Mat4,
    projection: Mat4,
    world: Mat4,
    material: Material,
    viewport: Viewport,
    screen_area: ScreenArea,
    target_size: [u32; 2],
    transforms_dirty: bool,
    lighting_dirty: bool,
    stages_dirty: bool,
    draw_dirty: bool,
    output_dirty: bool,
    samplers_dirty: u32,
    textures_dirty: u32,
    draw_constants: DrawConstants,
    bound_format: Option<VertexFormat>,
    output: OutputStates,
    bound_textures: [Option<BoundTexture>; STAGE_COUNT],
    bound_samplers: [Option<(u64, wgpu::Sampler)>; STAGE_COUNT],
    texture_group: Option<TextureGroupKey>,
}

impl FixedFunctionState {
    pub fn new() -> Self {
        Self {
            render: RenderStates::default_states(),
            stages: [StageStates::default(); STAGE_COUNT],
            defaults: RenderStates::default_states(),
            flushed_render: RenderStates::default(),
            flushed_stages: [StageStates::default(); STAGE_COUNT],
            texture_transforms: [Mat4::ZERO; STAGE_COUNT],
            stage_textures: std::array::from_fn(|_| PipelineTexture::none()),
            light_slots: Vec::new(),
            functions: None,
            view: Mat4::IDENTITY,
            projection: Mat4::IDENTITY,
            world: Mat4::IDENTITY,
            material: Material::default(),
            viewport: Viewport::default(),
            screen_area: ScreenArea::default(),
            target_size: [0, 0],
            transforms_dirty: true,
            lighting_dirty: true,
            stages_dirty: true,
            draw_dirty: true,
            output_dirty: true,
            samplers_dirty: ALL_STAGES,
            textures_dirty: ALL_STAGES,
            draw_constants: DrawConstants::default(),
            bound_format: None,
            output: OutputStates::default(),
            bound_textures: std::array::from_fn(|_| None),
            bound_samplers: std::array::from_fn(|_| None),
            texture_group: None,
        }
    }

    pub fn functions(&mut self) -> &mut FixedFunctionDevice {
        self.functions
            .as_mut()
            .expect("The pipeline has no fixed function objects.")
    }

    pub fn has_functions(&self) -> bool {
        self.functions.is_some()
    }

    pub fn view(&self) -> Mat4 {
        self.view
    }

    pub fn world(&self) -> Mat4 {
        self.world
    }

    pub fn projection(&self) -> Mat4 {
        self.projection
    }

    pub fn set_projection(&mut self, value: Mat4) {
        self.projection = value;
        self.transforms_dirty = true;
        self.draw_dirty = true;
    }

    pub fn material(&self) -> Material {
        self.material
    }

    pub fn set_material(&mut self, value: Material) {
        self.material = value;
        self.lighting_dirty = true;
    }

    pub fn viewport(&self) -> Viewport {
        self.viewport
    }

    pub fn set_viewport(&mut self, value: Viewport) {
        self.viewport = value;
        self.output_dirty = true;
        self.draw_dirty = true;
    }

    pub fn screen_area(&self) -> ScreenArea {
        self.screen_area
    }

    pub fn set_screen_area(&mut self, value: ScreenArea) {
        self.screen_area = value;
        self.output_dirty = true;
        self.draw_dirty = true;
    }

    pub fn stage_texture(&self, stage: usize) -> &PipelineTexture {
        &self.stage_textures[stage]
    }

    pub fn mirrored(mut matrix: Mat4) -> Mat4 {
        matrix.x_axis.z = -matrix.x_axis.z;
        matrix.y_axis.z = -matrix.y_axis.z;
        matrix.z_axis.z = -matrix.z_axis.z;
        matrix.w_axis.z = -matrix.w_axis.z;
        matrix
    }

    pub fn use_profile(&mut self, profile: &ProfileSection) {
        self.defaults = StateTables::with_profile(profile);
    }

    pub fn reset(
        &mut self,
        device: &GraphicsDevice,
        viewport: Viewport,
        view_flipped: bool,
        last_stage: u32,
    ) {
        self.render = self.defaults;
        for stage in 0..=last_stage {
            self.set_stage_texture(stage, PipelineTexture::none());
            self.texture_transforms[stage as usize] = Mat4::IDENTITY;
            self.stages[stage as usize] = StageStates::default_for(stage);
        }
        self.viewport = viewport;
        self.screen_area = ScreenArea::default();
        if self.functions.is_none() {
            self.functions = Some(FixedFunctionDevice::new(device));
        }
        if !self.functions().is_valid() {
            Log::error("Liberty.Graphics: the fixed function shaders could not be made");
        }
        self.view = if view_flipped {
            Self::mirrored(Mat4::IDENTITY)
        } else {
            Mat4::IDENTITY
        };
        self.world = if view_flipped {
            Mat4::IDENTITY
        } else {
            Self::mirrored(Mat4::IDENTITY)
        };
        self.projection = Mat4::IDENTITY;
        for light in &self.light_slots {
            light.switch_off();
        }
        self.invalidate();
    }

    pub fn forget_textures(&mut self) {
        for texture in self.stage_textures.iter_mut() {
            *texture = PipelineTexture::none();
        }
    }

    pub fn dispose(&mut self) {
        if let Some(functions) = self.functions.as_mut() {
            functions.dispose();
        }
        self.functions = None;
        self.bound_textures = std::array::from_fn(|_| None);
        self.bound_samplers = std::array::from_fn(|_| None);
        self.texture_group = None;
    }

    pub fn invalidate(&mut self) {
        self.transforms_dirty = true;
        self.lighting_dirty = true;
        self.stages_dirty = true;
        self.draw_dirty = true;
        self.output_dirty = true;
        self.samplers_dirty = ALL_STAGES;
        self.textures_dirty = ALL_STAGES;
        self.bound_format = None;
    }

    pub fn set_world_view(&mut self, world: Mat4, view: Mat4) {
        self.world = world;
        self.view = view;
        self.transforms_dirty = true;
        self.lighting_dirty = true;
    }

    pub fn set_texture_transform(&mut self, stage: u32, transform: Mat4) {
        self.texture_transforms[stage as usize] = transform;
        self.stages_dirty = true;
    }

    pub fn set_stage_texture(&mut self, stage: u32, texture: PipelineTexture) {
        self.stage_textures[stage as usize] = texture;
        self.textures_dirty |= 1u32 << stage;
        self.stages_dirty = true;
    }

    pub fn unbind_texture(&mut self, texture: &PipelineTexture) {
        for stage in 0..STAGE_COUNT as u32 {
            if self.stage_textures[stage as usize] == *texture {
                self.set_stage_texture(stage, PipelineTexture::none());
            }
        }
        let id = texture.resource().as_ref().map(|resource| resource.id());
        if let (Some(id), Some(functions)) = (id, self.functions.as_mut()) {
            functions.forget_texture(id);
            for bound in self.bound_textures.iter_mut() {
                if bound.as_ref().is_some_and(|bound| bound.id == id) {
                    *bound = None;
                    self.texture_group = None;
                }
            }
        }
    }

    pub fn track_light(&mut self, light: &PipelineLight) {
        if light.index() < 0 {
            let none = PipelineLight::none();
            light.set_index(
                self.light_slots
                    .iter()
                    .position(|slot| *slot == none)
                    .map_or(-1, |index| index as i32),
            );
            if light.index() < 0 {
                light.set_index(self.light_slots.len() as i32);
                self.light_slots.push(light.clone());
            }
            self.light_slots[light.index() as usize] = light.clone();
        }
    }

    pub fn lights_changed(&mut self) {
        self.lighting_dirty = true;
    }

    pub fn destroy_light(&mut self, light: &PipelineLight) {
        self.light_slots[light.index() as usize] = PipelineLight::none();
        self.lighting_dirty |= light.enabled();
        light.forget();
    }

    pub fn flush(&mut self, device: &GraphicsDevice, vertex_format: VertexFormat) {
        if self.target_size != device.size() {
            self.target_size = device.size();
            self.output_dirty = true;
            self.draw_dirty = true;
        }
        if self.bound_format.is_none() {
            self.functions().bind();
        }
        if self.bound_format != Some(vertex_format) {
            self.functions().layout(vertex_format);
            self.bound_format = Some(vertex_format);
            self.draw_dirty = true;
        }
        self.find_changed_states();
        if self.output_dirty {
            self.write_output_states();
            self.output_dirty = false;
        }
        if self.transforms_dirty {
            self.write_transforms();
            self.transforms_dirty = false;
        }
        if self.lighting_dirty {
            self.write_lighting();
            self.lighting_dirty = false;
        }
        if self.stages_dirty {
            self.write_stages();
            self.stages_dirty = false;
        }
        if self.draw_dirty || self.draw_constants.vertex_format != vertex_format.0 {
            self.write_draw_constants(vertex_format);
            self.draw_dirty = false;
        }
        if self.samplers_dirty != 0 || self.textures_dirty != 0 {
            self.write_textures();
        }
    }

    pub fn draw(
        &mut self,
        submission: u64,
        vertex_format: VertexFormat,
        topology: wgpu::PrimitiveTopology,
        vertices: (u64, &wgpu::Buffer, u64),
        indices: Option<(u64, &wgpu::Buffer, u64)>,
        call: DrawCall<'_>,
    ) {
        if self.output.viewport.is_empty() {
            return;
        }
        if self.texture_group.is_none() {
            let samplers: [(u64, wgpu::Sampler); STAGE_COUNT] = std::array::from_fn(|stage| {
                self.bound_samplers[stage]
                    .clone()
                    .expect("the samplers are bound")
            });
            let textures = self.bound_textures.clone();
            self.texture_group = Some(self.functions().texture_group(&textures, &samplers));
        }
        for texture in self.bound_textures.iter().flatten() {
            texture.used.set(submission);
        }
        let mut output = self.output;
        if (vertex_format & VertexFormat::PositionKindMask) == VertexFormat::XyzRhw {
            output.viewport.min_depth = 0.0;
            output.viewport.max_depth = 1.0;
        }
        let group = self.texture_group.expect("the textures are grouped");
        self.functions().draw(
            &output,
            vertex_format,
            topology,
            &group,
            vertices,
            indices,
            call,
        );
    }

    fn find_changed_states(&mut self) {
        if self.render != self.flushed_render {
            self.output_dirty |=
                Self::output_of(&self.render) != Self::output_of(&self.flushed_render);
            self.lighting_dirty |=
                Self::lighting_of(&self.render) != Self::lighting_of(&self.flushed_render);
            self.stages_dirty |=
                Self::pixel_of(&self.render) != Self::pixel_of(&self.flushed_render);
            self.flushed_render = self.render;
        }
        for stage in 0..STAGE_COUNT {
            if self.stages[stage] != self.flushed_stages[stage] {
                self.stages_dirty = true;
                self.samplers_dirty |= if Self::sampler_of(&self.stages[stage])
                    != Self::sampler_of(&self.flushed_stages[stage])
                {
                    1u32 << stage
                } else {
                    0
                };
                self.flushed_stages[stage] = self.stages[stage];
            }
        }
    }

    fn output_of(states: &RenderStates) -> (BlendKey, DepthStencilKey, RasterizerKey, u32) {
        (
            BlendKey {
                enable: states.alpha_blend_enable,
                source: states.source_blend,
                destination: states.destination_blend,
                operation: states.blend_operation,
                write_mask: states.color_write_enable,
            },
            DepthStencilKey {
                depth_enable: states.z_enable,
                depth_write: states.z_write_enable,
                depth_function: states.z_function,
                stencil_enable: states.stencil_enable,
                fail: states.stencil_fail,
                depth_fail: states.stencil_z_fail,
                pass: states.stencil_pass,
                function: states.stencil_function,
                read_mask: states.stencil_mask as u8,
                write_mask: states.stencil_write_mask as u8,
            },
            RasterizerKey {
                fill_mode: states.fill_mode,
                cull_mode: states.cull_mode,
                depth_bias: (-(states.z_bias as f32) * (1 << 24) as f32 / 65535.0f32)
                    .round_ties_even() as i32,
            },
            states.stencil_reference & 0xFF,
        )
    }

    fn lighting_of(states: &RenderStates) -> LightingKey {
        (
            states.lighting,
            states.specular_enable,
            states.local_viewer,
            states.normalize_normals,
            states.color_vertex,
            states.ambient,
            states.diffuse_material_source,
            states.ambient_material_source,
            states.specular_material_source,
            states.emissive_material_source,
        )
    }

    fn pixel_of(states: &RenderStates) -> PixelKey {
        (
            (
                states.texture_factor,
                states.fog_color,
                states.fog_start.to_bits(),
                states.fog_end.to_bits(),
                states.fog_density.to_bits(),
                states.fog_enable,
            ),
            (
                states.fog_table_mode,
                states.fog_vertex_mode,
                states.range_fog_enable,
                states.alpha_test_enable,
                states.alpha_function,
                states.alpha_reference,
                states.specular_enable,
            ),
        )
    }

    fn sampler_of(stage: &StageStates) -> SamplerKey {
        SamplerKey {
            min_filter: stage.minification_filter,
            mag_filter: stage.magnification_filter,
            mip_filter: stage.mip_filter,
            address_u: stage.address_u,
            address_v: stage.address_v,
            address_w: stage.address_w,
            border_color: stage.border_color,
            max_mip_level: stage.max_mip_level,
            lod_bias: stage.mip_map_lod_bias,
            max_anisotropy: stage.max_anisotropy,
        }
    }

    fn fitted_viewport(&self) -> (Viewport, Vec4) {
        let mut shifted = self.viewport;
        shifted.top_left_x += 0.5;
        shifted.top_left_y += 0.5;
        self.screen_area.map(shifted).fit(self.target_size)
    }

    fn write_output_states(&mut self) {
        let (viewport, _) = self.fitted_viewport();
        let (blend, depth_stencil, rasterizer, stencil_reference) = Self::output_of(&self.render);
        self.output = OutputStates {
            blend,
            depth_stencil,
            rasterizer,
            stencil_reference,
            viewport,
        };
    }

    fn write_transforms(&mut self) {
        let mut constants = TransformConstants {
            projection: self.projection,
            ..TransformConstants::default()
        };
        let world_view = self.view * self.world;
        constants.world = WorldTransform {
            world_view,
            normal: world_view.inverse().transpose(),
        };
        self.functions()
            .write_constants(FixedFunctionConstants::TRANSFORM_SLOT, &constants);
    }

    fn write_lighting(&mut self) {
        let mut constants: LightingConstants = bytemuck::Zeroable::zeroed();
        self.write_lights(&mut constants);
        constants.material_diffuse = self.material.diffuse;
        constants.material_ambient = self.material.ambient;
        constants.material_specular = self.material.specular;
        constants.material_emissive = self.material.emissive;
        constants.material_power = self.material.power;
        constants.global_ambient = GraphicsDevice::color_of(self.render.ambient);
        constants.flags = (if self.render.lighting {
            LightingConstants::LIGHTING_ENABLE
        } else {
            0
        }) | (if self.render.specular_enable {
            LightingConstants::SPECULAR
        } else {
            0
        }) | (if self.render.local_viewer {
            LightingConstants::LOCAL_VIEWER
        } else {
            0
        }) | (if self.render.normalize_normals {
            LightingConstants::NORMALIZE_NORMALS
        } else {
            0
        }) | (if self.render.color_vertex {
            LightingConstants::COLOR_VERTEX
        } else {
            0
        });
        constants.material_sources = (self.render.diffuse_material_source.0 & 3)
            | (self.render.ambient_material_source.0 & 3) << 2
            | (self.render.specular_material_source.0 & 3) << 4
            | (self.render.emissive_material_source.0 & 3) << 6;
        self.functions()
            .write_constants(FixedFunctionConstants::LIGHTING_SLOT, &constants);
    }

    fn write_stages(&mut self) {
        let mut constants: PixelConstants = bytemuck::Zeroable::zeroed();
        for stage in 0..STAGE_COUNT {
            let texture = self.stage_textures[stage].resource();
            let states = &self.stages[stage];
            constants.stages[stage] = StageConstants {
                color_operation: states.color_operation.0,
                color_argument1: states.color_argument1.0,
                color_argument2: states.color_argument2.0,
                color_argument0: states.color_argument0.0,
                alpha_operation: states.alpha_operation.0,
                alpha_argument1: states.alpha_argument1.0,
                alpha_argument2: states.alpha_argument2.0,
                alpha_argument0: states.alpha_argument0.0,
                result_argument: states.result_argument.0,
                coordinate_index: states.texture_coordinate_index,
                transform_flags: states.texture_transform_flags.0,
                texture_kind: match texture.as_ref() {
                    None => 0,
                    Some(texture) if texture.is_cube() => StageConstants::TEXTURE_CUBE,
                    Some(_) => StageConstants::TEXTURE_2D,
                },
                transform: self.texture_transforms[stage],
            };
        }
        constants.texture_factor = GraphicsDevice::color_of(self.render.texture_factor);
        constants.fog_color = GraphicsDevice::color_of(self.render.fog_color);
        constants.fog_parameters = Vec4::new(
            self.render.fog_start,
            self.render.fog_end,
            self.render.fog_density,
            0.0,
        );
        constants.fog_enable = if self.render.fog_enable { 1 } else { 0 };
        constants.fog_table_mode = self.render.fog_table_mode.0;
        constants.fog_vertex_mode = self.render.fog_vertex_mode.0;
        constants.range_fog = if self.render.range_fog_enable { 1 } else { 0 };
        constants.alpha_test = if self.render.alpha_test_enable { 1 } else { 0 };
        constants.alpha_function = self.render.alpha_function.0;
        constants.alpha_reference = self.render.alpha_reference;
        constants.specular_enable = if self.render.specular_enable { 1 } else { 0 };
        constants.no_texture = FixedFunctionConstants::NO_TEXTURE;
        for stage in 0..STAGE_COUNT {
            constants.point_filters[stage] = Self::point_filters(&self.stages[stage]);
        }
        self.functions()
            .write_constants(FixedFunctionConstants::PIXEL_SLOT, &constants);
    }

    fn point_filters(stage: &StageStates) -> u32 {
        let anisotropic = stage.minification_filter == TextureFilter::Anisotropic
            || stage.magnification_filter == TextureFilter::Anisotropic;
        let magnification = if anisotropic || stage.magnification_filter == TextureFilter::Linear {
            0
        } else {
            POINT_MAGNIFICATION
        };
        let minification = if anisotropic || stage.minification_filter == TextureFilter::Linear {
            0
        } else {
            POINT_MINIFICATION
        };
        magnification | minification
    }

    fn write_draw_constants(&mut self, vertex_format: VertexFormat) {
        let projection = self.projection;
        let mut constants = DrawConstants {
            vertex_format: vertex_format.0,
            fog_from_w: if projection.x_axis.w != 0.0
                || projection.y_axis.w != 0.0
                || projection.z_axis.w != 0.0
                || projection.w_axis.w != 1.0
            {
                1
            } else {
                0
            },
            screen: Vec4::new(
                self.viewport.top_left_x,
                self.viewport.top_left_y,
                self.viewport.width,
                self.viewport.height,
            ),
            clip: self.fitted_viewport().1,
            ..DrawConstants::default()
        };
        for (set, size) in constants.texture_sizes[..STAGE_COUNT]
            .iter_mut()
            .enumerate()
        {
            *size = if (set as i32) < vertex_format.texture_sets() {
                vertex_format.texture_set_size(set as i32) as u32
            } else {
                4
            };
        }
        self.draw_constants = constants;
        self.functions()
            .write_constants(FixedFunctionConstants::DRAW_SLOT, &constants);
    }

    fn write_textures(&mut self) {
        for stage in 0..STAGE_COUNT {
            let bit = 1u32 << stage;
            if (self.textures_dirty & bit) != 0 {
                let bound = self.stage_textures[stage]
                    .resource()
                    .as_ref()
                    .and_then(|texture| {
                        texture.view().map(|view| BoundTexture {
                            id: texture.id(),
                            view: view.clone(),
                            cube: texture.is_cube(),
                            used: texture.used().clone(),
                        })
                    });
                self.bound_textures[stage] = bound;
                self.texture_group = None;
            }
            if (self.samplers_dirty & bit) != 0 {
                let key = Self::sampler_of(&self.stages[stage]);
                let sampler = self.functions().sampler(key);
                self.bound_samplers[stage] = Some(sampler);
                self.texture_group = None;
            }
        }
        self.textures_dirty = 0;
        self.samplers_dirty = 0;
    }

    fn write_lights(&mut self, constants: &mut LightingConstants) {
        let enabled: Vec<PipelineLight> = self
            .light_slots
            .iter()
            .filter(|light| light.enabled())
            .cloned()
            .collect();
        if enabled.len() > FixedFunctionConstants::LIGHTS {
            Log::once(
                LogSeverity::Warning,
                "Fixed function lights",
                &format!(
                    "Liberty.Graphics: {} lights on at once; the first {} are used",
                    enabled.len(),
                    FixedFunctionConstants::LIGHTS
                ),
            );
        }

        let count = enabled.len().min(FixedFunctionConstants::LIGHTS);
        for (index, light) in enabled.iter().take(count).enumerate() {
            let light = light.values();
            let position = self.view.transform_point3(light.position);
            let mut direction = self.view.transform_vector3(light.direction);
            if direction.length_squared() > 0.0 {
                direction = direction.normalize();
            }
            constants.lights[index] = LightConstants {
                position: position.extend(light.r#type.0 as f32),
                direction: direction.extend(light.range),
                diffuse: light.diffuse,
                specular: light.specular,
                ambient: light.ambient,
                attenuation: Vec4::new(
                    light.constant_attenuation,
                    light.linear_attenuation,
                    light.quadratic_attenuation,
                    light.falloff,
                ),
                spot: Vec4::new((light.theta / 2.0).cos(), (light.phi / 2.0).cos(), 0.0, 0.0),
            };
        }
        constants.light_count = count as u32;
    }

    #[cfg(feature = "testing")]
    pub fn constants_detail(&self) -> String {
        fn floats(values: &[f32]) -> String {
            values
                .iter()
                .map(|value| format!("{:08X}", value.to_bits()))
                .collect::<Vec<_>>()
                .join(",")
        }
        fn matrix(value: &Mat4) -> String {
            floats(bytemuck::cast_slice(std::slice::from_ref(value)))
        }
        fn vector4(value: Vec4) -> String {
            floats(&[value.x, value.y, value.z, value.w])
        }
        let mut text = format!(
            "world {} view {} projection {}",
            matrix(&self.world),
            matrix(&self.view),
            matrix(&self.projection)
        );
        for (stage, transform) in self.texture_transforms[..STAGE_COUNT].iter().enumerate() {
            text.push_str(&format!(" tt{stage} {}", matrix(transform)));
        }
        let material = self.material;
        text.push_str(&format!(
            " material {} {} {} {} {}",
            vector4(material.diffuse),
            vector4(material.ambient),
            vector4(material.specular),
            vector4(material.emissive),
            floats(&[material.power])
        ));
        for (slot, light) in self.light_slots.iter().enumerate() {
            if !light.enabled() {
                continue;
            }
            let values = light.values();
            text.push_str(&format!(
                " light{slot} {} {} {} {} {} {}",
                values.r#type.0,
                vector4(values.diffuse),
                vector4(values.specular),
                vector4(values.ambient),
                floats(&[
                    values.position.x,
                    values.position.y,
                    values.position.z,
                    values.direction.x,
                    values.direction.y,
                    values.direction.z
                ]),
                floats(&[
                    values.range,
                    values.falloff,
                    values.constant_attenuation,
                    values.linear_attenuation,
                    values.quadratic_attenuation,
                    values.theta,
                    values.phi
                ])
            ));
        }
        let viewport = self.viewport;
        text.push_str(&format!(
            " viewport {}",
            floats(&[
                viewport.top_left_x,
                viewport.top_left_y,
                viewport.width,
                viewport.height,
                viewport.min_depth,
                viewport.max_depth
            ])
        ));
        text
    }

    pub fn describe(&self) -> String {
        let mut text = String::from("render");
        for state in StateTables::RENDER {
            if (state.read)(&self.render) != (state.read)(&self.defaults) {
                text.push_str(&format!(" {}={:X}", state.key, (state.read)(&self.render)));
            }
        }
        for stage in 0..STAGE_COUNT as u32 {
            text.push_str(&format!(" | stage {stage}:"));
            let defaults = StageStates::default_for(stage);
            for state in StateTables::STAGE {
                if (state.read)(&self.stages[stage as usize]) != (state.read)(&defaults) {
                    text.push_str(&format!(
                        " {}={:X}",
                        state.key,
                        (state.read)(&self.stages[stage as usize])
                    ));
                }
            }
        }
        text
    }
}
