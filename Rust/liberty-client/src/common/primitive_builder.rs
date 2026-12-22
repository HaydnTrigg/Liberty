use crate::common::IPrimitiveVertex;
use crate::common::PrimitiveMode;
use bytemuck::Pod;
use liberty_engine::mathematics::Vector;
use liberty_graphics::RenderPipelineRef;
use liberty_platform::FloatConversion;
use liberty_platform::PrimitiveType;
use liberty_platform::VertexFormat;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::cell::RefMut;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PrimitiveBuilderBase<TVertex> {
    pub this: Weak<Self>,
    pub r#type: Cell<PrimitiveType>,
    pub vertex_buffer: RefCell<Option<Vec<TVertex>>>,
    pub current_vertex: Cell<u32>,
    pub fvf_vertex_flags: VertexFormat,
    pub index_buffer: RefCell<Option<Vec<u16>>>,
    pub current_index: Cell<u32>,
    pub render_pipeline: RefCell<Option<RenderPipelineRef>>,
    pub block_size: u32,
    pub vertex_capacity: Cell<u32>,
    pub index_capacity: Cell<u32>,
    pub insert_at_end: Cell<bool>,
    pub quad_mode: Cell<bool>,
    pub quad_vertex_count: Cell<u32>,
    pub last_r: Cell<u8>,
    pub last_g: Cell<u8>,
    pub last_b: Cell<u8>,
    pub last_a: Cell<u8>,
    pub last_u: Cell<f32>,
    pub last_v: Cell<f32>,
}

impl<TVertex: IPrimitiveVertex + Pod> PrimitiveBuilderBase<TVertex> {
    pub fn new(pipeline: Option<RenderPipelineRef>, block_size: u32) -> Self {
        Self {
            this: Weak::new(),
            r#type: Cell::new(PrimitiveType::PointList),
            vertex_buffer: RefCell::new(None),
            current_vertex: Cell::new(0),
            fvf_vertex_flags: TVertex::fvf_vertex_type_flags(),
            index_buffer: RefCell::new(None),
            current_index: Cell::new(0),
            render_pipeline: RefCell::new(pipeline),
            block_size,
            vertex_capacity: Cell::new(0),
            index_capacity: Cell::new(0),
            insert_at_end: Cell::new(false),
            quad_mode: Cell::new(false),
            quad_vertex_count: Cell::new(0),
            last_r: Cell::new(255),
            last_g: Cell::new(255),
            last_b: Cell::new(255),
            last_a: Cell::new(255),
            last_u: Cell::new(0.0),
            last_v: Cell::new(0.0),
        }
    }
    pub fn new_rc(pipeline: Option<RenderPipelineRef>, block_size: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(pipeline, block_size);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait PrimitiveBuilder<TVertex: IPrimitiveVertex + Pod>: Any {
    fn primitive_builder_base(&self) -> &PrimitiveBuilderBase<TVertex>;
    fn primitive_builder_rc(&self) -> Rc<dyn PrimitiveBuilder<TVertex>>;
    fn delete(&self) {
        primitive_builder_delete(self)
    }
    fn set_pipeline(&self, pipeline: Option<RenderPipelineRef>) {
        let base = self.primitive_builder_base();
        if base.render_pipeline.borrow().is_some() {
            *base.render_pipeline.borrow_mut() = None;
        }
        if pipeline.is_some() {
            *base.render_pipeline.borrow_mut() = pipeline;
        }
    }
    fn verify_buffer(&self) {
        let base = self.primitive_builder_base();
        if base.current_vertex.get() >= base.vertex_capacity.get() {
            let capacity = base.vertex_capacity.get();
            let mut grown = vec![TVertex::zeroed(); (capacity + base.block_size) as usize];
            let mut buffer = base.vertex_buffer.borrow_mut();
            if let Some(vertices) = buffer.as_ref() {
                grown[..capacity as usize].copy_from_slice(&vertices[..capacity as usize]);
            }
            *buffer = Some(grown);
            base.vertex_capacity.set(capacity + base.block_size);
        }
    }
    fn verify_index_buffer(&self, count: u32) {
        let base = self.primitive_builder_base();
        if base.current_index.get() + count > base.index_capacity.get() {
            let capacity = base.index_capacity.get();
            let grow = base.block_size * 3;
            let mut grown = vec![0u16; (capacity + grow) as usize];
            let mut buffer = base.index_buffer.borrow_mut();
            if let Some(indices) = buffer.as_ref() {
                grown[..capacity as usize].copy_from_slice(&indices[..capacity as usize]);
            }
            *buffer = Some(grown);
            base.index_capacity.set(capacity + grow);
        }
    }
    fn reset(&self) {
        let base = self.primitive_builder_base();
        base.current_vertex.set(0);
        base.quad_vertex_count.set(0);
        base.quad_mode.set(false);
        base.insert_at_end.set(false);
        base.current_index.set(0);
        self.verify_buffer();
        self.verify_index_buffer(1);
    }
    fn begin(&self, mode: PrimitiveMode) {
        self.reset();
        let base = self.primitive_builder_base();
        match mode {
            PrimitiveMode::Points => base.r#type.set(PrimitiveType::PointList),
            PrimitiveMode::Lines => base.r#type.set(PrimitiveType::LineList),
            PrimitiveMode::LineLoop => {
                base.r#type.set(PrimitiveType::LineStrip);
                base.insert_at_end.set(true);
            }
            PrimitiveMode::LineStrip => base.r#type.set(PrimitiveType::LineStrip),
            PrimitiveMode::Triangles => base.r#type.set(PrimitiveType::TriangleList),
            PrimitiveMode::TriangleStrip => base.r#type.set(PrimitiveType::TriangleStrip),
            PrimitiveMode::Polygon | PrimitiveMode::TriangleFan => {
                base.r#type.set(PrimitiveType::TriangleFan)
            }
            PrimitiveMode::QuadStrip | PrimitiveMode::Quads => {
                base.r#type.set(PrimitiveType::TriangleList);
                base.quad_mode.set(true);
            }
        }
    }
    fn color4f(&self, r: f32, g: f32, b: f32, a: f32) {
        let base = self.primitive_builder_base();
        base.last_r
            .set(FloatConversion::double_to_int(f64::from(r) * 255.0) as u8);
        base.last_g
            .set(FloatConversion::double_to_int(f64::from(g) * 255.0) as u8);
        base.last_b
            .set(FloatConversion::double_to_int(f64::from(b) * 255.0) as u8);
        base.last_a
            .set(FloatConversion::double_to_int(f64::from(a) * 255.0) as u8);
    }
    fn color3f(&self, r: f32, g: f32, b: f32) {
        let base = self.primitive_builder_base();
        base.last_r
            .set(FloatConversion::double_to_int(f64::from(r) * 255.0) as u8);
        base.last_g
            .set(FloatConversion::double_to_int(f64::from(g) * 255.0) as u8);
        base.last_b
            .set(FloatConversion::double_to_int(f64::from(b) * 255.0) as u8);
        base.last_a.set(255);
    }
    fn color4ub(&self, r: u8, g: u8, b: u8, a: u8) {
        let base = self.primitive_builder_base();
        base.last_r.set(r);
        base.last_g.set(g);
        base.last_b.set(b);
        base.last_a.set(a);
    }
    fn tex_coord2f(&self, u: f32, v: f32) {
        let base = self.primitive_builder_base();
        base.last_u.set(u);
        base.last_v.set(v);
    }
    fn required_vertex_buffer(&self) -> RefMut<'_, Vec<TVertex>> {
        RefMut::map(
            self.primitive_builder_base().vertex_buffer.borrow_mut(),
            |buffer| {
                buffer
                    .as_mut()
                    .unwrap_or_else(|| panic!("The builder has no vertex buffer."))
            },
        )
    }
    fn required_index_buffer(&self) -> RefMut<'_, Vec<u16>> {
        RefMut::map(
            self.primitive_builder_base().index_buffer.borrow_mut(),
            |buffer| {
                buffer
                    .as_mut()
                    .unwrap_or_else(|| panic!("The builder has no index buffer."))
            },
        )
    }
    fn next_vertex(&self) -> u32 {
        let base = self.primitive_builder_base();
        if base.quad_mode.get() {
            if (base.quad_vertex_count.get() & 3) == 3 {
                base.current_vertex.set(base.current_vertex.get() + 2);
                self.verify_buffer();
                let current = base.current_vertex.get() as usize;
                let mut vertices = self.required_vertex_buffer();
                vertices[current - 2] = vertices[current - 5];
                vertices[current - 1] = vertices[current - 3];
            }
            base.quad_vertex_count.set(base.quad_vertex_count.get() + 1);
        }
        base.current_vertex.get()
    }
    fn vertex3f(&self, x: f32, y: f32, z: f32) -> u16 {
        let index = self.next_vertex() as usize;
        let base = self.primitive_builder_base();
        {
            let mut vertices = self.required_vertex_buffer();
            let vertex = &mut vertices[index];
            vertex.set_r(base.last_r.get());
            vertex.set_g(base.last_g.get());
            vertex.set_b(base.last_b.get());
            vertex.set_a(base.last_a.get());
            vertex.set_u(base.last_u.get());
            vertex.set_v(base.last_v.get());
            vertex.set_position(Vector::new(x, y, z));
        }
        base.current_vertex.set(base.current_vertex.get() + 1);
        self.verify_buffer();
        (base.current_vertex.get() - 1) as u16
    }
    fn vertex2f(&self, x: f32, y: f32) {
        self.vertex3f(x, y, 0.0);
    }
    fn index_triangle(&self, first: u32, second: u32, third: u32) {
        self.verify_index_buffer(3);
        let base = self.primitive_builder_base();
        let mut indices = self.required_index_buffer();
        for index in [first, second, third] {
            let current = base.current_index.get();
            base.current_index.set(current + 1);
            indices[current as usize] = index as u16;
        }
    }
    fn index_quad(&self, first: u32, second: u32, third: u32, fourth: u32) {
        self.verify_index_buffer(6);
        let base = self.primitive_builder_base();
        let mut indices = self.required_index_buffer();
        for index in [first, second, third, first, third, fourth] {
            let current = base.current_index.get();
            base.current_index.set(current + 1);
            indices[current as usize] = index as u16;
        }
    }
    fn end_indexed(&self) {
        let base = self.primitive_builder_base();
        let Some(pipeline) = base.render_pipeline.borrow().clone() else {
            return;
        };
        let vertices = base.vertex_buffer.borrow();
        let indices = base.index_buffer.borrow();
        pipeline.borrow_mut().draw_indexed::<TVertex>(
            PrimitiveType::TriangleList,
            base.fvf_vertex_flags,
            vertices.as_deref().unwrap_or(&[]),
            base.current_vertex.get(),
            indices.as_deref().unwrap_or(&[]),
            base.current_index.get(),
        );
    }
    fn end(&self) {
        let base = self.primitive_builder_base();
        if base.current_vertex.get() == 0 {
            return;
        }
        if base.insert_at_end.get() {
            let current = base.current_vertex.get() as usize;
            let mut vertices = self.required_vertex_buffer();
            vertices[current] = vertices[0];
            drop(vertices);
            base.current_vertex.set(base.current_vertex.get() + 1);
        }
        let Some(pipeline) = base.render_pipeline.borrow().clone() else {
            return;
        };
        let vertices = base.vertex_buffer.borrow();
        pipeline.borrow_mut().draw::<TVertex>(
            base.r#type.get(),
            base.fvf_vertex_flags,
            vertices.as_deref().unwrap_or(&[]),
            base.current_vertex.get(),
        );
    }
}

pub fn primitive_builder_delete<
    This: PrimitiveBuilder<TVertex> + ?Sized,
    TVertex: IPrimitiveVertex + Pod,
>(
    this: &This,
) {
    let base = this.primitive_builder_base();
    if base.render_pipeline.borrow().is_some() {
        *base.render_pipeline.borrow_mut() = None;
    }
    *base.vertex_buffer.borrow_mut() = None;
    *base.index_buffer.borrow_mut() = None;
}

impl<TVertex: IPrimitiveVertex + Pod> PrimitiveBuilder<TVertex> for PrimitiveBuilderBase<TVertex> {
    fn primitive_builder_base(&self) -> &PrimitiveBuilderBase<TVertex> {
        self
    }
    fn primitive_builder_rc(&self) -> Rc<dyn PrimitiveBuilder<TVertex>> {
        self.rc()
    }
}
