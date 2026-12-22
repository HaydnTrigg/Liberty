use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_trigger;
use crate::server::DestroyType;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DestroyRootAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
}

impl DestroyRootAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl FuseAction for DestroyRootAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = DestroyRootAction::new();
        action.copy_archetype_properties(&(self.rc() as Rc<dyn FuseAction>));
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            self.read_fuse_action_value(ini);
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            self.required_owner()
                .object_destroyed(DestroyType::Fuse, object_id);
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for DestroyRootAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
