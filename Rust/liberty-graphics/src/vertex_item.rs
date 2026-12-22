use std::rc::Rc;

use bytemuck::Pod;

#[derive(Clone, Debug)]
pub struct VertexData {
    bytes: Rc<[u8]>,
    offset: usize,
}

impl Default for VertexData {
    fn default() -> Self {
        Self {
            bytes: Rc::from(Vec::new()),
            offset: 0,
        }
    }
}

impl VertexData {
    pub fn new(bytes: Rc<[u8]>, offset: usize) -> Self {
        Self { bytes, offset }
    }

    pub fn span(&self) -> &[u8] {
        &self.bytes[self.offset..]
    }

    pub fn is_empty(&self) -> bool {
        self.span().is_empty()
    }

    pub fn slice(&self, offset: usize) -> VertexData {
        VertexData {
            bytes: self.bytes.clone(),
            offset: self.offset + offset,
        }
    }
}

#[derive(Clone, Debug, Default)]
pub struct VertexItem {
    pub data: VertexData,
    pub size: i32,
    pub stride: i32,
    pub indices: Rc<[u32]>,
    pub count: i32,
}

impl VertexItem {
    pub fn new(data: VertexData, size: i32, stride: i32, indices: Rc<[u32]>, count: i32) -> Self {
        Self {
            data,
            size,
            stride,
            indices,
            count,
        }
    }

    pub fn bytes<T: Pod>(items: &[T], byte_offset: i32) -> VertexData {
        VertexData::new(
            Rc::from(bytemuck::cast_slice::<T, u8>(items)),
            byte_offset as usize,
        )
    }

    pub(crate) fn bytes_of(&self, vertex: i32, indexed: bool, stride: i32, size: i32) -> &[u8] {
        let element = if indexed {
            self.indices[vertex as usize] as i32
        } else {
            vertex
        };
        let start = (element * stride) as usize;
        &self.data.span()[start..start + size as usize]
    }
}
