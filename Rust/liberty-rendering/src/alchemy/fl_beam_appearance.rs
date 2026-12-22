use std::cell::{Cell, OnceCell};
use std::rc::Rc;

use liberty_engine::mathematics::{Matrix3, Vector};
use liberty_files::ini::Numbers;
use liberty_graphics::textures::TextureReference;
use liberty_graphics::{FillMode, PipelineTexture};
use liberty_platform::PrimitiveType;

use crate::PipelineExtensions;

use super::{
    AlchemyRenderer, BeamParticle, FLBeamAppearanceProperties, FxAppearance, FxBatchQueue,
    FxDrawBatch, FxMath, FxNode, FxNodeProperties, FxParticle, FxParticleKind, FxParticleMotion,
    FxPooledAppearance, FxSphere, FxTextureInfo,
};

const MINIMUM_SECTION_DISTANCE: f32 = 0.01;

pub(crate) struct FLBeamAppearance {
    pub pooled: FxPooledAppearance<BeamParticle>,
    texture: OnceCell<FxTextureInfo>,
    strip_phase: Cell<bool>,
}

impl FLBeamAppearance {
    pub const VERTICES_PER_PARTICLE: i32 = 5;

    pub const INDICES_PER_PARTICLE: i32 = 24;

    pub fn new() -> FLBeamAppearance {
        FLBeamAppearance {
            pooled: FxPooledAppearance::new(),
            texture: OnceCell::new(),
            strip_phase: Cell::new(false),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FLBeamAppearanceProperties::new())
    }

    fn beam_properties(node: &FxNode) -> &FLBeamAppearanceProperties {
        node.properties_as::<FLBeamAppearanceProperties>()
    }

    fn texture(&self, node: &FxNode) -> &FxTextureInfo {
        self.texture
            .get_or_init(|| FxTextureInfo::new(node.renderer().textures.clone()))
    }

    pub fn vertex_count(&self, node: &FxNode) -> i32 {
        Self::VERTICES_PER_PARTICLE
            .wrapping_mul(self.pooled.particle_count())
            .wrapping_add(
                if Self::beam_properties(node).duplicate_first_particle.get() {
                    Self::VERTICES_PER_PARTICLE
                } else {
                    0
                },
            )
    }

    pub fn index_count(&self, node: &FxNode) -> i32 {
        Self::INDICES_PER_PARTICLE
            .wrapping_mul(self.pooled.particle_count())
            .wrapping_add(
                if Self::beam_properties(node).duplicate_first_particle.get() {
                    Self::INDICES_PER_PARTICLE
                } else {
                    0
                },
            )
    }

    pub fn emit_particle(
        &self,
        node: &FxNode,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
    ) {
        let renderer = node.renderer();
        if self
            .pooled
            .new_particle(
                node,
                &renderer,
                motion,
                particle_age,
                particle_life_span,
                true,
            )
            .is_some()
        {
            self.strip_phase.set(!self.strip_phase.get());
        }
    }

    pub fn destroy(&self, node: &FxNode, appearance: &FxAppearance) {
        self.pooled.destroy(node, appearance);
        if let Some(texture) = self.texture.get() {
            texture.release();
        }
    }

    fn particle_radius(node: &FxNode, particle: &FxParticle<BeamParticle>) -> f32 {
        let properties = Self::beam_properties(node);
        let age_fraction = particle.inverse_life_span * particle.age;
        let scale = properties.scale.sample(node.parameter.get(), age_fraction);
        let width = properties.width.sample(node.parameter.get(), age_fraction);
        0.5 * (width * scale)
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        let renderer = node.renderer();
        self.pooled.bound_particles(
            node,
            &renderer,
            |particle| Self::particle_radius(node, particle),
            false,
        )
    }

    pub fn update(&self, node: &FxNode, appearance: &FxAppearance, seconds: f32) {
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        let texture = self.texture(node);
        texture.set_name(Self::beam_properties(node).texture_crc.get());
        if texture.texture() == TextureReference::none() {
            texture.create();
        }
        appearance.apply_fields::<BeamParticle>(node, self.pooled.particles.head(), None);
        self.pooled
            .advance_particles(node, &node.renderer(), seconds);
    }

    pub fn draw(&self, node: &FxNode, appearance: &FxAppearance) {
        if self.pooled.particles.head().is_some() {
            appearance.draw_batched(node, FxBatchQueue::Beam);
        }
    }

    pub fn begin_batch(&self, node: &FxNode, vertex_count: i32, index_count: i32) -> bool {
        node.renderer().beam_batch.borrow_mut().begin(
            PrimitiveType::TriangleList,
            vertex_count,
            index_count,
        )
    }

    pub fn submit_batch(&self, node: &FxNode) {
        let renderer = node.renderer();
        if renderer.beam_batch.borrow_mut().end() == 0 {
            return;
        }
        let properties = Self::beam_properties(node);
        let lines = properties.line_appearance.get();
        let texture = if lines {
            PipelineTexture::none()
        } else {
            self.texture(node).frame().texture()
        };
        let model_view = renderer.camera().inverse_transform() * node.world.get();
        let saved_fill_mode = {
            let mut pipeline = renderer.pipeline.borrow_mut();
            let saved_fill_mode = pipeline.states().fill_mode;
            let blend = properties.blend.get();
            pipeline.states().source_blend = blend.source;
            pipeline.states().destination_blend = blend.destination;
            pipeline.set_texture(0, &texture);
            pipeline.states().fill_mode = if lines {
                FillMode::Wireframe
            } else {
                FillMode::Solid
            };
            pipeline.set_model_view_transform(&model_view);
            saved_fill_mode
        };
        renderer.beam_batch.borrow().draw();
        renderer.pipeline.borrow_mut().states().fill_mode = saved_fill_mode;
    }

    pub fn append_to_batch(&self, node: &FxNode, appearance: &FxAppearance) {
        let renderer = node.renderer();
        let pool = BeamParticle::pool(&renderer).borrow();
        let Some(newest) = self.pooled.particles.head() else {
            return;
        };
        let world = node.world.get();
        let newest_particle = pool.particle(newest);
        let mut has_start = false;
        let mut start = Vector::default();
        for field in appearance.fields.borrow().iter() {
            if field.class_name().as_deref() == Some("FLBeamField") {
                start = world.inverse_rotate_translate(field.world.get().translation);
                has_start = (newest_particle.motion.position - start).magnitude_squared()
                    > MINIMUM_SECTION_DISTANCE;
                break;
            }
        }
        let properties = Self::beam_properties(node);
        if !has_start {
            let Some(second) = newest_particle.next else {
                return;
            };
            if !properties.disable_place_holder.get() {
                let second_particle = pool.particle(second);
                let delta = second_particle.motion.position - newest_particle.motion.position;
                if delta.magnitude_squared() > MINIMUM_SECTION_DISTANCE {
                    let ratio = newest_particle.age / (second_particle.age - newest_particle.age);
                    start = newest_particle.motion.position - delta * ratio;
                    has_start = true;
                }
            }
        }

        let mut batch = renderer.beam_batch.borrow_mut();
        let mut strip = Strip::new(self, node, &renderer);
        let mut placed = newest_particle.next;
        let mut previous = newest_particle.motion.position;
        if has_start {
            if properties.duplicate_first_particle.get() {
                strip.add_section(&mut batch, newest_particle, start);
            } else {
                placed = Some(newest);
                previous = start;
            }
        }
        strip.add_section(&mut batch, newest_particle, previous);
        let mut particle = newest_particle.next;
        while let (Some(current), Some(placed_slot)) = (particle, placed) {
            let placed_particle = pool.particle(placed_slot);
            let current_particle = pool.particle(current);
            if (placed_particle.motion.position - previous).magnitude_squared()
                > MINIMUM_SECTION_DISTANCE
            {
                strip.add_section(
                    &mut batch,
                    current_particle,
                    placed_particle.motion.position,
                );
                previous = placed_particle.motion.position;
            }
            placed = placed_particle.next;
            particle = current_particle.next;
        }
    }
}

const NO_SECTION: u16 = 0xFFFF;

struct Strip<'a> {
    owner: &'a FLBeamAppearance,
    node: &'a FxNode,
    axes: Matrix3,
    last_across: (u16, u16),
    last_up: (u16, u16),
    previous: Vector,
    count: i32,
}

impl<'a> Strip<'a> {
    fn new(owner: &'a FLBeamAppearance, node: &'a FxNode, renderer: &AlchemyRenderer) -> Strip<'a> {
        Strip {
            owner,
            node,
            axes: node.world.get().orientation.transpose() * renderer.camera().orientation(),
            last_across: (NO_SECTION, 0),
            last_up: (0, 0),
            previous: Vector::default(),
            count: 0,
        }
    }

    fn color_byte(value: f32) -> u32 {
        Numbers::truncate_to_int(f64::from(value * 255.0)) as u32 & 0xFF
    }

    fn add_section(
        &mut self,
        batch: &mut FxDrawBatch,
        particle: &FxParticle<BeamParticle>,
        position: Vector,
    ) {
        let properties = FLBeamAppearance::beam_properties(self.node);
        let parameter = self.node.parameter.get();
        let age_fraction = particle.inverse_life_span * particle.age;
        let lod = properties
            .lod_curve
            .sample(parameter, self.node.intensity.get());
        let scale = properties.scale.sample(parameter, age_fraction) * lod;
        let half_width = properties.width.sample(parameter, age_fraction) * scale * 0.5;
        let alpha = properties.alpha.sample(parameter, age_fraction);
        let (red, green, blue) = properties.color.sample(parameter, age_fraction);
        let color = FxMath::alpha_bits(alpha)
            | Self::color_byte(red) << 16
            | Self::color_byte(green) << 8
            | Self::color_byte(blue);
        let frame = self.owner.texture(self.node).frame();
        let v = if (self.count & 1) == (if self.owner.strip_phase.get() { 1 } else { 0 }) {
            frame.v0
        } else {
            frame.v1
        };

        let mut offset = self.axes.get_i() * half_width;
        let mut corner = position - offset;
        let across_left = batch.add_vertex(corner.x, corner.y, corner.z, color, frame.u0, v);
        corner = position + offset;
        let across_right = batch.add_vertex(corner.x, corner.y, corner.z, color, frame.u1, v);
        offset = self.axes.get_j() * half_width;
        corner = position - offset;
        let up_left = batch.add_vertex(corner.x, corner.y, corner.z, color, frame.u0, v);
        corner = position + offset;
        let up_right = batch.add_vertex(corner.x, corner.y, corner.z, color, frame.u1, v);

        if self.last_across.0 != NO_SECTION {
            if properties.quad_texture.get() {
                let middle = (position + self.previous) * 0.5;
                let center = batch.add_vertex(middle.x, middle.y, middle.z, color, 0.5, 0.5);
                batch.add_triangle(self.last_across.0, self.last_across.1, center);
                batch.add_triangle(self.last_across.1, across_right, center);
                batch.add_triangle(across_right, across_left, center);
                batch.add_triangle(across_left, self.last_across.0, center);
                batch.add_triangle(self.last_up.0, self.last_up.1, center);
                batch.add_triangle(self.last_up.1, up_right, center);
                batch.add_triangle(up_right, up_left, center);
                batch.add_triangle(up_left, self.last_up.0, center);
            } else {
                batch.add_quad(
                    self.last_across.0,
                    self.last_across.1,
                    across_left,
                    across_right,
                );
                batch.add_quad(self.last_up.0, self.last_up.1, up_left, up_right);
            }
        }
        self.last_across = (across_left, across_right);
        self.last_up = (up_left, up_right);
        self.previous = position;
        self.count += 1;
    }
}
