use std::any::Any;
use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};
use std::sync::LazyLock;

use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::{Transform, Vector};
use liberty_engine::scene::{EngineInstance, EngineInstanceRef};
use liberty_graphics::RenderPipelineRef;
use liberty_platform::{FloatConversion, PrimitiveType};

use crate::PipelineExtensions;
use crate::materials::{DrawOptions, MaterialContext, MaterialRef};
use crate::meshes::SphereMeshArchetype;
use crate::meshes::sphere_mesh_patch::SphereMeshPatch;

const CUBE_FACES: usize = 6;

const MIN_LEVEL: i32 = 3;

const DEFAULT_MAX_LEVEL: i32 = 9;

const CUBE_CORNER: f32 = 0.57735026;

const CUBE_CORNER_LIMIT: f64 = 0.577350269;

const FACE_NORMALS: [Vector; 6] = [
    Vector::new(0.0, 0.0, 1.0),
    Vector::new(1.0, 0.0, 0.0),
    Vector::new(0.0, 0.0, -1.0),
    Vector::new(-1.0, 0.0, 0.0),
    Vector::new(0.0, 1.0, 0.0),
    Vector::new(0.0, -1.0, 0.0),
];

const CORNER_SIGNS: [Vector; 8] = [
    Vector::new(1.0, 1.0, 1.0),
    Vector::new(1.0, 1.0, -1.0),
    Vector::new(-1.0, 1.0, -1.0),
    Vector::new(-1.0, 1.0, 1.0),
    Vector::new(1.0, -1.0, 1.0),
    Vector::new(1.0, -1.0, -1.0),
    Vector::new(-1.0, -1.0, -1.0),
    Vector::new(-1.0, -1.0, 1.0),
];

const FACE_CORNERS: [[usize; 4]; 6] = [
    [0, 3, 4, 7],
    [0, 1, 4, 5],
    [1, 2, 5, 6],
    [2, 3, 6, 7],
    [0, 1, 2, 3],
    [4, 5, 6, 7],
];

static FACE_ROTATIONS: LazyLock<[Transform; 6]> =
    LazyLock::new(SphereMeshInstance::make_face_rotations);

pub struct SphereMeshInstance {
    archetype: Rc<SphereMeshArchetype>,
    instance: Weak<EngineInstance>,
    materials: RefCell<Vec<Option<MaterialRef>>>,
    has_atmosphere: bool,
    radius: f32,
    patch: RefCell<SphereMeshPatch>,
    pixel_error: Cell<f32>,
    max_level: Cell<i32>,
    current_level: Cell<i32>,
    dirty: Cell<bool>,
}

impl SphereMeshInstance {
    pub(crate) fn new(
        archetype: Rc<SphereMeshArchetype>,
        instance: &EngineInstanceRef,
    ) -> SphereMeshInstance {
        let radius = archetype.data().radius();
        let materials = archetype.materials();
        let has_atmosphere = materials.len() > CUBE_FACES;
        SphereMeshInstance {
            archetype,
            instance: Rc::downgrade(instance),
            materials: RefCell::new(materials),
            has_atmosphere,
            radius,
            patch: RefCell::new(SphereMeshPatch::new()),
            pixel_error: Cell::new(1.5),
            max_level: Cell::new(DEFAULT_MAX_LEVEL),
            current_level: Cell::new(-1),
            dirty: Cell::new(false),
        }
    }

    pub fn set_pixel_error(&self, error: f32) {
        self.pixel_error.set(error);
    }

    pub fn set_max_tessellation_level(&self, level: i32) {
        self.max_level.set(level);
        self.dirty.set(true);
    }

    pub(crate) fn hook_up(&self) {
        use crate::meshes::MeshPart;
        self.archetype.hook_up();
        let source = self.archetype.materials();
        let mut materials = self.materials.borrow_mut();
        let count = materials.len().min(source.len());
        materials[..count].clone_from_slice(&source[..count]);
    }

    pub(crate) fn render(
        &self,
        pipeline: &RenderPipelineRef,
        camera: &dyn IRenderCamera,
        material: Option<&MaterialRef>,
    ) {
        let materials = self.materials.borrow().clone();
        if materials.is_empty() {
            return;
        }
        let Some(instance) = self.instance.upgrade() else {
            return;
        };
        let world_to_view = camera.inverse_transform();
        let object_to_world = instance.transform();
        let planet_radius = self.archetype.data().radius();
        let atmosphere_radius =
            self.archetype.data().atmosphere_scale() * self.archetype.data().radius();

        let position = camera.position();
        let mut to_camera = Vector::new(
            position.x - object_to_world.translation.x,
            position.y - object_to_world.translation.y,
            position.z - object_to_world.translation.z,
        );
        let distance =
            (to_camera.x * to_camera.x + to_camera.z * to_camera.z + to_camera.y * to_camera.y)
                .sqrt();
        let inverse_distance = 1.0 / distance;
        to_camera = Vector::new(
            to_camera.x * inverse_distance,
            to_camera.y * inverse_distance,
            to_camera.z * inverse_distance,
        );

        let mut nearest_face: i32 = -1;
        let mut nearest_dot = -1.0f32;
        for (face, face_normal) in FACE_NORMALS.iter().enumerate() {
            let normal = object_to_world.orientation * *face_normal;
            let dot = to_camera.x * normal.x + to_camera.z * normal.z + to_camera.y * normal.y;
            if dot > nearest_dot {
                nearest_dot = dot;
                nearest_face = face as i32;
            }
        }

        let mut corners = [Vector::default(); 8];
        let mut visible = [false; 8];
        if nearest_face >= 0 {
            for &corner in FACE_CORNERS[nearest_face as usize].iter() {
                corners[corner] =
                    object_to_world.orientation * (CUBE_CORNER * CORNER_SIGNS[corner]);
            }
            Self::mark_visible(
                nearest_face as usize,
                &corners,
                to_camera,
                Self::horizon(inverse_distance, planet_radius),
                &mut visible,
            );
        }

        let allowed_surface_error = distance * self.pixel_error.get()
            / (camera.z_near() * camera.horizontal_projection_constant());
        self.update_tessellation(allowed_surface_error);
        let (vertices, indices) = {
            let patch = self.patch.borrow();
            (patch.vertices().clone(), patch.indices().clone())
        };
        let vertex_count = vertices.vertex_count;
        let index_count = indices.len() as i32;
        let mut context = MaterialContext {
            instance: Some(instance.clone()),
            world_to_view,
            vertices: Some(vertices),
            indices,
            ..MaterialContext::new()
        };

        let mut side = 0usize;
        for face in 0..CUBE_FACES {
            let mut drawn = materials[side].clone();
            context.material = None;
            if let Some(material) = material {
                context.material = drawn;
                drawn = Some(material.clone());
            }
            if Self::is_visible(face, nearest_face, &visible) {
                let face_to_world = object_to_world * FACE_ROTATIONS[face];
                pipeline.borrow_mut().set_object_transform(
                    &world_to_view,
                    &face_to_world,
                    false,
                    None,
                );
                context.object_to_world = face_to_world;
                Self::draw(drawn.as_ref(), &context, vertex_count, index_count);
            }
            side = (side + 1) % materials.len();
        }

        if self.has_atmosphere && material.is_none() {
            let atmosphere = materials[side].clone();
            context.material = None;
            if nearest_face >= 0 {
                Self::mark_visible(
                    nearest_face as usize,
                    &corners,
                    to_camera,
                    Self::horizon(inverse_distance, atmosphere_radius),
                    &mut visible,
                );
            }
            context.component_context = Some(instance.clone() as Rc<dyn Any>);
            for face in 0..CUBE_FACES {
                if Self::is_visible(face, nearest_face, &visible) {
                    context.object_to_world = object_to_world * FACE_ROTATIONS[face];
                    Self::draw(atmosphere.as_ref(), &context, vertex_count, index_count);
                }
            }
        }
    }

    fn draw(
        drawn: Option<&MaterialRef>,
        context: &MaterialContext,
        vertex_count: i32,
        index_count: i32,
    ) {
        let Some(drawn) = drawn else {
            return;
        };
        drawn.submit(
            context,
            PrimitiveType::TriangleList,
            0,
            vertex_count,
            0,
            index_count,
            DrawOptions::default(),
        );
    }

    fn update_tessellation(&self, error: f32) {
        let angle = ((1.0f32 - error / self.radius) as f64).acos();
        let exact = 2.0 * ((std::f64::consts::PI * 0.5 / angle).log10() / 2.0f64.log10()) + 0.5;
        let mut level = if exact.is_finite() {
            FloatConversion::double_to_int(exact)
        } else {
            0
        };
        level = level.max(MIN_LEVEL).min(self.max_level.get());
        if level == self.current_level.get() && !self.dirty.get() {
            return;
        }
        self.current_level.set(level);
        self.patch.borrow_mut().tessellate(self.radius, level);
        self.dirty.set(false);
    }

    fn horizon(inverse_distance: f32, sphere_radius: f32) -> f32 {
        let horizon = inverse_distance * sphere_radius;
        if horizon as f64 > CUBE_CORNER_LIMIT {
            CUBE_CORNER
        } else {
            horizon
        }
    }

    fn mark_visible(
        face: usize,
        corners: &[Vector; 8],
        to_camera: Vector,
        horizon: f32,
        visible: &mut [bool; 8],
    ) {
        for &corner in FACE_CORNERS[face].iter() {
            let direction = corners[corner];
            visible[corner] =
                to_camera.z * direction.z + to_camera.y * direction.y + to_camera.x * direction.x
                    > horizon;
        }
    }

    fn is_visible(face: usize, nearest_face: i32, visible: &[bool; 8]) -> bool {
        let corners = FACE_CORNERS[face];
        face as i32 == nearest_face
            || visible[corners[0]]
            || visible[corners[1]]
            || visible[corners[2]]
            || visible[corners[3]]
    }

    fn make_face_rotations() -> [Transform; 6] {
        let half_turn = std::f64::consts::PI as f32;
        let quarter_turn = (std::f64::consts::PI * 0.5) as f32;
        [
            Transform::identity(),
            Self::about_y(quarter_turn),
            Self::about_y(half_turn),
            Self::about_y(-quarter_turn),
            Self::about_x(-quarter_turn),
            Self::about_x(quarter_turn),
        ]
    }

    fn about_x(angle: f32) -> Transform {
        let mut rotation = Transform::identity();
        let (cosine, sine) = ((angle as f64).cos() as f32, (angle as f64).sin() as f32);
        rotation.orientation.m11 = cosine;
        rotation.orientation.m12 = -sine;
        rotation.orientation.m21 = sine;
        rotation.orientation.m22 = cosine;
        rotation
    }

    fn about_y(angle: f32) -> Transform {
        let mut rotation = Transform::identity();
        let (cosine, sine) = ((angle as f64).cos() as f32, (angle as f64).sin() as f32);
        rotation.orientation.m00 = cosine;
        rotation.orientation.m02 = sine;
        rotation.orientation.m20 = -sine;
        rotation.orientation.m22 = cosine;
        rotation
    }
}
