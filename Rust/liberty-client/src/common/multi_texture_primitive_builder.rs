use crate::common::MultiTextureVertex;
use crate::common::PrimitiveBuilder;
use crate::common::PrimitiveBuilderBase;
use liberty_graphics::RenderPipelineRef;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MultiTexturePrimitiveBuilder {
    pub this: Weak<Self>,
    pub base: PrimitiveBuilderBase<MultiTextureVertex>,
    pub last_second_u: Cell<f32>,
    pub last_second_v: Cell<f32>,
}

impl MultiTexturePrimitiveBuilder {
    pub fn new(pipeline: Option<&RenderPipelineRef>, block_size: u32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PrimitiveBuilderBase::new(pipeline.cloned(), block_size),
            last_second_u: Cell::new(0.0),
            last_second_v: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn multi_tex_coord2f(&self, second_u: f32, second_v: f32) {
        self.last_second_u.set(second_u);
        self.last_second_v.set(second_v);
    }
    pub fn vertex3f_f32_f32_f32(&self, x: f32, y: f32, z: f32) {
        let index = self.next_vertex() as usize;
        let base = &self.base;
        {
            let mut vertices = self.required_vertex_buffer();
            let vertex = &mut vertices[index];
            vertex.r = base.last_r.get();
            vertex.g = base.last_g.get();
            vertex.b = base.last_b.get();
            vertex.a = base.last_a.get();
            vertex.u = base.last_u.get();
            vertex.v = base.last_v.get();
            vertex.second_u = self.last_second_u.get();
            vertex.second_v = self.last_second_v.get();
            vertex.position.x = x;
            vertex.position.y = y;
            vertex.position.z = z;
        }
        base.current_vertex.set(base.current_vertex.get() + 1);
        self.verify_buffer();
    }
}

impl PrimitiveBuilder<MultiTextureVertex> for MultiTexturePrimitiveBuilder {
    fn primitive_builder_base(&self) -> &PrimitiveBuilderBase<MultiTextureVertex> {
        &self.base
    }
    fn primitive_builder_rc(&self) -> Rc<dyn PrimitiveBuilder<MultiTextureVertex>> {
        self.rc()
    }
}
