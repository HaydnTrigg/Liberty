use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::scene::EngineInstance;
use liberty_graphics::{CompareFunction, ScopedState};
use liberty_platform::{Log, PrimitiveType};

use crate::PipelineExtensions;
use crate::materials::material_vertex_format::MaterialVertexFormat;
use crate::materials::{
    DrawOptions, MaterialBase, MaterialContext, MaterialFields, MaterialReader, MaterialStates,
    MaterialTexture,
};
use crate::pipeline_extensions;

const EPSILON: f32 = 1.0e-7;

pub struct AtmosphereMaterial {
    base: MaterialFields,
    fade: Cell<f32>,
    alpha: Cell<f32>,
    scale: Cell<f32>,
    enabled: Cell<bool>,
}

impl AtmosphereMaterial {
    pub fn new() -> AtmosphereMaterial {
        AtmosphereMaterial {
            base: MaterialFields::new(vec![MaterialTexture::clamped()]),
            fade: Cell::new(1.0),
            alpha: Cell::new(0.75),
            scale: Cell::new(1.025),
            enabled: Cell::new(true),
        }
    }

    pub fn scale(&self) -> f32 {
        self.scale.get()
    }
}

impl Default for AtmosphereMaterial {
    fn default() -> Self {
        AtmosphereMaterial::new()
    }
}

impl MaterialBase for AtmosphereMaterial {
    fn base(&self) -> &MaterialFields {
        &self.base
    }

    fn type_name(&self) -> &str {
        "AtmosphereMaterial"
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
        self.base
            .with_material(|material| reader.color("Ac", &mut material.ambient));
        self.base.load_diffuse(reader);
        reader.texture("Dt", self.base.texture(0), true);
        let mut fade = self.fade.get();
        reader.float("Fade", &mut fade);
        self.fade.set(fade);
        let mut alpha = self.alpha.get();
        reader.float("Alpha", &mut alpha);
        self.alpha.set(alpha);
        let mut scale = self.scale.get();
        reader.float("Scale", &mut scale);
        self.scale.set(scale);
    }

    fn verify_states(&self) -> bool {
        self.verify_textures();
        let was_enabled = self.enabled.get();
        self.enabled.set(true);
        self.apply(None);
        self.enabled.set(was_enabled);
        let result = self.base.pipeline().borrow().verify_state();
        if !result {
            Log::notice(&format!("failed to verify {}", self.base.name()));
        }
        self.unapply(None);
        result
    }

    fn update(&self, seconds: f32) {
        self.base.update(seconds);
        self.enabled
            .set(self.base.services().library().atmosphere());
    }

    fn apply(&self, _context: Option<&MaterialContext>) {
        if self.enabled.get() {
            let material = self.base.material.get();
            self.base.pipeline().borrow_mut().set_material(&material);
            self.base.set_stage_texture(0, self.base.texture(0));
            let mut pipeline = self.base.pipeline().borrow_mut();
            MaterialStates::modulate(pipeline.stage(0));
            MaterialStates::disable(pipeline.stage(1));
            MaterialStates::lit(pipeline.states(), true);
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
        _options: DrawOptions,
    ) {
        if !self.enabled.get() {
            return;
        }
        let Some(vertices) = context.vertices.as_ref() else {
            return;
        };
        let pipeline_ref = self.base.pipeline().clone();
        pipeline_extensions::pack_vertices(vertices, start_vertex, vertex_count, |copied| {
            let vertex_size = MaterialVertexFormat::size_of(vertices.format);
            let texture_coordinate_offset =
                vertex_size - MaterialVertexFormat::size_of_texture_coordinates(vertices.format);
            let scale = self.scale.get();

            let mut scale_transform = Transform::identity();
            scale_transform.orientation.m00 = scale;
            scale_transform.orientation.m11 = scale;
            scale_transform.orientation.m22 = scale;
            let scaled_object_to_world = context.object_to_world * scale_transform;
            pipeline_ref.borrow_mut().set_object_transform(
                &context.world_to_view,
                &scaled_object_to_world,
                false,
                None,
            );

            let mut radius = 1.0f32;
            if let Some(instance) = context
                .component_context
                .as_ref()
                .and_then(|component| component.downcast_ref::<EngineInstance>())
            {
                (radius, _) = instance.get_bounding_sphere(false);
            }
            let inner_radius = radius / scale;

            let object_to_view = context.world_to_view * context.object_to_world;
            let mut eye = object_to_view.inverse_rotate_translate(Vector::new(0.0, 0.0, 0.0));
            let mut distance = eye.magnitude();
            if distance <= 0.0 {
                distance = EPSILON;
            }
            let inverse_distance = 1.0 / distance;
            eye *= inverse_distance;
            let limb = inverse_distance * radius;

            let mut thickness = (scale - 1.0) * inner_radius;
            if thickness <= 0.0 {
                thickness = EPSILON;
            }

            let altitude = distance - radius;
            let ratio = altitude / (thickness + altitude);
            let distance_fade = ratio * ratio * ratio;
            let mut v = 1.0 - self.alpha.get();
            if distance_fade < 0.5 {
                v *= 2.0 * distance_fade;
            }

            if !vertices.is_indexed {
                let normals = vertices.normals.data.span();
                let mut vertex = 0;
                while vertex < vertex_count
                    && (vertex * vertex_size + texture_coordinate_offset + 8) as usize
                        <= copied.len()
                {
                    let at = (vertex * vertex_size + texture_coordinate_offset) as usize;
                    copied[at + 4..at + 8].copy_from_slice(&v.to_le_bytes());
                    let normal_offset = ((start_vertex + vertex) * 12) as usize;
                    if normal_offset + 12 > normals.len() {
                        vertex += 1;
                        continue;
                    }
                    let x = f32::from_le_bytes(
                        normals[normal_offset..normal_offset + 4]
                            .try_into()
                            .expect("four bytes"),
                    );
                    let y = f32::from_le_bytes(
                        normals[normal_offset + 4..normal_offset + 8]
                            .try_into()
                            .expect("four bytes"),
                    );
                    let z = f32::from_le_bytes(
                        normals[normal_offset + 8..normal_offset + 12]
                            .try_into()
                            .expect("four bytes"),
                    );
                    let facing = eye.z * z + eye.y * y + eye.x * x;
                    let u = if facing < limb {
                        0.0
                    } else {
                        (facing - limb) / (1.0 - limb) * self.fade.get() * distance_fade
                    };
                    copied[at..at + 4].copy_from_slice(&u.to_le_bytes());
                    vertex += 1;
                }
            }
            {
                let _z_function = ScopedState::new(
                    &pipeline_ref,
                    |states| &mut states.z_function,
                    CompareFunction::LessEqual,
                );
                let _z_write =
                    ScopedState::new(&pipeline_ref, |states| &mut states.z_write_enable, false);
                let indices = MaterialFields::indices_of(context, start_index, index_count);
                pipeline_ref.borrow_mut().draw_indexed::<u8>(
                    primitive_type,
                    vertices.format,
                    copied,
                    vertex_count as u32,
                    indices,
                    indices.len() as u32,
                );
            }
            pipeline_ref.borrow_mut().states().color_vertex = false;
        });
    }
}
