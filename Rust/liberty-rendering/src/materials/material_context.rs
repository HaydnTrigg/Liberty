use std::any::Any;
use std::rc::Rc;

use liberty_engine::mathematics::Transform;
use liberty_engine::scene::EngineInstanceRef;
use liberty_graphics::VertexBufferDescription;

use crate::materials::{MaterialIndexBuffer, MaterialRef, MaterialVertexBuffer};

#[derive(Clone, Debug)]
pub struct IndexMemory {
    data: Rc<[u16]>,
    start: usize,
    length: usize,
}

impl IndexMemory {
    pub fn new(data: Rc<[u16]>) -> IndexMemory {
        let length = data.len();
        IndexMemory {
            data,
            start: 0,
            length,
        }
    }

    pub fn from_slice(indices: &[u16]) -> IndexMemory {
        IndexMemory::new(Rc::from(indices))
    }

    pub fn span(&self) -> &[u16] {
        &self.data[self.start..self.start + self.length]
    }

    pub fn len(&self) -> usize {
        self.length
    }

    pub fn is_empty(&self) -> bool {
        self.length == 0
    }

    pub fn slice(&self, start: usize, length: usize) -> IndexMemory {
        if start > self.length || length > self.length - start {
            panic!("Specified argument was out of the range of valid values.");
        }
        IndexMemory {
            data: self.data.clone(),
            start: self.start + start,
            length,
        }
    }

    pub fn slice_from(&self, start: usize) -> IndexMemory {
        if start > self.length {
            panic!("Specified argument was out of the range of valid values.");
        }
        self.slice(start, self.length - start)
    }
}

impl Default for IndexMemory {
    fn default() -> Self {
        IndexMemory {
            data: Rc::from(Vec::new()),
            start: 0,
            length: 0,
        }
    }
}

#[derive(Clone)]
pub struct MaterialContext {
    pub instance: Option<EngineInstanceRef>,
    pub object_to_world: Transform,
    pub world_to_view: Transform,
    pub vertices: Option<VertexBufferDescription>,
    pub indices: IndexMemory,
    pub vertex_buffer: Option<MaterialVertexBuffer>,
    pub index_buffer: Option<MaterialIndexBuffer>,
    pub material: Option<MaterialRef>,
    pub component_context: Option<Rc<dyn Any>>,
}

impl MaterialContext {
    pub fn new() -> MaterialContext {
        MaterialContext {
            instance: None,
            object_to_world: Transform::identity(),
            world_to_view: Transform::identity(),
            vertices: None,
            indices: IndexMemory::default(),
            vertex_buffer: None,
            index_buffer: None,
            material: None,
            component_context: None,
        }
    }

    pub fn required_vertices(&self) -> &VertexBufferDescription {
        self.vertices
            .as_ref()
            .unwrap_or_else(|| panic!("The draw has no vertices."))
    }

    pub fn required_material(&self) -> &MaterialRef {
        self.material
            .as_ref()
            .unwrap_or_else(|| panic!("The face group has no material."))
    }
}

impl Default for MaterialContext {
    fn default() -> Self {
        MaterialContext::new()
    }
}
