use crate::common::PipelineVertex;
use liberty_engine::mathematics::Vector;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::FloatConversion;
use liberty_platform::PrimitiveType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VertexBatch {
    pub this: Weak<Self>,
    vertices: RefCell<Vec<PipelineVertex>>,
    pub pipeline: RefCell<Option<RenderPipelineRef>>,
    pub vertex_count: Cell<i32>,
    pub texture_u: Cell<f32>,
    pub texture_v: Cell<f32>,
    pub color: Cell<u32>,
}

impl VertexBatch {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            vertices: RefCell::new(Default::default()),
            pipeline: RefCell::new(Default::default()),
            vertex_count: Cell::new(Default::default()),
            texture_u: Cell::new(Default::default()),
            texture_v: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    #[cfg(feature = "testing")]
    pub fn written_vertices(&self) -> Vec<PipelineVertex> {
        self.vertices.borrow()[..self.vertex_count.get() as usize].to_vec()
    }
    pub fn reset(&self) {
        self.vertex_count.set(0);
        self.color.set(0xFFFFFFFF);
        self.texture_u.set(0.0);
        self.texture_v.set(0.0);
    }
    pub fn begin(&self, vertex_count: i32) -> bool {
        self.reset();
        if vertex_count == 0 {
            return false;
        }
        let mut vertices = self.vertices.borrow_mut();
        if (vertices.len() as i32) < vertex_count {
            *vertices = vec![PipelineVertex::default(); vertex_count as usize];
        }
        true
    }
    pub fn end(&self) {
        if self.vertex_count.get() != 0 {
            let pipeline = self
                .pipeline
                .borrow()
                .clone()
                .expect("There is no RenderPipeline where one is needed.");
            pipeline.borrow_mut().draw::<PipelineVertex>(
                PrimitiveType::TriangleList,
                PipelineVertex::FORMAT,
                &self.vertices.borrow(),
                self.vertex_count.get() as u32,
            );
        }
    }
    pub fn set_texture_coordinates(&self, texture_u: f32, texture_v: f32) {
        self.texture_u.set(texture_u);
        self.texture_v.set(texture_v);
    }
    pub fn set_color(&self, r: f32, g: f32, b: f32, a: f32) {
        self.color.set(Self::pack_argb(r, g, b, a));
    }
    pub fn vertex(&self, x: f32, y: f32, z: f32) {
        let index = self.vertex_count.get();
        self.vertex_count.set(index + 1);
        self.vertices.borrow_mut()[index as usize] = PipelineVertex::new(
            Vector::new(x, y, z),
            self.color.get(),
            self.texture_u.get(),
            self.texture_v.get(),
        );
    }
    pub fn pack_argb(r: f32, g: f32, b: f32, a: f32) -> u32 {
        let component = |value: f32| FloatConversion::float_to_int(value * 255.0) & 0xff;
        ((component(a) << 24) | (component(r) << 16) | (component(g) << 8) | component(b)) as u32
    }
}
