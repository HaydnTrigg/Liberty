use std::cell::RefCell;

use glam::{Affine3, Mat4, Vec3, Vec4};
use liberty_graphics::{Light, RenderPipeline, VertexBufferDescription};
use liberty_platform::VertexFormat;
use liberty_thorn::D3DLight;

pub trait PipelineExtensions {
    fn set_model_view_transform(&mut self, transform: &Affine3);

    fn set_world_transform(&mut self, transform: &Affine3);

    fn set_view_transform(&mut self, transform: &Affine3);

    fn set_object_transform(
        &mut self,
        world_to_view: &Affine3,
        object_to_world: &Affine3,
        set_view: bool,
        modifier: Option<Affine3>,
    );

    fn project(&self, point: Vec3) -> Vec4;
}

impl PipelineExtensions for RenderPipeline {
    fn set_model_view_transform(&mut self, transform: &Affine3) {
        self.set_model_view(Mat4::from(*transform));
    }

    fn set_world_transform(&mut self, transform: &Affine3) {
        self.set_world(Mat4::from(*transform));
    }

    fn set_view_transform(&mut self, transform: &Affine3) {
        self.set_view(Mat4::from(*transform));
    }

    fn set_object_transform(
        &mut self,
        world_to_view: &Affine3,
        object_to_world: &Affine3,
        set_view: bool,
        modifier: Option<Affine3>,
    ) {
        if self.view_space_lights() {
            let model = match modifier {
                Some(adjust) => adjust * *object_to_world,
                None => *object_to_world,
            };
            self.set_model_view_transform(&(*world_to_view * model));
            return;
        }
        self.set_world_transform(object_to_world);
        if set_view {
            self.set_view_transform(world_to_view);
        }
    }

    fn project(&self, point: Vec3) -> Vec4 {
        self.projection() * point.extend(1.0)
    }
}

pub fn pipeline_values(light: &D3DLight) -> Light {
    Light {
        r#type: light.r#type,
        diffuse: Vec4::new(
            light.diffuse.r,
            light.diffuse.g,
            light.diffuse.b,
            light.diffuse.a,
        ),
        specular: Vec4::new(
            light.specular.r,
            light.specular.g,
            light.specular.b,
            light.specular.a,
        ),
        ambient: Vec4::new(
            light.ambient.r,
            light.ambient.g,
            light.ambient.b,
            light.ambient.a,
        ),
        position: Vec3::new(light.position.x, light.position.y, light.position.z),
        direction: Vec3::new(light.direction.x, light.direction.y, light.direction.z),
        range: light.range,
        falloff: light.falloff,
        constant_attenuation: light.constant_attenuation,
        linear_attenuation: light.linear_attenuation,
        quadratic_attenuation: light.quadratic_attenuation,
        theta: light.theta,
        phi: light.phi,
    }
}

thread_local! {
    static SCRATCH: RefCell<Vec<u8>> = const { RefCell::new(Vec::new()) };
}

pub fn scratch_vertices<R>(
    format: VertexFormat,
    count: i32,
    use_scratch: impl FnOnce(&mut [u8]) -> R,
) -> R {
    let length = (count * format.size()) as usize;
    let mut scratch = SCRATCH.with(|scratch| std::mem::take(&mut *scratch.borrow_mut()));
    if scratch.len() < length {
        scratch = vec![0; length];
    }
    let cleared = &mut scratch[..length];
    cleared.fill(0);
    let result = use_scratch(cleared);
    SCRATCH.with(|slot| *slot.borrow_mut() = scratch);
    result
}

pub fn pack_vertices<R>(
    vertices: &VertexBufferDescription,
    start: i32,
    count: i32,
    use_packed: impl FnOnce(&mut [u8]) -> R,
) -> R {
    scratch_vertices(vertices.format, count, |packed| {
        vertices.copy_to(packed, vertices.format, start, count);
        use_packed(packed)
    })
}
