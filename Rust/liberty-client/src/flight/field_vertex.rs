use crate::flight::FieldUv;
use bytemuck::Pod;
use bytemuck::Zeroable;
use liberty_engine::mathematics::Vector;
use liberty_graphics::VertexBufferDescription;
use liberty_platform::VertexFormat;

#[repr(C)]
#[derive(Clone, Copy, Default, Pod, Zeroable)]
pub struct FieldVertex {
    pub position: Vector,
    pub normal: Vector,
    pub diffuse: u32,
    pub uvs: FieldVertexUvArray,
}

impl FieldVertex {
    pub const FORMAT: VertexFormat = VertexFormat(594);
    pub fn describe(
        description: &mut VertexBufferDescription,
        vertices: &mut [FieldVertex],
        count: u16,
    ) {
        let stride = std::mem::size_of::<FieldVertex>() as i32;
        let count = count as i32;
        let bytes = |offset: i32| {
            if !vertices.is_empty() {
                liberty_graphics::VertexItem::bytes(vertices, offset)
            } else {
                Default::default()
            }
        };
        description.is_array_of_structures = true;
        description.positions =
            liberty_graphics::VertexItem::new(bytes(0), 12, stride, Default::default(), count);
        description.normals =
            liberty_graphics::VertexItem::new(bytes(12), 12, stride, Default::default(), count);
        description.colors = liberty_graphics::VertexItem::new(
            bytes(24),
            std::mem::size_of::<u32>() as i32,
            stride,
            Default::default(),
            count,
        );
        for texture_index in 0..2 {
            description.map_coordinates_mut()[texture_index] = liberty_graphics::VertexItem::new(
                bytes(28 + 8 * texture_index as i32),
                std::mem::size_of::<crate::flight::FieldUv>() as i32,
                stride,
                Default::default(),
                count,
            );
        }
        description.format = FieldVertex::FORMAT;
        description.vertex_count = count;
    }
}

pub type FieldVertexUvArray = [FieldUv; 2];
