use bytemuck::Zeroable;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::{Log, PrimitiveType};

use super::FxVertex;

pub(crate) struct FxDrawBatch {
    pipeline: RenderPipelineRef,
    max_vertices: i32,
    max_indices: i32,
    vertices: Vec<FxVertex>,
    indices: Vec<u16>,
    primitive_type: PrimitiveType,
    vertex_count: u16,
    index_count: u16,
    locked: bool,
    vertex_limit: i32,
    index_limit: i32,
}

impl FxDrawBatch {
    pub fn new(pipeline: RenderPipelineRef, max_vertices: i32, max_indices: i32) -> FxDrawBatch {
        FxDrawBatch {
            pipeline,
            max_vertices,
            max_indices,
            vertices: Vec::new(),
            indices: Vec::new(),
            primitive_type: PrimitiveType::default(),
            vertex_count: 0,
            index_count: 0,
            locked: false,
            vertex_limit: 0,
            index_limit: 0,
        }
    }

    pub fn begin(&mut self, r#type: PrimitiveType, max_vertices: i32, max_indices: i32) -> bool {
        self.vertex_limit = max_vertices;
        self.index_limit = max_indices;
        if self.max_vertices < max_vertices {
            Log::error(&format!(
                "Max Vertices exceeded\n  ({}) vertices requested from DynamicVB of size {}\n",
                max_vertices, self.max_vertices
            ));
            return false;
        }
        if self.max_indices < max_indices {
            Log::error(&format!(
                "Max Indices exceeded\n  ({}) vertices requested from DynamicVB of size {}\n",
                max_indices, self.max_indices
            ));
            return false;
        }

        self.locked = true;
        self.primitive_type = r#type;
        self.index_count = 0;
        self.vertex_count = 0;
        if (self.vertices.len() as i64) < i64::from(max_vertices) {
            self.vertices = vec![FxVertex::zeroed(); max_vertices as usize];
        }
        if (self.indices.len() as i64) < i64::from(max_indices) {
            self.indices = vec![0; max_indices as usize];
        }
        true
    }

    pub fn add_vertex(&mut self, x: f32, y: f32, z: f32, color: u32, u: f32, v: f32) -> u16 {
        if i32::from(self.vertex_count) < self.vertex_limit {
            self.vertices[self.vertex_count as usize] = FxVertex {
                x,
                y,
                z,
                color,
                u,
                v,
            };
            let index = self.vertex_count;
            self.vertex_count = self.vertex_count.wrapping_add(1);
            return index;
        }
        self.vertex_count = self.vertex_limit.wrapping_add(1) as u16;
        self.vertex_limit as u16
    }

    pub fn add_triangle(&mut self, corner0: u16, corner1: u16, corner2: u16) {
        if i32::from(self.index_count) + 3 <= self.index_limit {
            let index = self.index_count as usize;
            self.indices[index] = corner0;
            self.indices[index + 1] = corner1;
            self.indices[index + 2] = corner2;
            self.index_count = self.index_count.wrapping_add(3);
        }
    }

    pub fn add_quad(&mut self, corner0: u16, corner1: u16, corner2: u16, corner3: u16) {
        if i32::from(self.index_count) + 6 <= self.index_limit {
            let index = self.index_count as usize;
            self.indices[index] = corner0;
            self.indices[index + 1] = corner1;
            self.indices[index + 2] = corner2;
            self.indices[index + 3] = corner2;
            self.indices[index + 4] = corner1;
            self.indices[index + 5] = corner3;
            self.index_count = self.index_count.wrapping_add(6);
        }
    }

    pub fn end(&mut self) -> i32 {
        if !self.locked {
            Log::error("FxDrawBatch.End called before Begin");
            return 0;
        }
        if self.vertex_limit < i32::from(self.vertex_count) {
            Log::error("MORE vertices submitted to vertex buffer, than requested at lock\n");
            self.index_count = 0;
        }
        if self.index_limit < i32::from(self.index_count) {
            Log::error("MORE indices submitted to vertex buffer, than requested at lock\n");
            self.index_count = 0;
        }
        self.locked = false;
        i32::from(self.index_count)
    }

    pub fn draw(&self) {
        if self.locked {
            Log::error("FxDrawBatch.End must be called before FxDrawBatch.Draw");
            return;
        }
        let vertex_count = i32::from(self.vertex_count).min(self.vertex_limit) as u32;
        self.pipeline.borrow_mut().draw_indexed::<FxVertex>(
            self.primitive_type,
            FxVertex::FORMAT,
            &self.vertices,
            vertex_count,
            &self.indices,
            u32::from(self.index_count),
        );
    }
}
