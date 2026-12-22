use liberty_graphics::CompareFunction;
use liberty_rendering::interop::RenderHost;

#[derive(Clone, Copy, Default)]
pub struct DepthStates {
    pub previous_function: CompareFunction,
    pub previous_write: bool,
}

impl DepthStates {
    pub fn new() -> Self {
        Self {
            previous_function: Default::default(),
            previous_write: Default::default(),
        }
    }
    pub fn new_depth_test(depth_test: bool) -> Self {
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        let states = pipeline.states();
        let result = Self {
            previous_function: states.z_function,
            previous_write: states.z_write_enable,
        };
        if depth_test {
            states.z_function = CompareFunction::LessEqual;
            states.z_write_enable = false;
        } else {
            states.z_function = CompareFunction::Always;
            states.z_write_enable = true;
        }
        result
    }
    pub fn destruct(&self) {
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().z_function = self.previous_function;
        pipeline.states().z_write_enable = self.previous_write;
    }
    pub fn dispose(&self) {
        self.destruct();
    }
}
