use std::rc::Rc;
use std::sync::LazyLock;

use liberty_graphics::{VertexBufferDescription, VertexItem};
use liberty_platform::VertexFormat;

use crate::materials::IndexMemory;
use glam::{Vec2, Vec3};

static CORNERS: LazyLock<[Vec3; 4]> = LazyLock::new(SphereMeshPatch::make_corners);

pub(crate) struct SphereMeshPatch {
    vertex_count: i32,
    vertices: VertexBufferDescription,
    indices: IndexMemory,
}

impl SphereMeshPatch {
    pub fn new() -> SphereMeshPatch {
        let mut vertices = VertexBufferDescription::default();
        vertices.format = VertexFormat::Xyz | VertexFormat::Normal | VertexFormat::Texture1;
        SphereMeshPatch {
            vertex_count: 0,
            vertices,
            indices: IndexMemory::default(),
        }
    }

    pub fn vertices(&self) -> &VertexBufferDescription {
        &self.vertices
    }

    pub fn indices(&self) -> &IndexMemory {
        &self.indices
    }

    pub fn tessellate(&mut self, radius: f32, level: i32) {
        let segments = 1i32 << (level / 2);
        let points = segments + 1;
        let count = points * points
            + if (level % 2) != 0 {
                segments * segments
            } else {
                0
            };
        let mut positions = vec![Vec3::default(); count as usize];
        let mut normals = vec![Vec3::default(); count as usize];
        let mut coordinates = vec![Vec2::ZERO; count as usize];
        self.vertex_count = 0;
        let mut indices = vec![0u16; (6i32 << level) as usize];
        let mut index = 0usize;
        let step = 1.0f32 / segments as f32;
        let mut v = 0.0f32;

        if (level % 2) != 0 {
            let half_step = step * 0.5;
            let rows = 2 * points - 1;
            for row in 0..rows {
                let (left, right) = Self::row_ends(v);
                let (left, right) = (left.normalize(), right.normalize());
                let middle_row = (row % 2) != 0;
                let mut u = if middle_row { half_step } else { 0.0 };
                let mut column = if middle_row { segments } else { points };
                while column > 0 {
                    self.add_vertex(
                        left,
                        right,
                        u,
                        v,
                        radius,
                        &mut positions,
                        &mut normals,
                        &mut coordinates,
                    );
                    u = Self::step(u, step);
                    column -= 1;
                }
                v = Self::step(v, half_step);
            }

            for row in 0..segments {
                let top = row * rows;
                for column in 0..segments {
                    let top_left = (top + column) as u16;
                    let top_right = (top + column + 1) as u16;
                    let middle = (top + points + column) as u16;
                    let bottom_left = (top + rows + column) as u16;
                    let bottom_right = (top + rows + column + 1) as u16;
                    Self::add_triangle(&mut indices, &mut index, top_left, top_right, middle);
                    Self::add_triangle(&mut indices, &mut index, top_right, bottom_right, middle);
                    Self::add_triangle(&mut indices, &mut index, bottom_right, bottom_left, middle);
                    Self::add_triangle(&mut indices, &mut index, bottom_left, top_left, middle);
                }
            }
        } else {
            for _row in 0..points {
                let (left, right) = Self::row_ends(v);
                let (left, right) = (left.normalize(), right.normalize());
                let mut u = 0.0f32;
                for _column in 0..points {
                    self.add_vertex(
                        left,
                        right,
                        u,
                        v,
                        radius,
                        &mut positions,
                        &mut normals,
                        &mut coordinates,
                    );
                    u = Self::step(u, step);
                }
                v = Self::step(v, step);
            }

            for row in 0..segments {
                let top = row * points;
                for column in 0..segments {
                    let top_left = (top + column) as u16;
                    let top_right = (top + column + 1) as u16;
                    let bottom_left = (top + points + column) as u16;
                    let bottom_right = (top + points + column + 1) as u16;
                    if ((row + column) % 2) != 0 {
                        Self::add_triangle(
                            &mut indices,
                            &mut index,
                            top_left,
                            top_right,
                            bottom_left,
                        );
                        Self::add_triangle(
                            &mut indices,
                            &mut index,
                            top_right,
                            bottom_right,
                            bottom_left,
                        );
                    } else {
                        Self::add_triangle(
                            &mut indices,
                            &mut index,
                            top_left,
                            bottom_right,
                            bottom_left,
                        );
                        Self::add_triangle(
                            &mut indices,
                            &mut index,
                            top_left,
                            top_right,
                            bottom_right,
                        );
                    }
                }
            }
        }

        self.indices = IndexMemory::new(Rc::from(indices));
        let vertex_count = self.vertex_count;
        self.vertices.vertex_count = vertex_count;
        self.vertices.positions = VertexItem::new(
            VertexItem::bytes(&positions, 0),
            12,
            12,
            Rc::from(Vec::new()),
            vertex_count,
        );
        self.vertices.normals = VertexItem::new(
            VertexItem::bytes(&normals, 0),
            12,
            12,
            Rc::from(Vec::new()),
            vertex_count,
        );
        self.vertices.map_coordinates_mut()[0] = VertexItem::new(
            VertexItem::bytes(&coordinates, 0),
            8,
            8,
            Rc::from(Vec::new()),
            vertex_count,
        );
    }

    #[allow(clippy::too_many_arguments)]
    fn add_vertex(
        &mut self,
        left: Vec3,
        right: Vec3,
        u: f32,
        v: f32,
        radius: f32,
        positions: &mut [Vec3],
        normals: &mut [Vec3],
        coordinates: &mut [Vec2],
    ) {
        let normal = left.lerp(right, u).normalize();
        let at = self.vertex_count as usize;
        positions[at] = normal * radius;
        normals[at] = normal;
        coordinates[at] = Vec2::new(u, v);
        self.vertex_count += 1;
    }

    fn add_triangle(
        indices: &mut [u16],
        index: &mut usize,
        corner0: u16,
        corner1: u16,
        corner2: u16,
    ) {
        indices[*index] = corner0;
        *index += 1;
        indices[*index] = corner1;
        *index += 1;
        indices[*index] = corner2;
        *index += 1;
    }

    fn row_ends(v: f32) -> (Vec3, Vec3) {
        let corners = &*CORNERS;
        (
            corners[0].lerp(corners[2], v),
            corners[1].lerp(corners[3], v),
        )
    }

    fn step(coordinate: f32, step: f32) -> f32 {
        let coordinate = coordinate + step;
        if coordinate > 1.0 { 1.0 } else { coordinate }
    }

    fn make_corners() -> [Vec3; 4] {
        let corner = 1.0 / 3.0f32.sqrt();
        [
            Vec3::new(-corner, -corner, corner),
            Vec3::new(corner, -corner, corner),
            Vec3::new(-corner, corner, corner),
            Vec3::new(corner, corner, corner),
        ]
    }
}
