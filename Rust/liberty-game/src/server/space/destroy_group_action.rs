use crate::GameRandom;
use crate::common::CacheString;
use crate::common::CollisionGroupStatus;
use crate::common::CollisionGroupTraverser;
use crate::common::DamageEntrySubObjectFate;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DestroyGroupAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub group_name: RefCell<CacheString>,
    pub fate: Cell<DamageEntrySubObjectFate>,
}

impl DestroyGroupAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            group_name: RefCell::new(CacheString::new()),
            fate: Cell::new(DamageEntrySubObjectFate::Alive),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_destroy_group_action(&self, other: &Rc<DestroyGroupAction>) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        *self.group_name.borrow_mut() = other.group_name.borrow().clone();
        self.fate.set(other.fate.get());
    }
}

impl FuseAction for DestroyGroupAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = DestroyGroupAction::new();
        action.copy_archetype_properties_destroy_group_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if self.read_fuse_action_value(ini) {
                continue;
            }

            if ini.is_value("group_name") {
                *self.group_name.borrow_mut() = CacheString::new_text(Some(&ini.value()));
            } else if ini.is_value("fate") {
                let mut fate = self.fate.get();
                ServerFuseActionBase::read_fate(Some(&ini.value()), &mut fate, false);
                self.fate.set(fate);
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let random = ServerFuseActionBase::with_random_name(|name| name.borrow().value());
            let group_name = self.group_name.borrow().value();
            if eq_ignore_case(&group_name, &random) {
                let equipped_object = self.required_owner().common_equipped_object();
                let manager = equipped_object
                    .equipped_object_base()
                    .collision_group_manager
                    .clone();
                let living = manager.count_living();
                if living > 0 {
                    let pick = GameRandom::next(living);
                    let mut count = 0;
                    let traverser = CollisionGroupTraverser::new();
                    let mut group = manager.traverse(&traverser);
                    while let Some(current) = group {
                        if current.state.get() != CollisionGroupStatus::Dead
                            && current.state.get() != CollisionGroupStatus::Destroyed
                            && {
                                count += 1;
                                count == pick
                            }
                        {
                            *self.group_name.borrow_mut() = current.name();
                            break;
                        }
                        group = manager.traverse(&traverser);
                    }
                } else {
                    self.group_name.borrow_mut().clear();
                }
            }

            let group_name = self.group_name.borrow().value();
            if !group_name.is_empty() {
                let damage = ServerFuseActionBase::fuse_damage(
                    object_id,
                    self.get_inflictor_player(object_id),
                );
                self.required_owner()
                    .destroy_group(Some(&group_name), self.fate.get(), &damage);
                self.required_owner().apply_damage_list(&damage);
            }
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for DestroyGroupAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
