use crate::content::ContentModule;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsPlayerHailEvent;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::messages::HailMessage;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsHandlerList {
    pub this: Weak<Self>,
    pub handlers: RefCell<Vec<Option<Rc<dyn GcsHandler>>>>,
}

impl GcsHandlerList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            handlers: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(&self, kind: GcsHandlerKind) {
        let handler = GcsHandlers::get_handler(kind);
        self.handlers.borrow_mut().push(handler);
    }
    pub fn receive(&self, message: &Rc<dyn ControllerMessage>) {
        let Ok(hail) = (message.clone() as Rc<dyn Any>).downcast::<HailMessage>() else {
            let handlers = self.handlers.borrow().clone();
            for handler in handlers {
                handler
                    .expect("No comm handler has this kind.")
                    .handle(message);
            }
            return;
        };

        let system = SystemInfo::require(hail.system.get());
        let player = ContentPlayer::find_by_ship(hail.ship.get());
        let npc = system.find_npc_ship(hail.target.get());
        if let (Some(player), Some(npc)) = (player, npc) {
            let event = GcsPlayerHailEvent::new(&system, player, npc);
            ContentModule::current()
                .gcs_manager
                .handle(&(event as Rc<dyn GcsEvent>));
        }
    }
}
