use crate::common::Fuse;
use crate::common::FuseAction;
use crate::common::FuseBase;
use crate::common::IdString;
use crate::server::space::DamageGroupAction;
use crate::server::space::DamageHardpointAttachmentAction;
use crate::server::space::DamageRootAction;
use crate::server::space::DestroyGroupAction;
use crate::server::space::DestroyHardpointAttachmentAction;
use crate::server::space::DestroyRootAction;
use crate::server::space::DumpCargoAction;
use crate::server::space::IgniteFuseAction;
use crate::server::space::ImpulseAction;
use crate::server::space::MakeInvincibleAction;
use crate::server::space::ServerEquippedObject;
use crate::server::space::ServerFuseAction;
use crate::server::space::TumbleAction;
use crate::server::space::as_server_fuse_action;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ServerFuse {
    pub this: Weak<Self>,
    pub base: FuseBase,
    pub destroy_root: Cell<bool>,
}

impl ServerFuse {
    pub fn new_id_string_f32(name: IdString, lifetime: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FuseBase::new_name_lifetime(name, lifetime),
            destroy_root: Cell::new(false),
        })
    }
    pub fn new() -> Rc<Self> {
        Self::new_id_string_f32(IdString::new_name(Some("")), -1.0)
    }
    pub fn new_server_fuse(other: &Rc<ServerFuse>) -> Rc<Self> {
        let other_fuse: Rc<dyn Fuse> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FuseBase::new_other(&other_fuse),
            destroy_root: Cell::new(other.destroy_root.get()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ServerFuse> {
        ServerFuse::new_server_fuse(&self.rc())
    }
    pub fn destroys_root(&self) -> bool {
        self.destroy_root.get()
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        if !self.read_fuse_values(ini) {
            return false;
        }

        while ini.read_header() {
            let action: Rc<dyn ServerFuseAction> = if ini.is_header("ignite_fuse") {
                IgniteFuseAction::new()
            } else if ini.is_header("destroy_root") {
                self.destroy_root.set(true);
                DestroyRootAction::new()
            } else if ini.is_header("damage_root") {
                DamageRootAction::new()
            } else if ini.is_header("destroy_group") {
                DestroyGroupAction::new()
            } else if ini.is_header("damage_group") {
                DamageGroupAction::new()
            } else if ini.is_header("destroy_hp_attachment") {
                DestroyHardpointAttachmentAction::new()
            } else if ini.is_header("damage_hp_attachment") {
                DamageHardpointAttachmentAction::new()
            } else if ini.is_header("impulse") {
                ImpulseAction::new()
            } else if ini.is_header("tumble") {
                TumbleAction::new()
            } else if ini.is_header("make_invincible") {
                MakeInvincibleAction::new()
            } else if ini.is_header("dump_cargo") {
                DumpCargoAction::new()
            } else if ini.is_header("fuse") {
                break;
            } else {
                continue;
            };

            if action.read(ini) {
                let fuse_action: Rc<dyn FuseAction> = action.clone();
                self.add_action(action.trigger_time(), &fuse_action);
                if action.should_randomize() {
                    self.base.randomize.set(true);
                }
            }
        }
        true
    }
    pub fn set_owner(&self, object: Option<Rc<dyn ServerEquippedObject>>) {
        let actions = self.base.actions.borrow().clone();
        for (_, action) in actions {
            let action = as_server_fuse_action(&action)
                .expect("Unable to cast the fuse action to a server fuse action.");
            *action.server_fuse_action_base().owner.borrow_mut() = object.clone();
        }
    }
}

impl Fuse for ServerFuse {
    fn fuse_base(&self) -> &FuseBase {
        &self.base
    }
    fn fuse_rc(&self) -> Rc<dyn Fuse> {
        self.rc()
    }
}
