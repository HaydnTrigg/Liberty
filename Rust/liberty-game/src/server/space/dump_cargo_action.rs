use crate::common::CacheString;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DumpCargoAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub origin_hardpoint: RefCell<CacheString>,
}

impl DumpCargoAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            origin_hardpoint: RefCell::new(CacheString::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_dump_cargo_action(&self, other: &Rc<DumpCargoAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        *self.origin_hardpoint.borrow_mut() = other.origin_hardpoint.borrow().clone();
    }
}

impl FuseAction for DumpCargoAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = DumpCargoAction::new();
        action.copy_archetype_properties_dump_cargo_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if !self.read_fuse_action_value(ini) && ini.is_value("origin_hardpoint") {
                *self.origin_hardpoint.borrow_mut() =
                    CacheString::new_text(Some(&ini.get_string(0)));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let damage =
                ServerFuseActionBase::fuse_damage(object_id, self.get_inflictor_player(object_id));
            let origin_hardpoint = self.origin_hardpoint.borrow().value();
            self.required_owner()
                .dump_cargo(Some(&origin_hardpoint), &damage);
            self.required_owner().apply_damage_list(&damage);
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for DumpCargoAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
