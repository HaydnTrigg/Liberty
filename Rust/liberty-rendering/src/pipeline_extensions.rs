use std::cell::RefCell;

use liberty_engine::mathematics::{Transform, Vector};
use liberty_graphics::numerics::{Matrix4x4, Vector3, Vector4};
use liberty_graphics::{Light, RenderPipeline, VertexBufferDescription};
use liberty_platform::VertexFormat;
use liberty_thorn::D3DLight;

pub trait PipelineExtensions {
    fn set_model_view_transform(&mut self, transform: &Transform);

    fn set_world_transform(&mut self, transform: &Transform);

    fn set_view_transform(&mut self, transform: &Transform);

    fn set_object_transform(
        &mut self,
        world_to_view: &Transform,
        object_to_world: &Transform,
        set_view: bool,
        modifier: Option<Transform>,
    );

    fn project(&self, point: Vector) -> Vector4;
}

impl PipelineExtensions for RenderPipeline {
    fn set_model_view_transform(&mut self, transform: &Transform) {
        self.set_model_view(matrix_of(transform));
    }

    fn set_world_transform(&mut self, transform: &Transform) {
        self.set_world(matrix_of(transform));
    }

    fn set_view_transform(&mut self, transform: &Transform) {
        self.set_view(matrix_of(transform));
    }

    fn set_object_transform(
        &mut self,
        world_to_view: &Transform,
        object_to_world: &Transform,
        set_view: bool,
        modifier: Option<Transform>,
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

    fn project(&self, point: Vector) -> Vector4 {
        let projection = self.projection();
        Vector4::new(
            point.x * projection.m11
                + point.y * projection.m21
                + point.z * projection.m31
                + projection.m41,
            point.x * projection.m12
                + point.y * projection.m22
                + point.z * projection.m32
                + projection.m42,
            point.x * projection.m13
                + point.y * projection.m23
                + point.z * projection.m33
                + projection.m43,
            point.x * projection.m14
                + point.y * projection.m24
                + point.z * projection.m34
                + projection.m44,
        )
    }
}

pub fn pipeline_values(light: &D3DLight) -> Light {
    Light {
        r#type: light.r#type,
        diffuse: Vector4::new(
            light.diffuse.r,
            light.diffuse.g,
            light.diffuse.b,
            light.diffuse.a,
        ),
        specular: Vector4::new(
            light.specular.r,
            light.specular.g,
            light.specular.b,
            light.specular.a,
        ),
        ambient: Vector4::new(
            light.ambient.r,
            light.ambient.g,
            light.ambient.b,
            light.ambient.a,
        ),
        position: Vector3::new(light.position.x, light.position.y, light.position.z),
        direction: Vector3::new(light.direction.x, light.direction.y, light.direction.z),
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

fn matrix_of(transform: &Transform) -> Matrix4x4 {
    let orientation = &transform.orientation;
    let translation = &transform.translation;
    Matrix4x4 {
        m11: orientation.m00,
        m12: orientation.m10,
        m13: orientation.m20,
        m14: 0.0,
        m21: orientation.m01,
        m22: orientation.m11,
        m23: orientation.m21,
        m24: 0.0,
        m31: orientation.m02,
        m32: orientation.m12,
        m33: orientation.m22,
        m34: 0.0,
        m41: translation.x,
        m42: translation.y,
        m43: translation.z,
        m44: 1.0,
    }
}
