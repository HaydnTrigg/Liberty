use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_engine::meshes::{MeshElement, VMeshData};
use liberty_graphics::{VertexBufferDescription, VertexData, VertexItem};

use crate::materials::{IndexMemory, MaterialIndexBuffer, MaterialRef, MaterialVertexBuffer};
use crate::meshes::VMeshLibrary;
use crate::meshes::v_mesh_buffer_group::VMeshBufferGroup;

pub struct VMeshEntry {
    library: Weak<VMeshLibrary>,
    references: Cell<i32>,
    name_crc: u32,
    data: VMeshData,
    bytes: Rc<[u8]>,
    indices: IndexMemory,
    materials: RefCell<Vec<Option<MaterialRef>>>,
    vertex_buffer: RefCell<MaterialVertexBuffer>,
    index_buffer: RefCell<MaterialIndexBuffer>,
    group: RefCell<Option<Rc<VMeshBufferGroup>>>,
}

impl VMeshEntry {
    pub(crate) fn new(library: Weak<VMeshLibrary>, name_crc: u32, data: VMeshData) -> VMeshEntry {
        let bytes: Rc<[u8]> = Rc::from(data.bytes());
        let indices = IndexMemory::from_slice(data.indices());
        let materials = vec![None; data.groups().len()];
        VMeshEntry {
            library,
            references: Cell::new(1),
            name_crc,
            data,
            bytes,
            indices,
            materials: RefCell::new(materials),
            vertex_buffer: RefCell::new(MaterialVertexBuffer::default()),
            index_buffer: RefCell::new(MaterialIndexBuffer::default()),
            group: RefCell::new(None),
        }
    }

    pub fn name_crc(&self) -> u32 {
        self.name_crc
    }

    pub fn data(&self) -> &VMeshData {
        &self.data
    }

    pub(crate) fn indices(&self) -> &IndexMemory {
        &self.indices
    }

    pub fn materials(&self) -> Vec<Option<MaterialRef>> {
        self.materials.borrow().clone()
    }

    pub(crate) fn set_material(&self, index: usize, material: Option<MaterialRef>) {
        self.materials.borrow_mut()[index] = material;
    }

    pub fn vertex_buffer(&self) -> MaterialVertexBuffer {
        self.vertex_buffer.borrow().clone()
    }

    pub(crate) fn set_vertex_buffer(&self, value: MaterialVertexBuffer) {
        *self.vertex_buffer.borrow_mut() = value;
    }

    pub fn index_buffer(&self) -> MaterialIndexBuffer {
        self.index_buffer.borrow().clone()
    }

    pub(crate) fn set_index_buffer(&self, value: MaterialIndexBuffer) {
        *self.index_buffer.borrow_mut() = value;
    }

    pub(crate) fn group(&self) -> Option<Rc<VMeshBufferGroup>> {
        self.group.borrow().clone()
    }

    pub(crate) fn set_group(&self, value: Option<Rc<VMeshBufferGroup>>) {
        let old = std::mem::replace(&mut *self.group.borrow_mut(), value);
        drop(old);
    }

    pub(crate) fn add_reference(&self) {
        self.references.set(self.references.get() + 1);
    }

    pub(crate) fn release(self: &Rc<Self>) {
        self.references.set(self.references.get() - 1);
        if self.references.get() <= 0 {
            if let Some(library) = self.library.upgrade() {
                library.forget(self.name_crc);
            }
            if let Some(group) = self.group() {
                group.remove(self);
            }
        }
    }

    pub fn describe(&self, start: i32, count: i32) -> VertexBufferDescription {
        let mut description = VertexBufferDescription::default();
        description.is_array_of_structures = true;
        description.format = self.data.vertex_format();
        description.vertex_count = count;
        description.positions = self.item(MeshElement::Points, start, count);
        description.normals = self.item(MeshElement::Normals, start, count);
        description.colors = self.item(MeshElement::Color0, start, count);
        description.map_coordinates_mut()[0] = self.item(MeshElement::Uv0, start, count);
        description.map_coordinates_mut()[1] = self.item(MeshElement::Uv1, start, count);
        description
    }

    fn item(&self, element: MeshElement, start: i32, count: i32) -> VertexItem {
        match self.data.get_element(element, start) {
            Some((offset, size, stride)) => VertexItem::new(
                VertexData::new(self.bytes.clone(), (offset as usize).min(self.bytes.len())),
                size,
                stride,
                Rc::from(Vec::new()),
                count,
            ),
            None => VertexItem::default(),
        }
    }
}
