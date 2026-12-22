use super::MotionNodeRef;

const MAXIMUM_ENTRIES: usize = 256;

pub(crate) struct MotionStack {
    list: Vec<MotionNodeRef>,
}

impl MotionStack {
    pub(crate) fn new() -> MotionStack {
        MotionStack {
            list: Vec::with_capacity(MAXIMUM_ENTRIES),
        }
    }

    pub(crate) fn is_empty(&self) -> bool {
        self.list.is_empty()
    }

    pub(crate) fn push(&mut self, node: MotionNodeRef) {
        if self.list.len() < MAXIMUM_ENTRIES {
            self.list.push(node);
        }
    }

    pub(crate) fn pop(&mut self) -> Option<MotionNodeRef> {
        self.list.pop()
    }

    pub(crate) fn clear(&mut self) {
        self.list.clear();
    }

    pub(crate) fn evaluate(&mut self, destination: &mut [f32]) {
        if let Some(node) = self.pop() {
            node.evaluate(destination, self);
        }
    }
}
