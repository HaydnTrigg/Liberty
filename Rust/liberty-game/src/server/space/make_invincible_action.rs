use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::fuse_action_copy_archetype_properties;
use crate::common::fuse_action_trigger;
use crate::server::InvincibilityReason;
use crate::server::space::Invulnerability;
use crate::server::space::ServerFuseAction;
use crate::server::space::ServerFuseActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MakeInvincibleAction {
    pub this: Weak<Self>,
    pub base: ServerFuseActionBase,
    pub turn_on: Cell<bool>,
}

impl MakeInvincibleAction {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ServerFuseActionBase::new(),
            turn_on: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_archetype_properties_make_invincible_action(
        &self,
        other: &Rc<MakeInvincibleAction>,
    ) {
        fuse_action_copy_archetype_properties(self, &(other.clone() as Rc<dyn FuseAction>));
        self.turn_on.set(other.turn_on.get());
    }
}

impl FuseAction for MakeInvincibleAction {
    fn fuse_action_base(&self) -> &FuseActionBase {
        &self.base.base
    }
    fn fuse_action_rc(&self) -> Rc<dyn FuseAction> {
        self.rc()
    }
    fn clone(&self) -> Rc<dyn FuseAction> {
        let action = MakeInvincibleAction::new();
        action.copy_archetype_properties_make_invincible_action(&self.rc());
        action
    }
    fn read(&self, ini: &mut IniReader) -> bool {
        while ini.read_value() {
            if !self.read_fuse_action_value(ini) && ini.is_value("turn_on") {
                self.turn_on.set(ini.get_bool(0));
            }
        }
        true
    }
    fn trigger(&self, object_id: ObjectId, sub_object: u16) {
        if !self.is_triggered() {
            let turn_on = self.turn_on.get();
            let invulnerability = Invulnerability {
                id: InvincibilityReason::Fuse,
                invulnerable: turn_on,
                player_proof: turn_on,
                max_hit_points_loss: if turn_on { 0.0 } else { 1.0 },
            };
            self.required_owner().set_invulnerability(invulnerability);
        }
        fuse_action_trigger(self, object_id, sub_object);
    }
}

impl ServerFuseAction for MakeInvincibleAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase {
        &self.base
    }
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction> {
        self.rc()
    }
}
