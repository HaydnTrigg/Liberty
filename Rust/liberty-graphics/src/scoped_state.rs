use crate::{RenderPipelineRef, RenderStates};

pub struct ScopedState<T: Copy> {
    pipeline: RenderPipelineRef,
    access: fn(&mut RenderStates) -> &mut T,
    saved: T,
}

impl<T: Copy> ScopedState<T> {
    pub fn new(
        pipeline: &RenderPipelineRef,
        access: fn(&mut RenderStates) -> &mut T,
        value: T,
    ) -> Self {
        let saved = {
            let mut borrowed = pipeline.borrow_mut();
            let state = access(borrowed.states());
            let saved = *state;
            *state = value;
            saved
        };
        Self {
            pipeline: pipeline.clone(),
            access,
            saved,
        }
    }
}

impl<T: Copy> Drop for ScopedState<T> {
    fn drop(&mut self) {
        let mut borrowed = self.pipeline.borrow_mut();
        *(self.access)(borrowed.states()) = self.saved;
    }
}
