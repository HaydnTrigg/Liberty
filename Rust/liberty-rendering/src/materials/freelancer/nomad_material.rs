use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Vector};
use liberty_files::ini::Numbers;
use liberty_graphics::{CullMode, ScopedState, TextureArgument, TextureOperation, VertexItem};
use liberty_platform::{PrimitiveType, VertexFormat};

use crate::materials::freelancer::root_value::RootValue;
use crate::materials::material_vertex_format::MaterialVertexFormat;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};
use crate::pipeline_extensions;

const TINT_TEXTURED: u32 = 0x0AFFE6;

const TINT_UNTEXTURED: u32 = 0x0AEAF5;

pub struct NomadMaterial {
    base: MaterialFields,
    time: Cell<f32>,
    stage_count: Cell<i32>,
    nomad_texture: Cell<bool>,
}

impl NomadMaterial {
    pub const SCROLL_PERIOD: f32 = 5.0;

    pub fn new() -> NomadMaterial {
        let nomad = MaterialTexture::new();
        nomad.set_name(Some("NomadRGB1_NomadAlpha1".to_string()));
        nomad
            .wrap_mode
            .set(<dyn MaterialBase>::WRAP_MODE_DEFAULT + 1);
        NomadMaterial {
            base: MaterialFields::new(vec![MaterialTexture::new(), nomad]),
            time: Cell::new(0.0),
            stage_count: Cell::new(0),
            nomad_texture: Cell::new(true),
        }
    }

    fn get_fade(&self, context: &MaterialContext, color: &mut u32, scroll: &mut f32) {
        let mut fade = 1.0f32;
        let mut value = 0.0f32;
        if RootValue::try_get_float(self.base.services(), context.instance.as_ref(), &mut value) {
            fade = value;
        }

        let faded_out = 1.0 - fade;
        let eased = if faded_out < 0.0 {
            0.0
        } else if faded_out >= 1.0 {
            1.0
        } else {
            (3.0 - (faded_out + faded_out)) * faded_out * faded_out
        };

        let mut alpha = 1.0 - eased;
        if self.nomad_texture.get() {
            *color = (Numbers::truncate_to_int((alpha * 255.0) as f64) as u32) << 24 | 0xFFFFFF;
            *scroll = 1.0 - self.time.get() % Self::SCROLL_PERIOD / Self::SCROLL_PERIOD;
        } else {
            alpha *= 0.5;
            *color = (Numbers::truncate_to_int((alpha * 255.0) as f64) as u32) << 24
                | if self.stage_count.get() > 0 {
                    TINT_TEXTURED
                } else {
                    TINT_UNTEXTURED
                };
            *scroll = 1.0;
        }
    }

    fn read_vector(stream: &VertexItem, vertex: i32, indexed: bool, source_size: i32) -> Vector {
        let source = Self::source_item(stream, vertex, indexed, source_size, 12);
        if source.is_empty() {
            Vector::default()
        } else {
            bytemuck::pod_read_unaligned(source)
        }
    }

    fn source_item(
        stream: &VertexItem,
        vertex: i32,
        indexed: bool,
        source_size: i32,
        size: i32,
    ) -> &[u8] {
        let offset: i64 = if indexed {
            let indices = &stream.indices;
            if vertex as u32 >= indices.len() as u32 {
                return &[];
            }
            stream.stride as i64 * indices[vertex as usize] as i64
        } else {
            vertex as i64 * source_size as i64
        };
        let data = stream.data.span();
        if offset >= 0 && offset + size as i64 <= data.len() as i64 {
            &data[offset as usize..(offset + size as i64) as usize]
        } else {
            &[]
        }
    }

    fn write_single(target: &mut [u8], value: f32) {
        target[..4].copy_from_slice(&value.to_le_bytes());
    }

    fn read_single(source: &[u8]) -> f32 {
        f32::from_le_bytes(source[..4].try_into().expect("four bytes"))
    }
}

impl Default for NomadMaterial {
    fn default() -> Self {
        NomadMaterial::new()
    }
}

impl MaterialBase for NomadMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "NomadMaterial"
    }

    fn is_translucent(&self) -> bool {
        true
    }

    fn draws_opacity_pass(&self) -> bool {
        false
    }

    fn applies_per_primitive(&self) -> bool {
        true
    }

    fn diffuse_texture(&self) -> Option<Rc<MaterialTexture>> {
        Some(self.base.texture(0).clone())
    }

    fn load_values(&self, reader: &MaterialReader) {
        reader.texture("Dt", self.base.texture(0), true);
        reader.texture("nt", self.base.texture(1), true);
    }

    fn update(&self, seconds: f32) {
        self.time.set(self.time.get() + seconds);
        self.base.update(seconds);
    }

    fn verify_states(&self) -> bool {
        self.verify_textures();
        self.nomad_texture.set(true);
        self.apply(None);
        let mut result = self.base.pipeline().borrow().verify_state();
        self.nomad_texture.set(result);
        if !self.nomad_texture.get() {
            self.apply(None);
            result = self.base.pipeline().borrow().verify_state();
        }
        self.unapply(None);
        result
    }

    fn apply(&self, _context: Option<&MaterialContext>) {
        {
            let mut pipeline = self.base.pipeline().borrow_mut();
            MaterialStates::unlit(pipeline.states(), true);
            pipeline.states().color_vertex = true;
        }

        self.stage_count.set(0);
        self.base
            .set_stage_texture(self.stage_count.get() as u32, self.base.texture(0));
        MaterialStates::modulate(
            self.base
                .pipeline()
                .borrow_mut()
                .stage(self.stage_count.get() as u32),
        );
        self.stage_count.set(self.stage_count.get() + 1);

        if self.nomad_texture.get() {
            let stage = self.stage_count.get() as u32;
            self.base.set_stage_texture(stage, self.base.texture(1));
            {
                let mut pipeline = self.base.pipeline().borrow_mut();
                pipeline.stage(stage).color_operation = TextureOperation::Add;
                pipeline.stage(stage).color_argument1 = TextureArgument::Texture;
                pipeline.stage(stage).color_argument2 = TextureArgument::Current;
                pipeline.stage(stage).alpha_operation = TextureOperation::Modulate;
                pipeline.stage(stage).alpha_argument1 = TextureArgument::Texture;
                pipeline.stage(stage).alpha_argument2 = TextureArgument::Current;
            }
            self.stage_count.set(self.stage_count.get() + 1);
        }

        MaterialStates::disable(
            self.base
                .pipeline()
                .borrow_mut()
                .stage(self.stage_count.get() as u32),
        );
    }

    fn unapply(&self, _context: Option<&MaterialContext>) {
        self.base.pipeline().borrow_mut().states().color_vertex = false;
    }

    fn render(
        &self,
        context: &MaterialContext,
        primitive_type: PrimitiveType,
        start_vertex: i32,
        vertex_count: i32,
        start_index: i32,
        index_count: i32,
        _options: DrawOptions,
    ) {
        let mut color = 0u32;
        let mut scroll = 0.0f32;
        self.get_fade(context, &mut color, &mut scroll);

        let stage_count = self.stage_count.get();
        let mut format = VertexFormat::Xyz | VertexFormat::Diffuse;
        if stage_count > 1 {
            format |= VertexFormat::Texture2;
        } else if stage_count > 0 {
            format |= VertexFormat::Texture1;
        }

        let Some(vertices) = context.vertices.as_ref() else {
            return;
        };

        let vertex_size = MaterialVertexFormat::size_of(format);
        let color_offset = MaterialVertexFormat::color_offset(format) as usize;
        let map_offset = MaterialVertexFormat::texture_coordinate_offset(format) as usize;
        pipeline_extensions::scratch_vertices(format, vertex_count, |destination| {
            let model_view = context.world_to_view * context.object_to_world;
            let direction =
                Matrix3::transpose_multiply(model_view.orientation, Vector::new(0.0, 0.0, -1.0));

            let indexed = vertices.is_indexed;
            let source_size = MaterialVertexFormat::size_of(vertices.format);
            for vertex_index in 0..vertex_count {
                let vertex = start_vertex + vertex_index;
                let normal = Self::read_vector(&vertices.normals, vertex, indexed, source_size);
                let target = &mut destination[(vertex_index * vertex_size) as usize..];
                let position = Self::read_vector(&vertices.positions, vertex, indexed, source_size);
                target[..12].copy_from_slice(bytemuck::bytes_of(&position));
                target[color_offset..color_offset + 4].copy_from_slice(&color.to_le_bytes());

                let u = (normal.x * direction.x
                    + normal.y * direction.y
                    + normal.z * direction.z
                    + 1.0)
                    * 0.5;

                let map_coordinates = &mut target[map_offset..];
                if stage_count > 1 {
                    let source = Self::source_item(
                        &vertices.map_coordinates()[0],
                        vertex,
                        indexed,
                        source_size,
                        8,
                    );
                    Self::write_single(
                        map_coordinates,
                        if source.is_empty() {
                            0.0
                        } else {
                            Self::read_single(source)
                        },
                    );
                    Self::write_single(
                        &mut map_coordinates[4..],
                        if source.is_empty() {
                            0.0
                        } else {
                            Self::read_single(&source[4..])
                        },
                    );
                }
                if stage_count > 0 {
                    let set = (8 * (stage_count - 1)) as usize;
                    Self::write_single(&mut map_coordinates[set..], u);
                    Self::write_single(&mut map_coordinates[set + 4..], scroll);
                }
            }

            let pipeline = self.base.pipeline();
            let _z_write_enable =
                ScopedState::new(pipeline, |states| &mut states.z_write_enable, false);
            let _cull_mode =
                ScopedState::new(pipeline, |states| &mut states.cull_mode, CullMode::None);
            let indices = MaterialFields::indices_of(context, start_index, index_count);
            pipeline.borrow_mut().draw_indexed::<u8>(
                primitive_type,
                format,
                destination,
                vertex_count as u32,
                indices,
                indices.len() as u32,
            );
        });
    }
}
