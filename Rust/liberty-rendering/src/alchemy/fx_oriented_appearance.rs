use std::cell::OnceCell;
use std::rc::Rc;

use liberty_engine::mathematics::{FastMath, Transform, Vector};
use liberty_platform::PrimitiveType;

use super::{
    FxAppearance, FxDrawBatch, FxMath, FxNode, FxNodeProperties, FxOrientedAppearanceProperties,
    FxParticleKind, FxParticleMotion, FxPooledAppearance, FxRectAppearance, FxSphere,
    FxTextureInfo, OrientedParticle,
};

pub(crate) struct FxOrientedAppearance {
    pub pooled: FxPooledAppearance<OrientedParticle>,
    texture: OnceCell<FxTextureInfo>,
}

impl FxOrientedAppearance {
    pub fn new() -> FxOrientedAppearance {
        FxOrientedAppearance {
            pooled: FxPooledAppearance::new(),
            texture: OnceCell::new(),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FxOrientedAppearanceProperties::new())
    }

    fn oriented_properties(node: &FxNode) -> &FxOrientedAppearanceProperties {
        node.properties_as::<FxOrientedAppearanceProperties>()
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
        self.pooled.new_particle(
            node,
            &renderer,
            motion,
            particle_age,
            particle_life_span,
            false,
        );
    }

    pub fn destroy(&self, node: &FxNode, appearance: &FxAppearance) {
        self.pooled.destroy(node, appearance);
        if let Some(texture) = self.texture.get() {
            texture.release();
        }
    }

    pub fn get_bounding_sphere(&self, node: &FxNode) -> Option<FxSphere> {
        let renderer = node.renderer();
        let properties = Self::oriented_properties(node);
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
                let age_fraction = particle.inverse_life_span * particle.age;
                let scale = properties.scale.sample(parameter, age_fraction) * lod;
                let height = properties.height.sample(parameter, age_fraction);
                let width = properties.width.sample(parameter, age_fraction);
                (if width > height { width } else { height }) * scale
            },
            false,
        )
    }

    pub fn update(&self, node: &FxNode, appearance: &FxAppearance, seconds: f32) {
        appearance.start_update(node, seconds, self.pooled.particles.head().is_some());
        let properties = Self::oriented_properties(node);
        self.texture(node).update_frame(
            properties.texture_crc.get(),
            properties.use_common_texture_frame.get(),
            &properties.common_texture_frame,
            node.parameter.get(),
            node.age.get(),
            seconds,
        );
        appearance.apply_fields::<OrientedParticle>(node, self.pooled.particles.head(), None);
        self.pooled
            .advance_particles(node, &node.renderer(), seconds);
    }

    pub fn draw(&self, node: &FxNode) {
        if self.pooled.particles.head().is_none() {
            return;
        }
        let renderer = node.renderer();
        {
            let mut batch = renderer.oriented_batch.borrow_mut();
            if !batch.begin(
                PrimitiveType::TriangleList,
                self.vertex_count(),
                self.index_count(),
            ) {
                return;
            }
            self.fill_geometry(node, &mut batch);
            if batch.end() == 0 {
                return;
            }
        }
        FxAppearance::set_batch_state(
            node,
            Self::oriented_properties(node).blend.get(),
            &self.texture(node).frame(),
            &(renderer.camera().inverse_transform() * node.world.get()),
        );
        renderer.oriented_batch.borrow().draw();
    }

    fn fill_geometry(&self, node: &FxNode, batch: &mut FxDrawBatch) {
        let renderer = node.renderer();
        let properties = Self::oriented_properties(node);
        let texture = self.texture(node);
        let angle_fade = properties.viewing_angle_fade.get();
        let per_particle_frame =
            texture.frame_count() != 1 && !properties.use_common_texture_frame.get();

        let mut world_to_appearance = Transform::default();
        let mut camera = Vector::default();
        if angle_fade {
            world_to_appearance = node.world.get().general_inverse();
            camera = renderer.camera().position();
        }
        let mut frame = texture.frame();
        FxAppearance::flip_frame(&mut frame, properties);
        let mut shown_frame = -1;
        let parameter = node.parameter.get();
        let lod = properties.lod_curve.sample(parameter, node.intensity.get());
        let pool = OrientedParticle::pool(&renderer).borrow();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let particle = pool.particle(slot);
            next = particle.next;
            let age_fraction = particle.inverse_life_span * particle.age;
            let mut alpha = properties.alpha.sample(parameter, age_fraction);
            let scale = properties.scale.sample(parameter, age_fraction) * lod;
            let height = properties.height.sample(parameter, age_fraction) * scale;
            let width = properties.width.sample(parameter, age_fraction) * scale;
            if alpha == 0.0 || scale < 1.0e-11 {
                continue;
            }
            let orientation;
            let mut position = particle.motion.position;
            if !properties.particle_transform.is_identity() {
                orientation = properties
                    .particle_transform
                    .sample(parameter, age_fraction);
                position += orientation.translation;
            } else {
                orientation = Transform::identity();
            }
            if angle_fade {
                let normal = Vector::cross(
                    orientation.orientation.get_i(),
                    orientation.orientation.get_j(),
                );
                let mut to_camera = world_to_appearance.rotate_translate(camera) - position;
                let distance = FastMath::length(to_camera);
                to_camera = if distance <= 0.000001 {
                    Vector::new(0.0, 1.0, 0.0)
                } else {
                    to_camera / distance
                };

                let edge_on = (1.0 - f64::from(Vector::dot(normal, to_camera).abs())) as f32;
                if edge_on > FxRectAppearance::FADE_END {
                    continue;
                }
                if edge_on > FxRectAppearance::FADE_START {
                    let fade =
                        (FxRectAppearance::FADE_END - edge_on) * FxRectAppearance::FADE_SCALE;
                    alpha *= fade;
                    alpha *= fade;
                }
                if alpha == 0.0 {
                    continue;
                }
            }
            let color =
                FxMath::alpha_bits(alpha) | properties.color.sample_packed(parameter, age_fraction);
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
            let across = orientation.orientation.get_i() * width;
            let upward = orientation.orientation.get_j() * height;
            let bottom_left = position - across - upward;
            let bottom_right = across + position - upward;
            let top_left = position - across + upward;
            let top_right = across + position + upward;

            let corner3 = batch.add_vertex(
                top_right.x,
                top_right.y,
                top_right.z,
                color,
                frame.u1,
                frame.v0,
            );
            let corner2 = batch.add_vertex(
                top_left.x, top_left.y, top_left.z, color, frame.u0, frame.v0,
            );
            let corner1 = batch.add_vertex(
                bottom_right.x,
                bottom_right.y,
                bottom_right.z,
                color,
                frame.u1,
                frame.v1,
            );
            let corner0 = batch.add_vertex(
                bottom_left.x,
                bottom_left.y,
                bottom_left.z,
                color,
                frame.u0,
                frame.v1,
            );
            batch.add_quad(corner0, corner1, corner2, corner3);
        }
    }
}
