use std::cell::OnceCell;
use std::rc::Rc;

use liberty_engine::mathematics::{FastMath, Vector};
use liberty_platform::PrimitiveType;

use super::{
    FxAppearance, FxBatchQueue, FxMath, FxNode, FxNodeProperties, FxParticleKind, FxParticleMotion,
    FxPerpAppearanceProperties, FxPooledAppearance, FxRectAppearance, FxSphere, FxTextureInfo,
    PerpParticle,
};

pub(crate) struct FxPerpAppearance {
    pub pooled: FxPooledAppearance<PerpParticle>,
    texture: OnceCell<FxTextureInfo>,
}

impl FxPerpAppearance {
    pub fn new() -> FxPerpAppearance {
        FxPerpAppearance {
            pooled: FxPooledAppearance::new(),
            texture: OnceCell::new(),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FxPerpAppearanceProperties::new())
    }

    fn perp_properties(node: &FxNode) -> &FxPerpAppearanceProperties {
        node.properties_as::<FxPerpAppearanceProperties>()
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
            PerpParticle::pool(&renderer)
                .borrow_mut()
                .particle_mut(particle)
                .data
                .up_direction = if motion.velocity.equal(Vector::new(1.0, 0.0, 0.0), 0.001) {
                Vector::new(0.0, 0.0, 1.0)
            } else {
                Vector::new(1.0, 0.0, 0.0)
            };
        }
    }

    pub fn destroy(&self, node: &FxNode, appearance: &FxAppearance) {
        self.pooled.destroy(node, appearance);
        if let Some(texture) = self.texture.get() {
            texture.release();
        }
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        let renderer = node.renderer();
        let properties = Self::perp_properties(node);
        let parameter = node.parameter.get();
        let lod = if self.pooled.particles.head().is_some() {
            properties.lod_curve.sample(parameter, node.intensity.get())
        } else {
            0.0
        };
        self.pooled.bound_particles(
            node,
            &renderer,
            |particle| {
                properties
                    .size
                    .sample(parameter, particle.inverse_life_span * particle.age)
                    * lod
            },
            true,
        )
    }

    pub fn update(&self, node: &FxNode, appearance: &FxAppearance, seconds: f32) {
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        let properties = Self::perp_properties(node);
        self.texture(node).update_frame(
            properties.texture_crc.get(),
            properties.use_common_texture_frame.get(),
            &properties.common_texture_frame,
            node.parameter.get(),
            node.age.get(),
            seconds,
        );
        appearance.apply_fields::<PerpParticle>(node, self.pooled.particles.head(), None);
        self.pooled
            .advance_particles(node, &node.renderer(), seconds);
    }

    pub fn draw(&self, node: &FxNode, appearance: &FxAppearance) {
        if self.pooled.particles.head().is_some() {
            appearance.draw_batched(node, FxBatchQueue::Perp);
        }
    }

    pub fn begin_batch(&self, node: &FxNode, vertex_count: i32, index_count: i32) -> bool {
        node.renderer().perp_batch.borrow_mut().begin(
            PrimitiveType::TriangleList,
            vertex_count,
            index_count,
        )
    }

    pub fn submit_batch(&self, node: &FxNode) {
        let renderer = node.renderer();
        if renderer.perp_batch.borrow_mut().end() != 0 {
            FxAppearance::set_batch_state(
                node,
                Self::perp_properties(node).blend.get(),
                &self.texture(node).frame(),
                &(renderer.camera().inverse_transform() * node.world.get()),
            );
            renderer.perp_batch.borrow().draw();
        }
    }

    pub fn append_to_batch(&self, node: &FxNode) {
        let renderer = node.renderer();
        let properties = Self::perp_properties(node);
        let mut batch = renderer.perp_batch.borrow_mut();
        let texture = self.texture(node);
        let per_particle_frame =
            texture.frame_count() != 1 && !properties.use_common_texture_frame.get();
        let angle_fade = properties.viewing_angle_fade.get();

        let world_to_appearance = node.world.get().general_inverse();
        let mut frame = texture.frame();
        let mut shown_frame = -1;
        FxAppearance::flip_frame(&mut frame, properties);
        let camera = renderer.camera().position();
        let parameter = node.parameter.get();
        let lod = properties.lod_curve.sample(parameter, node.intensity.get());
        let mut pool = PerpParticle::pool(&renderer).borrow_mut();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let particle = pool.particle_mut(slot);
            next = particle.next;
            let age_fraction = particle.inverse_life_span * particle.age;
            let mut alpha = properties.alpha.sample(parameter, age_fraction);
            let half_size = properties.size.sample(parameter, age_fraction) * lod * 0.5;
            if half_size <= 0.000001 || alpha <= 0.000001 {
                continue;
            }
            let mut direction = particle.motion.velocity;
            let previous_up = particle.data.up_direction;
            let speed = FastMath::length(direction);
            if speed <= 0.000001 {
                direction = Vector::new(0.0, 1.0, 0.0);
                if Vector::new(0.0, 1.0, 0.0).equal(previous_up, 0.0001) {
                    direction = Vector::new(1.0, 0.0, 0.0);
                }
            } else {
                direction /= speed;
            }
            let position = particle.motion.position;
            if angle_fade {
                let mut to_camera = world_to_appearance.rotate_translate(camera) - position;
                let distance = FastMath::length(to_camera);
                to_camera = if distance <= 0.000001 {
                    Vector::new(0.0, 1.0, 0.0)
                } else {
                    to_camera / distance
                };

                let edge_on = (1.0 - f64::from(Vector::dot(direction, to_camera).abs())) as f32;
                if edge_on > FxRectAppearance::FADE_END {
                    continue;
                }
                if edge_on > FxRectAppearance::FADE_START {
                    let fade =
                        (FxRectAppearance::FADE_END - edge_on) * FxRectAppearance::FADE_SCALE;
                    alpha *= fade;
                    alpha *= fade;
                }
                if alpha <= 0.000001 {
                    continue;
                }
            }
            let color =
                properties.color.sample_packed(parameter, age_fraction) | FxMath::alpha_bits(alpha);
            if per_particle_frame {
                let frame_number = FxMath::frame_number(
                    texture.frame_count(),
                    properties
                        .particle_texture_frame
                        .sample(parameter, age_fraction),
                );
                if frame_number != shown_frame {
                    shown_frame = frame_number;
                    texture.get_frame(frame_number as u32, &mut frame);
                    FxAppearance::flip_frame(&mut frame, properties);
                }
            }
            let mut across = Vector::cross(previous_up, direction);
            FxMath::fast_normalize(&mut across);
            let mut new_up = Vector::cross(direction, across);
            particle.data.up_direction = new_up;
            across *= half_size;
            new_up *= half_size;
            let sum = new_up + across;
            let difference = new_up - across;

            let corner3 = batch.add_vertex(
                position.x + difference.x,
                position.y + difference.y,
                position.z + difference.z,
                color,
                frame.u1,
                frame.v0,
            );
            let corner2 = batch.add_vertex(
                position.x - sum.x,
                position.y - sum.y,
                position.z - sum.z,
                color,
                frame.u0,
                frame.v0,
            );
            let corner1 = batch.add_vertex(
                sum.x + position.x,
                sum.y + position.y,
                sum.z + position.z,
                color,
                frame.u1,
                frame.v1,
            );
            let corner0 = batch.add_vertex(
                position.x - difference.x,
                position.y - difference.y,
                position.z - difference.z,
                color,
                frame.u0,
                frame.v1,
            );
            batch.add_quad(corner0, corner1, corner2, corner3);
        }
    }
}
