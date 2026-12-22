use std::cell::OnceCell;
use std::rc::Rc;

use liberty_engine::mathematics::{Transform, Vector};
use liberty_graphics::textures::TextureFrame;
use liberty_platform::PrimitiveType;

use super::{
    BasicParticle, FxAppearance, FxBasicAppearanceProperties, FxBatchQueue, FxMath, FxNode,
    FxNodeProperties, FxParticleKind, FxParticleMotion, FxPooledAppearance, FxSphere,
    FxTextureInfo,
};

const BLUR_TIME: f32 = 0.033_333_3;

const HALF_FRAME_U: [f32; 3] = [0.0, 0.0, 1.0];

const HALF_FRAME_V: [f32; 3] = [1.0, 0.0, 1.0];

const CENTERED_U: [f32; 3] = [0.5, 0.0, 1.0];

const CENTERED_V: [f32; 3] = [0.0, 1.0, 1.0];

pub(crate) struct FxBasicAppearance {
    pub pooled: FxPooledAppearance<BasicParticle>,
    texture: OnceCell<FxTextureInfo>,
}

impl FxBasicAppearance {
    pub fn new() -> FxBasicAppearance {
        FxBasicAppearance {
            pooled: FxPooledAppearance::new(),
            texture: OnceCell::new(),
        }
    }

    pub fn create_properties() -> Rc<dyn FxNodeProperties> {
        Rc::new(FxBasicAppearanceProperties::new())
    }

    fn basic_properties(node: &FxNode) -> &FxBasicAppearanceProperties {
        node.properties_as::<FxBasicAppearanceProperties>()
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
        let properties = Self::basic_properties(node);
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
        let properties = Self::basic_properties(node);
        self.texture(node).update_frame(
            properties.texture_crc.get(),
            properties.use_common_texture_frame.get(),
            &properties.common_texture_frame,
            node.parameter.get(),
            node.age.get(),
            seconds,
        );
        appearance.apply_fields::<BasicParticle>(node, self.pooled.particles.head(), None);
        self.pooled
            .advance_particles(node, &node.renderer(), seconds);
    }

    pub fn draw(&self, node: &FxNode, appearance: &FxAppearance) {
        if self.pooled.particles.head().is_some() {
            appearance.draw_batched(node, FxBatchQueue::Basic);
        }
    }

    pub fn begin_batch(&self, node: &FxNode, vertex_count: i32, index_count: i32) -> bool {
        node.renderer().basic_batch.borrow_mut().begin(
            PrimitiveType::TriangleList,
            vertex_count,
            index_count,
        )
    }

    pub fn append_to_batch(&self, node: &FxNode) {
        if Self::basic_properties(node).quad_texture.get() {
            self.fill_quads(node);
        } else {
            self.fill_triangles(node);
        }
    }

    pub fn submit_batch(&self, node: &FxNode) {
        let renderer = node.renderer();
        if renderer.basic_batch.borrow_mut().end() != 0 {
            FxAppearance::set_batch_state(
                node,
                Self::basic_properties(node).blend.get(),
                &self.texture(node).frame(),
                &Transform::identity(),
            );
            renderer.basic_batch.borrow().draw();
        }
    }

    fn fill_quads(&self, node: &FxNode) {
        let renderer = node.renderer();
        let properties = Self::basic_properties(node);
        let mut batch = renderer.basic_batch.borrow_mut();
        let parameter = node.parameter.get();
        let lod = properties.lod_curve.sample(parameter, node.intensity.get());
        if lod == 0.0 {
            return;
        }
        let texture = self.texture(node);
        let per_particle_frame =
            texture.frame_count() != 1 && !properties.use_common_texture_frame.get();
        let motion_blur = properties.motion_blur.get();
        let view_world = renderer.camera().inverse_transform() * node.world.get();
        let mut frame = texture.frame();
        FxAppearance::flip_frame(&mut frame, properties);
        let mut shown_frame = -1;
        let pool = BasicParticle::pool(&renderer).borrow();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let particle = pool.particle(slot);
            next = particle.next;
            let position = view_world.rotate_translate(particle.motion.position);
            if position.z > 0.0 {
                continue;
            }
            let age_fraction = particle.inverse_life_span * particle.age;
            let alpha = properties.alpha.sample(parameter, age_fraction);
            let size = properties.size.sample(parameter, age_fraction) * lod;
            if alpha < 0.01 {
                continue;
            }
            let color =
                properties.color.sample_packed(parameter, age_fraction) | FxMath::alpha_bits(alpha);
            let angle = properties.rotate.sample(parameter, age_fraction);
            let aspect = properties.aspect.sample(parameter, age_fraction);
            let (cosine, sine) = FxMath::sin_cos(angle);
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
            let (corner3, corner2, corner1, corner0) = if motion_blur {
                let velocity = view_world.orientation * particle.motion.velocity;
                let mut along = Vector::cross(Vector::cross(position, velocity), position);
                FxMath::fast_normalize(&mut along);
                let tail = position - along * (Vector::dot(velocity, along) * BLUR_TIME);
                along *= size;
                let across = Vector::new(-along.y, along.x, 0.0) * aspect;
                (
                    batch.add_vertex(
                        tail.x - along.x - across.x,
                        tail.y - along.y - across.y,
                        position.z,
                        color,
                        frame.u1,
                        frame.v0,
                    ),
                    batch.add_vertex(
                        position.x + along.x - across.x,
                        position.y + along.y - across.y,
                        position.z,
                        color,
                        frame.u1,
                        frame.v1,
                    ),
                    batch.add_vertex(
                        tail.x - along.x + across.x,
                        tail.y - along.y + across.y,
                        position.z,
                        color,
                        frame.u0,
                        frame.v0,
                    ),
                    batch.add_vertex(
                        position.x + across.x + along.x,
                        position.y + across.y + along.y,
                        position.z,
                        color,
                        frame.u0,
                        frame.v1,
                    ),
                )
            } else {
                let width = aspect * size;
                let across_x = cosine * width;
                let across_y = sine * width;
                let along_x = cosine * size;
                let along_y = sine * size;
                (
                    batch.add_vertex(
                        position.x + along_y + across_x,
                        position.y - across_y + along_x,
                        position.z,
                        color,
                        frame.u1,
                        frame.v0,
                    ),
                    batch.add_vertex(
                        position.x - across_x + along_y,
                        position.y + along_x + across_y,
                        position.z,
                        color,
                        frame.u0,
                        frame.v0,
                    ),
                    batch.add_vertex(
                        position.x + across_x - along_y,
                        position.y - across_y - along_x,
                        position.z,
                        color,
                        frame.u1,
                        frame.v1,
                    ),
                    batch.add_vertex(
                        position.x - across_x - along_y,
                        position.y + across_y - along_x,
                        position.z,
                        color,
                        frame.u0,
                        frame.v1,
                    ),
                )
            };
            batch.add_quad(corner0, corner1, corner2, corner3);
        }
    }

    fn map_triangle_corners(
        frame: &TextureFrame,
        half_frame: bool,
        mapped: bool,
        u: &mut [f32; 3],
        v: &mut [f32; 3],
    ) {
        let corner_u = if half_frame {
            &HALF_FRAME_U
        } else {
            &CENTERED_U
        };
        let corner_v = if half_frame {
            &HALF_FRAME_V
        } else {
            &CENTERED_V
        };
        let width = frame.u1 - frame.u0;
        let height = frame.v1 - frame.v0;
        for corner in 0..3 {
            u[corner] = if mapped {
                corner_u[corner] * width + frame.u0
            } else {
                corner_u[corner]
            };
            v[corner] = if mapped {
                corner_v[corner] * height + frame.v0
            } else {
                corner_v[corner]
            };
        }
    }

    fn fill_triangles(&self, node: &FxNode) {
        let renderer = node.renderer();
        let properties = Self::basic_properties(node);
        let mut batch = renderer.basic_batch.borrow_mut();
        let texture = self.texture(node);
        let per_particle_frame =
            texture.frame_count() != 1 && !properties.use_common_texture_frame.get();
        let half_frame = properties.triangle_texture.get();
        let view_world = renderer.camera().inverse_transform() * node.world.get();
        let mut frame = texture.frame();
        FxAppearance::flip_frame(&mut frame, properties);
        let mut u = [0.0f32; 3];
        let mut v = [0.0f32; 3];
        Self::map_triangle_corners(&frame, half_frame, !per_particle_frame, &mut u, &mut v);
        let mut shown_frame = -1;
        let parameter = node.parameter.get();
        let lod = properties.lod_curve.sample(parameter, node.intensity.get());
        let pool = BasicParticle::pool(&renderer).borrow();
        let mut next = self.pooled.particles.head();
        while let Some(slot) = next {
            let particle = pool.particle(slot);
            next = particle.next;
            let age_fraction = particle.inverse_life_span * particle.age;
            let alpha = properties.alpha.sample(parameter, age_fraction);
            let size = properties.size.sample(parameter, age_fraction) * lod;
            if alpha < 0.01 {
                continue;
            }
            let position = view_world.rotate_translate(particle.motion.position);
            let color =
                FxMath::alpha_bits(alpha) | properties.color.sample_packed(parameter, age_fraction);
            let radius = size + size;
            let half_side = radius * 0.866_025_4;
            let angle = properties.rotate.sample(parameter, age_fraction);
            let (cosine, sine) = FxMath::sin_cos(angle);
            let side_x = cosine * half_side;
            let side_y = sine * half_side;
            let center_x = cosine * size;
            let center_y = sine * size;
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
                    Self::map_triangle_corners(
                        &frame,
                        properties.triangle_texture.get(),
                        true,
                        &mut u,
                        &mut v,
                    );
                }
            }
            let first = batch.add_vertex(
                position.x + side_x - center_y,
                position.y - side_y - center_x,
                position.z,
                color,
                u[2],
                v[2],
            );
            let second = batch.add_vertex(
                position.x - side_x - center_y,
                position.y + side_y - center_x,
                position.z,
                color,
                u[1],
                v[1],
            );
            let third = batch.add_vertex(
                sine * radius + position.x,
                cosine * radius + position.y,
                position.z,
                color,
                u[0],
                v[0],
            );
            batch.add_triangle(third, second, first);
        }
    }
}
