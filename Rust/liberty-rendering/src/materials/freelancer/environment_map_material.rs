use std::cell::{Cell, RefCell};

use liberty_graphics::textures::TextureLease;
use liberty_graphics::{CullMode, PipelineTexture, TextureCoordinateGeneration, TextureOperation};
use liberty_platform::{DacomCrc, PrimitiveType};

use crate::materials::freelancer::GlassMaterial;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialStates,
};

const GLASS_TEXTURE: &str = "envmapglass";

pub struct EnvironmentMapMaterial {
    base: MaterialFields,
    texture: RefCell<TextureLease>,
    texture_crc: Cell<u32>,
    frame_texture: RefCell<PipelineTexture>,
    glass: Cell<bool>,
}

impl EnvironmentMapMaterial {
    pub fn new() -> EnvironmentMapMaterial {
        EnvironmentMapMaterial {
            base: MaterialFields::new(Vec::new()),
            texture: RefCell::new(TextureLease::none()),
            texture_crc: Cell::new(0),
            frame_texture: RefCell::new(PipelineTexture::none()),
            glass: Cell::new(false),
        }
    }

    fn glass_crc() -> u32 {
        DacomCrc::compute_str(GlassMaterial::TYPE)
    }

    fn release_texture(&self) {
        let texture = self.texture.borrow().clone();
        texture.dispose();
        *self.texture.borrow_mut() = TextureLease::none();
    }

    fn set_environment_map(&self) {
        let frame_texture = self.frame_texture.borrow().clone();
        let mut pipeline = self.base.pipeline().borrow_mut();
        let mut stage = 0;
        if pipeline.stage(0).color_operation != TextureOperation::Disable {
            stage = 1;
            if pipeline.stage(1).color_operation != TextureOperation::Disable {
                return;
            }
        }
        MaterialStates::detail(pipeline.stage(stage));
        MaterialStates::disable(pipeline.stage(stage + 1));
        pipeline.set_texture(stage, &frame_texture);
        pipeline.stage(stage).texture_coordinate_index =
            TextureCoordinateGeneration::CameraSpaceReflectionVector.0;
        pipeline.states().local_viewer = true;
        pipeline.states().normalize_normals = true;
    }
}

impl Default for EnvironmentMapMaterial {
    fn default() -> Self {
        EnvironmentMapMaterial::new()
    }
}

impl MaterialBase for EnvironmentMapMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "EnvMapMaterial"
    }

    fn apply(&self, context: Option<&MaterialContext>) {
        let mut map_name: Option<String> = None;
        self.glass.set(false);
        if let Some(context) = context
            && let Some(group) = context.material.as_ref()
        {
            if !group.is_batched() {
                self.glass
                    .set(Self::glass_crc() == DacomCrc::compute_str(group.type_name()));
            }
            group.apply(Some(context));
            if self.glass.get() {
                map_name = Some(GLASS_TEXTURE.to_string());
            } else if let Some(value) = self
                .base
                .services()
                .instances()
                .and_then(|instances| instances.try_get_root_value(context.instance.as_ref()))
            {
                map_name = value.name;
            }
        }

        *self.frame_texture.borrow_mut() = PipelineTexture::none();
        let library = self.base.services().textures().clone();
        match map_name {
            None => {
                self.release_texture();
                self.texture_crc.set(0);
            }
            Some(name) => {
                let crc = DacomCrc::compute_str(&name);
                if self.texture_crc.get() != crc {
                    self.release_texture();
                    self.texture_crc.set(crc);
                    if crc != 0 {
                        let lease = library.borrow_mut().acquire_crc(crc);
                        *self.texture.borrow_mut() = lease;
                    }
                }
            }
        }

        let texture = self.texture.borrow().texture();
        if texture.frame_count() > 0 {
            *self.frame_texture.borrow_mut() = texture.frame(0).texture();
        }
        if !self.glass.get() && *self.frame_texture.borrow() != PipelineTexture::none() {
            self.set_environment_map();
        }
    }

    fn unapply(&self, context: Option<&MaterialContext>) {
        if *self.texture.borrow() != TextureLease::none() {
            let mut pipeline = self.base.pipeline().borrow_mut();
            pipeline.states().normalize_normals = false;
            pipeline.states().local_viewer = false;
            pipeline.stage(0).texture_coordinate_index = 0;
            pipeline.stage(1).texture_coordinate_index = 1;
        }
        if let Some(context) = context
            && context.material.is_some()
        {
            context.required_material().unapply(Some(context));
        }
    }

    fn render(
        &self,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        options: DrawOptions,
    ) {
        if context.material.is_none() {
            return;
        }
        if !self.glass.get() {
            context.required_material().render(
                context,
                primitive_type,
                start_vertex,
                vertex_count,
                start_index,
                index_count,
                options,
            );
            return;
        }

        self.base.pipeline().borrow_mut().states().cull_mode = CullMode::CounterClockwise;
        let drawn = self.base.draw(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
        self.base.pipeline().borrow_mut().states().cull_mode = CullMode::Clockwise;
        if !drawn {
            return;
        }
        if *self.frame_texture.borrow() != PipelineTexture::none() {
            self.set_environment_map();
        }
        MaterialStates::lit(self.base.pipeline().borrow_mut().states(), true);
        self.base.draw(
            context,
            primitive_type,
            start_vertex,
            vertex_count,
            start_index,
            index_count,
            options,
        );
    }

    fn dispose(&self) {
        self.release_texture();
        self.texture_crc.set(0);
        self.base.dispose();
    }
}
