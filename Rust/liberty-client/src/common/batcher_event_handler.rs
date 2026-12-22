use crate::bases::RoomObject;
use crate::bases::SupportObject;
use crate::common::RoomDraw;
use liberty_rendering::interop::RenderHost;
use liberty_rendering::materials::IBatchClient;
use liberty_rendering::materials::IMaterialBatcherCallback;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static BATCHER_EVENT_HANDLER_INSTANCE: Rc<BatcherEventHandler> = BatcherEventHandler::initial_instance();
}

#[derive(Default)]
pub struct BatcherEventHandler {
    pub this: Weak<Self>,
}

impl BatcherEventHandler {
    fn initial_instance() -> Rc<BatcherEventHandler> {
        Self::new()
    }
    pub fn instance() -> Rc<BatcherEventHandler> {
        BATCHER_EVENT_HANDLER_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self { this: this.clone() })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn enable() {
        if RenderHost::started() {
            RenderHost::batcher().set_sorting(true);
            RenderHost::batcher().set_callback(Some(Self::instance()));
        }
    }
    pub fn disable() {
        if RenderHost::started() {
            RenderHost::batcher().flush(true);
            RenderHost::batcher().set_callback(None);
            RenderHost::batcher().set_sorting(false);
        }
    }
    pub fn set_object(room: &Rc<RoomObject>, object: Option<&Rc<dyn SupportObject>>) {
        if RenderHost::started() {
            RenderHost::batcher().set_client(
                object.map(|object| RoomDraw::new(room, object) as Rc<dyn IBatchClient>),
            );
        }
    }
    pub fn clear_object() {
        if RenderHost::started() {
            RenderHost::batcher().set_client(None);
        }
    }
}

impl IMaterialBatcherCallback for BatcherEventHandler {
    fn begin_primitive(&self, client: Option<&Rc<dyn IBatchClient>>) {
        RenderHost::pipeline().borrow_mut().states().fog_enable = false;
        if let Some(client) = client {
            client.light();
        }
    }
}
