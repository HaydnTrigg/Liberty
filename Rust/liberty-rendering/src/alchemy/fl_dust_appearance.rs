use std::cell::{Cell, OnceCell};
use std::cmp::Ordering;
use std::rc::Rc;

use liberty_engine::mathematics::{Transform, Vector};
use liberty_platform::PrimitiveType;

use super::{
    DustParticle, FLDustAppearanceProperties, FxAppearance, FxDrawBatch, FxMath, FxNode,
    FxNodeProperties, FxParticle, FxParticleKind, FxParticleMotion, FxPooledAppearance, FxSphere,
    FxTextureInfo,
};

const STRETCH_SCALE: f32 = 0.035;

const STRETCH_LIMIT: f32 = 100.0;

const FULL_SPEED: f32 = 100.0;

const VANISH_SPEED: f32 = 1200.0;

const JOLT_START: f32 = 20.0;

const JOLT_END: f32 = 35.0;

pub(crate) struct FLDustAppearance {
    pub pooled: FxPooledAppearance<DustParticle>,
    texture: OnceCell<FxTextureInfo>,
    view_world: Cell<Transform>,
    frame_seconds: Cell<f32>,
    previous_camera: Cell<Vector>,
    previous_travel: Cell<f32>,
}

impl FLDustAppearance {
    pub fn new() -> FLDustAppearance {
        FLDustAppearance {
            pooled: FxPooledAppearance::new(),
            texture: OnceCell::new(),
            view_world: Cell::new(Transform::identity()),
            frame_seconds: Cell::new(0.05),
            previous_camera: Cell::new(Vector::default()),
            previous_travel: Cell::new(0.0),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FLDustAppearanceProperties::new())
    }

    fn dust_properties(node: &FxNode) -> &FLDustAppearanceProperties {
        node.properties_as::<FLDustAppearanceProperties>()
    }

    fn texture(&self, node: &FxNode) -> &FxTextureInfo {
        self.texture
            .get_or_init(|| FxTextureInfo::new(node.renderer().textures.clone()))
    }

    pub fn vertex_count(&self) -> i32 {
        4i32.wrapping_mul(self.pooled.particle_count())
    }

    pub fn index_count(&self) -> i32 {
        6i32.wrapping_mul(self.pooled.particle_count())
    }

    pub fn emit_particle(
        &self,
        node: &FxNode,
        motion: &FxParticleMotion,
        particle_age: f32,
        particle_life_span: f32,
    ) {
        let renderer = node.renderer();
        if let Some(particle) = self.pooled.new_particle(
            node,
            &renderer,
            motion,
            particle_age,
            particle_life_span,
            false,
        ) {
            DustParticle::pool(&renderer)
                .borrow_mut()
                .particle_mut(particle)
                .data
                .view_position = self.view_world.get().rotate_translate(motion.position);
        }
    }

    pub fn destroy(&self, node: &FxNode, appearance: &FxAppearance) {
        self.pooled.destroy(node, appearance);
        if let Some(texture) = self.texture.get() {
            texture.release();
        }
    }

    fn particle_radius(node: &FxNode, particle: &FxParticle<DustParticle>) -> f32 {
        Self::dust_properties(node).size.sample(
            node.parameter.get(),
            particle.inverse_life_span * particle.age,
        )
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
        self.frame_seconds.set(seconds);
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        let properties = Self::dust_properties(node);
        self.texture(node).update_frame(
            properties.texture_crc.get(),
            properties.use_common_texture_frame.get(),
            &properties.common_texture_frame,
            node.parameter.get(),
            node.age.get(),
            seconds,
        );
        appearance.apply_fields::<DustParticle>(node, self.pooled.particles.head(), None);
        self.pooled
            .advance_particles(node, &node.renderer(), seconds);
    }

    fn travel_fade(&self, travel: f32) -> f32 {
        let speed = travel / self.frame_seconds.get();
        let mut fade;
        if speed < FULL_SPEED {
            let rest = (1.0 - f64::from(speed / FULL_SPEED)) as f32;
            fade = (1.0 - f64::from(rest * rest)) as f32;
        } else if speed < VANISH_SPEED {
            let over = (speed - FULL_SPEED) / (VANISH_SPEED - FULL_SPEED);
            fade = 1.0 - over * over;
        } else {
            fade = 0.0;
        }
        let jolt = (self.previous_travel.get() - travel).abs();
        if jolt > JOLT_START {
            fade = if jolt < JOLT_END {
                ((1.0 - f64::from((jolt - JOLT_START) / (JOLT_END - JOLT_START))) * f64::from(fade))
                    as f32
            } else {
                0.0
            };
        }
        fade
    }

    fn fill_geometry(&self, node: &FxNode, batch: &mut FxDrawBatch, fade: f32) {
        let renderer = node.renderer();
        let properties = Self::dust_properties(node);
        let mut frame = self.texture(node).frame();
        FxAppearance::flip_frame(&mut frame, properties);
        let view_world = self.view_world.get();
        let frame_seconds = self.frame_seconds.get();
        let parameter = node.parameter.get();
        let mut pool = DustParticle::pool(&renderer).borrow_mut();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let particle = pool.particle_mut(slot);
            next = particle.next;
            let position = view_world.rotate_translate(particle.motion.position);
            if position.z.partial_cmp(&-1.0) != Some(Ordering::Greater)
                && particle.data.view_position.z.partial_cmp(&-1.0) != Some(Ordering::Greater)
            {
                let age_fraction = particle.inverse_life_span * particle.age;
                let alpha = properties.alpha.sample(parameter, age_fraction) * fade;
                let half_size = Self::particle_radius(node, particle) * 0.5;
                let motion = position - particle.data.view_position;
                let mut screen_direction = Vector::cross(Vector::cross(position, motion), position);
                FxMath::fast_normalize(&mut screen_direction);
                let velocity = motion * STRETCH_SCALE / frame_seconds;
                let mut reach = Vector::dot(velocity, screen_direction) * 0.5;
                if f64::from(reach) < 0.025 {
                    screen_direction = Vector::new(0.0, 1.0, 0.0);
                }
                if reach > STRETCH_LIMIT {
                    reach = STRETCH_LIMIT;
                }
                let extent = screen_direction * (reach + half_size);
                let head = extent * 0.65;
                let tail = extent * 1.5384616;
                let side = Vector::new(-screen_direction.y, screen_direction.x, 0.0) * half_size;
                if alpha > 0.01 {
                    let color = properties.color.sample_packed(parameter, age_fraction)
                        | FxMath::alpha_bits(alpha);
                    let corner3 = batch.add_vertex(
                        position.x - tail.x,
                        position.y - tail.y,
                        position.z - tail.z,
                        color,
                        frame.u1,
                        frame.v0,
                    );
                    let corner2 = batch.add_vertex(
                        position.x + side.x,
                        position.y + side.y,
                        position.z,
                        color,
                        frame.u1,
                        frame.v1,
                    );
                    let corner1 = batch.add_vertex(
                        position.x - side.x,
                        position.y - side.y,
                        position.z,
                        color,
                        frame.u0,
                        frame.v0,
                    );
                    let corner0 = batch.add_vertex(
                        position.x + head.x,
                        position.y + head.y,
                        position.z + head.z,
                        color,
                        frame.u0,
                        frame.v1,
                    );
                    batch.add_quad(corner0, corner1, corner2, corner3);
                }
            }
            particle.data.view_position = position;
        }
    }

    pub fn draw(&self, node: &FxNode) {
        if self.pooled.particles.head().is_none() {
            return;
        }
        let renderer = node.renderer();
        let camera = renderer.camera();
        let view = camera.inverse_transform();
        self.view_world.set(view * node.world.get());
        let position = camera.position();
        let travel = view.orientation * (position - self.previous_camera.get());
        let travel_length = travel.magnitude();
        let fade = self.travel_fade(travel_length);
        let drawn = {
            let mut batch = renderer.dust_batch.borrow_mut();
            if batch.begin(
                PrimitiveType::TriangleList,
                self.vertex_count(),
                self.index_count(),
            ) {
                self.fill_geometry(node, &mut batch, fade);
                batch.end() != 0
            } else {
                false
            }
        };
        if drawn {
            FxAppearance::set_batch_state(
                node,
                Self::dust_properties(node).blend.get(),
                &self.texture(node).frame(),
                &Transform::identity(),
            );
            renderer.dust_batch.borrow().draw();
        }
        self.previous_camera.set(position);
        self.previous_travel.set(travel_length);
    }
}
