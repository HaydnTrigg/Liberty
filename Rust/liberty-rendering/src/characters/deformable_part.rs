use std::cell::{Cell, Ref, RefCell, RefMut};
use std::rc::Rc;

use liberty_engine::cameras::IRenderCamera;
use liberty_graphics::{PipelineIndexBuffer, PipelineVertexBuffer};

use super::{DeformableComponent, DeformableMeshRef, DfmVertex, SkeletonInstance};
use crate::materials::{MaterialIndexBuffer, MaterialVertexBuffer};
use glam::Vec3;

pub struct DeformablePart {
    component: Rc<DeformableComponent>,
    meshes: RefCell<Vec<DeformableMeshRef>>,
    skeleton: RefCell<Option<Rc<SkeletonInstance>>>,
    vertex_buffer: RefCell<PipelineVertexBuffer>,
    index_buffer: RefCell<PipelineIndexBuffer>,
    mesh: RefCell<Option<DeformableMeshRef>>,
    vertices: RefCell<Vec<DfmVertex>>,
    indices: RefCell<Vec<u16>>,
    mesh_changed: Cell<bool>,
    pose_changed: Cell<bool>,
}

fn same_mesh(first: Option<&DeformableMeshRef>, second: Option<&DeformableMeshRef>) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => Rc::ptr_eq(first, second),
        (None, None) => true,
        _ => false,
    }
}

impl DeformablePart {
    pub(crate) fn new(component: &Rc<DeformableComponent>) -> DeformablePart {
        DeformablePart {
            component: component.clone(),
            meshes: RefCell::new(Vec::new()),
            skeleton: RefCell::new(None),
            vertex_buffer: RefCell::new(PipelineVertexBuffer::none()),
            index_buffer: RefCell::new(PipelineIndexBuffer::none()),
            mesh: RefCell::new(None),
            vertices: RefCell::new(Vec::new()),
            indices: RefCell::new(Vec::new()),
            mesh_changed: Cell::new(true),
            pose_changed: Cell::new(false),
        }
    }

    pub fn skeleton(&self) -> Rc<SkeletonInstance> {
        self.skeleton
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The part has no skeleton."))
    }

    pub(crate) fn has_skeleton(&self) -> bool {
        self.skeleton.borrow().is_some()
    }

    pub fn mesh(&self) -> Option<DeformableMeshRef> {
        self.mesh.borrow().clone()
    }

    pub fn mesh_count(&self) -> i32 {
        self.meshes.borrow().len() as i32
    }

    pub fn get_mesh(&self, index: i32) -> DeformableMeshRef {
        self.meshes.borrow()[index as usize].clone()
    }

    pub fn vertices(&self) -> Ref<'_, Vec<DfmVertex>> {
        self.vertices.borrow()
    }

    pub fn indices(&self) -> Ref<'_, Vec<u16>> {
        self.indices.borrow()
    }

    pub(crate) fn vertex_buffer(&self) -> MaterialVertexBuffer {
        MaterialVertexBuffer::new(self.vertex_buffer.borrow().clone(), 0)
    }

    pub(crate) fn index_buffer(&self) -> MaterialIndexBuffer {
        MaterialIndexBuffer::new(self.index_buffer.borrow().clone(), 0)
    }

    pub(crate) fn create(
        &self,
        skeleton: Rc<SkeletonInstance>,
        part_meshes: Vec<DeformableMeshRef>,
    ) -> bool {
        *self.skeleton.borrow_mut() = Some(skeleton);

        let mut max_vertices = 0;
        let mut max_indices = 0;
        for mesh in &part_meshes {
            if mesh.vertex_count() > max_vertices {
                max_vertices = mesh.vertex_count();
            }
            if mesh.index_count() > max_indices {
                max_indices = mesh.index_count();
            }
        }
        *self.meshes.borrow_mut() = part_meshes;

        *self.vertices.borrow_mut() = vec![DfmVertex::default(); max_vertices as usize];
        *self.indices.borrow_mut() = vec![0; max_indices as usize];
        true
    }

    pub(crate) fn destroy(&self) {
        let vertex_buffer = self.vertex_buffer.replace(PipelineVertexBuffer::none());
        vertex_buffer.dispose();
        let index_buffer = self.index_buffer.replace(PipelineIndexBuffer::none());
        index_buffer.dispose();

        let meshes = self.meshes.take();
        for mesh in &meshes {
            mesh.release();
        }
        *self.mesh.borrow_mut() = None;
        let skeleton = self.skeleton.borrow().clone();
        if let Some(skeleton) = skeleton {
            skeleton.release();
        }
    }

    pub(crate) fn lock_vertices(&self, count: i32) -> Option<RefMut<'_, Vec<DfmVertex>>> {
        let vertices = self.vertices.borrow_mut();
        if !vertices.is_empty() && count as usize <= vertices.len() {
            Some(vertices)
        } else {
            None
        }
    }

    pub(crate) fn unlock_vertices(&self, count: i32) -> bool {
        let vertex_buffer = self.vertex_buffer.borrow().clone();
        if vertex_buffer == PipelineVertexBuffer::none() {
            let pipeline = self.component.pipeline().clone();
            let created = pipeline
                .borrow_mut()
                .create_vertex_buffer::<DfmVertex>(DfmVertex::FORMAT, &self.vertices.borrow());
            *self.vertex_buffer.borrow_mut() = created;
        } else {
            vertex_buffer.update::<DfmVertex>(&self.vertices.borrow()[..count as usize]);
        }
        true
    }

    pub(crate) fn lock_indices(&self, count: i32) -> Option<RefMut<'_, Vec<u16>>> {
        let indices = self.indices.borrow_mut();
        if !indices.is_empty() && count as usize <= indices.len() {
            Some(indices)
        } else {
            None
        }
    }

    pub(crate) fn unlock_indices(&self, count: i32) -> bool {
        let index_buffer = self.index_buffer.borrow().clone();
        if index_buffer == PipelineIndexBuffer::none() {
            let pipeline = self.component.pipeline().clone();
            let created = pipeline
                .borrow_mut()
                .create_index_buffer(&self.indices.borrow());
            *self.index_buffer.borrow_mut() = created;
        } else {
            index_buffer.update(&self.indices.borrow()[..count as usize]);
        }
        true
    }

    pub(crate) fn get_bounding_sphere(&self) -> Option<(f32, Vec3)> {
        let first = self.meshes.borrow().first().cloned()?;
        let (radius, center) = first.get_bounding_sphere()?;
        Some((
            radius,
            self.skeleton().bones()[0]
                .transform()
                .transform_point3(center),
        ))
    }

    pub(crate) fn set_mesh(&self, index: i32) -> bool {
        let old_mesh = self.mesh();

        let mesh_count = self.mesh_count();
        if index >= 0 && index < mesh_count {
            let mesh = self.get_mesh(index);
            *self.mesh.borrow_mut() = Some(mesh);
            self.mesh_changed.set(
                self.mesh_changed.get()
                    || !same_mesh(old_mesh.as_ref(), self.mesh.borrow().as_ref()),
            );
        } else {
            *self.mesh.borrow_mut() = None;
        }

        !same_mesh(old_mesh.as_ref(), self.mesh.borrow().as_ref())
    }

    pub(crate) fn deform(&self) {
        self.pose_changed.set(true);
    }

    pub(crate) fn render(&self, camera: &dyn IRenderCamera) {
        let Some(mesh) = self.mesh() else {
            return;
        };

        let all =
            self.mesh_changed.get() || *self.vertex_buffer.borrow() == PipelineVertexBuffer::none();
        if self.pose_changed.get() || all {
            if !mesh.fill_vertices(&self.skeleton(), self, all) {
                return;
            }

            if *self.vertex_buffer.borrow() == PipelineVertexBuffer::none() {
                return;
            }
        }

        if self.mesh_changed.get() || *self.index_buffer.borrow() == PipelineIndexBuffer::none() {
            if !mesh.fill_indices(self) {
                return;
            }

            if *self.index_buffer.borrow() == PipelineIndexBuffer::none() {
                return;
            }
        }

        mesh.render(camera, self);

        self.mesh_changed.set(false);
        self.pose_changed.set(false);
    }
}
