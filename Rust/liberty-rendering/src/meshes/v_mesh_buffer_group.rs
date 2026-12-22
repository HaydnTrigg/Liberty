use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_graphics::{PipelineIndexBuffer, PipelineVertexBuffer, RenderPipelineRef};
use liberty_platform::VertexFormat;

use crate::materials::{MaterialIndexBuffer, MaterialVertexBuffer};
use crate::meshes::VMeshEntry;

pub(crate) struct VMeshBufferGroup {
    pipeline: RenderPipelineRef,
    meshes: RefCell<Vec<Rc<VMeshEntry>>>,
    vertex_count: Cell<u32>,
    index_count: Cell<u32>,
    vertex_format: Cell<VertexFormat>,
    vertex_buffer: RefCell<PipelineVertexBuffer>,
    index_buffer: RefCell<PipelineIndexBuffer>,
}

impl VMeshBufferGroup {
    pub fn new(pipeline: &RenderPipelineRef) -> Rc<VMeshBufferGroup> {
        Rc::new(VMeshBufferGroup {
            pipeline: pipeline.clone(),
            meshes: RefCell::new(Vec::new()),
            vertex_count: Cell::new(0),
            index_count: Cell::new(0),
            vertex_format: Cell::new(VertexFormat::None),
            vertex_buffer: RefCell::new(PipelineVertexBuffer::none()),
            index_buffer: RefCell::new(PipelineIndexBuffer::none()),
        })
    }

    fn is(&self, group: &Option<Rc<VMeshBufferGroup>>) -> bool {
        group
            .as_ref()
            .is_some_and(|group| std::ptr::eq(Rc::as_ptr(group), self))
    }

    pub fn is_empty(&self) -> bool {
        self.meshes.borrow().is_empty()
    }

    pub fn add(self: &Rc<Self>, mesh: &Rc<VMeshEntry>) -> bool {
        if self.is(&mesh.group()) {
            return true;
        }
        let data = mesh.data();
        if self.vertex_format.get() == VertexFormat::None {
            self.vertex_format.set(data.vertex_format());
        }
        if self.vertex_format.get() != data.vertex_format() {
            return false;
        }
        self.vertex_count.set(
            self.vertex_count
                .get()
                .wrapping_add(data.vertex_count() as u32),
        );
        self.index_count.set(
            self.index_count
                .get()
                .wrapping_add(data.indices().len() as u32),
        );
        if let Some(group) = mesh.group() {
            group.remove(mesh);
        }
        mesh.set_group(Some(self.clone()));
        self.meshes.borrow_mut().push(mesh.clone());
        true
    }

    pub fn remove(&self, mesh: &Rc<VMeshEntry>) {
        if !self.is(&mesh.group()) {
            return;
        }
        self.vertex_count.set(
            self.vertex_count
                .get()
                .wrapping_sub(mesh.data().vertex_count() as u32),
        );
        self.index_count.set(
            self.index_count
                .get()
                .wrapping_sub(mesh.data().indices().len() as u32),
        );
        let removed = {
            let mut meshes = self.meshes.borrow_mut();
            meshes
                .iter()
                .position(|item| Rc::ptr_eq(item, mesh))
                .map(|position| meshes.remove(position))
        };
        if removed.is_none() {
            return;
        }
        mesh.set_group(None);
        if self.meshes.borrow().is_empty() {
            self.free_buffers();
        }
        drop(removed);
    }

    pub fn free_buffers(&self) {
        self.vertex_format.set(VertexFormat::None);
        self.destroy_vertex_buffer();
        self.destroy_index_buffer();
    }

    pub fn destroy_vertex_buffer(&self) {
        let buffer = std::mem::replace(
            &mut *self.vertex_buffer.borrow_mut(),
            PipelineVertexBuffer::none(),
        );
        buffer.dispose();
    }

    pub fn destroy_index_buffer(&self) {
        let buffer = std::mem::replace(
            &mut *self.index_buffer.borrow_mut(),
            PipelineIndexBuffer::none(),
        );
        buffer.dispose();
    }

    pub fn prepare_vertex_buffer(&self) -> bool {
        if *self.vertex_buffer.borrow() != PipelineVertexBuffer::none() {
            return true;
        }
        let vertex_format = self.vertex_format.get();
        let stride = vertex_format.size();
        let meshes = self.meshes.borrow().clone();
        let mut vertices = vec![0u8; (self.vertex_count.get() as i64 * stride as i64) as usize];
        let mut offset = 0;
        for mesh in meshes.iter() {
            let count = mesh.data().vertex_count();
            let at = (offset * stride) as usize;
            mesh.describe(0, count)
                .copy(&mut vertices[at..], vertex_format, 0, count);
            offset += count;
        }
        let buffer = self
            .pipeline
            .borrow_mut()
            .create_vertex_buffer::<u8>(vertex_format, &vertices);
        *self.vertex_buffer.borrow_mut() = buffer.clone();
        offset = 0;
        for mesh in meshes.iter() {
            mesh.set_vertex_buffer(MaterialVertexBuffer::new(buffer.clone(), offset as u32));
            offset += mesh.data().vertex_count();
        }
        buffer != PipelineVertexBuffer::none()
    }

    pub fn prepare_index_buffer(&self) -> bool {
        if *self.index_buffer.borrow() != PipelineIndexBuffer::none() {
            return true;
        }
        let meshes = self.meshes.borrow().clone();
        let mut indices = vec![0u16; self.index_count.get() as usize];
        let mut written = 0usize;
        for mesh in meshes.iter() {
            let data = mesh.data();
            if data.has_group_indices() {
                let mut source = 0usize;
                for group in data.groups() {
                    for _ in 0..group.index_count {
                        indices[written] = data.indices()[source].wrapping_add(group.start_vertex);
                        written += 1;
                        source += 1;
                    }
                }
            } else {
                let length = data.indices().len();
                indices[written..written + length].copy_from_slice(data.indices());
                written += length;
            }
        }
        let buffer = self.pipeline.borrow_mut().create_index_buffer(&indices);
        *self.index_buffer.borrow_mut() = buffer.clone();
        let mut base_index = 0u32;
        for mesh in meshes.iter() {
            mesh.set_index_buffer(MaterialIndexBuffer::new(buffer.clone(), base_index));
            base_index = base_index.wrapping_add(mesh.data().indices().len() as u32);
        }
        buffer != PipelineIndexBuffer::none()
    }
}
