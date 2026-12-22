use crate::common::CacheString;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DamageGroupAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub group_name: RefCell<CacheString>,
    pub hitpoints: Cell<i32>,
    pub relative: Cell<bool>,
}

impl DamageGroupAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            group_name: RefCell::new(CacheString::new()),
            hitpoints: Cell::new(0),
            relative: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_damage_group_action(&self, other: &Rc<DamageGroupAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        *self.group_name.borrow_mut() = other.group_name.borrow().clone();
        self.hitpoints.set(other.hitpoints.get());
        self.relative.set(other.relative.get());
    }
}

impl FuseAction for DamageGroupAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = DamageGroupAction::new();
        action.copy_archetype_properties_damage_group_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }

            if ini.is_value("group_name") {
                *self.group_name.borrow_mut() = CacheString::new_text(Some(&ini.value()));
            } else if ini.is_value("damage_type") {
                self.relative
                    .set(ServerFuseActionBase::is_relative(Some(&ini.value()), false));
            } else if ini.is_value("hitpoints") {
                self.hitpoints.set(ini.get_int(0));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let damage =
                ServerFuseActionBase::fuse_damage(object_id, self.get_inflictor_player(object_id));
            let group_name = self.group_name.borrow().value();
            self.required_owner().damage_group(
                Some(&group_name),
                self.hitpoints.get() as f32,
                self.relative.get(),
                &damage,
            );
            self.required_owner().apply_damage_list(&damage);
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for DamageGroupAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
