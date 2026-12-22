use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::common::fuse_action_untrigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct IgniteFuseAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub fuse: Cell<IdString>,
    pub fuse_start_time: Cell<f32>,
}

impl IgniteFuseAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            fuse: Cell::new(IdString::new()),
            fuse_start_time: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_ignite_fuse_action(&self, other: &Rc<IgniteFuseAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        self.fuse.set(other.fuse.get());
        self.fuse_start_time.set(other.fuse_start_time.get());
    }
}

impl FuseAction for IgniteFuseAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = IgniteFuseAction::new();
        action.copy_archetype_properties_ignite_fuse_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }

            if ini.is_value("fuse") {
                let mut fuse = self.fuse.get();
                fuse.id = NicknameId::create(Some(&ini.value()));
                self.fuse.set(fuse);
            } else if ini.is_value("fuse_t") {
                self.fuse_start_time.set(ini.get_float(0));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            self.required_owner().light_fuse(
                object_id,
                self.fuse.get(),
                sub_object,
                self.fuse_start_time.get(),
                -1.0,
            );
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
    fn untrigger(&self, sub_object: u16) {
        fuse_action_untrigger(self, sub_object);
        self.base.base.triggered.set(false);
        self.required_owner()
            .unlight_fuse(self.fuse.get(), sub_object, self.fuse_start_time.get());
    }
}

impl ServerFuseAction for IgniteFuseAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
