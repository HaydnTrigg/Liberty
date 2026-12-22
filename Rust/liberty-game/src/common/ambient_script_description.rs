use crate::common::AmbientScriptType;
use crate::common::ClientId;
use crate::common::RoomId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AmbientScriptDescription {
    pub this: Weak<Self>,
    pub room: Cell<RoomId>,
    pub r#type: AmbientScriptType,
    pub name: RefCell<Option<String>>,
    pub client: Cell<ClientId>,
}

impl AmbientScriptDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            room: Cell::new(RoomId::default()),
            r#type: AmbientScriptType::Ambient,
            name: RefCell::new(None),
            client: Cell::new(ClientId::all()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
