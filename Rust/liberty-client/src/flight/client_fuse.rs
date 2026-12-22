use crate::flight::ClientEquippedObject;
use crate::flight::ClientFuseAction;
use crate::flight::ClientIgniteFuseAction;
use crate::flight::ClientImpulseAction;
use crate::flight::StartCameraParticlesAction;
use crate::flight::StartEffectAction;
use crate::flight::StartExplosionAction;
use crate::flight::as_client_fuse_action;
use liberty_files::ini::IniReader;
use liberty_game::common::Fuse;
use liberty_game::common::FuseBase;
use liberty_game::common::IdString;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ClientFuse {
    pub this: Weak<Self>,
    pub base: FuseBase,
}

impl ClientFuse {
    pub fn new_id_string_f32(name: IdString, lifetime: f32) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FuseBase::new_name_lifetime(name, lifetime),
        })
    }
    pub fn new() -> Rc<Self> {
        Self::new_id_string_f32(IdString::new_name(Some("")), -1.0)
    }
    pub fn new_client_fuse(other: &Rc<ClientFuse>) -> Rc<Self> {
        let other: Rc<dyn Fuse> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: FuseBase::new_other(&other),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<ClientFuse> {
        Self::new_client_fuse(&self.rc())
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        if !self.read_fuse_values(ini) {
            return false;
        }

        while ini.read_header() {
            let action: Rc<dyn ClientFuseAction> = if ini.is_header("start_explosion") {
                StartExplosionAction::new()
            } else if ini.is_header("start_cam_particles") {
                StartCameraParticlesAction::new()
            } else if ini.is_header("start_effect") {
                StartEffectAction::new()
            } else if ini.is_header("impulse") {
                ClientImpulseAction::new()
            } else if ini.is_header("ignite_fuse") {
                ClientIgniteFuseAction::new()
            } else if ini.is_header("fuse") {
                break;
            } else {
                continue;
            };

            if !action.read(ini) {
                action.delete();
                return false;
            }

            self.add_action(action.trigger_time(), &action.fuse_action_rc());
            if action.should_randomize() {
                self.base.randomize.set(true);
            }
        }
        true
    }
    pub fn set_owner(&self, owner: Rc<dyn ClientEquippedObject>) {
        let actions = self.base.actions.borrow().clone();
        for (_, action) in actions {
            as_client_fuse_action(&action)
                .expect("Specified cast is not valid.")
                .set_owner(owner.clone());
        }
    }
}

impl Fuse for ClientFuse {
    fn fuse_base(&self) -> &FuseBase {
        &self.base
    }
    fn fuse_rc(&self) -> Rc<dyn Fuse> {
        self.rc()
    }
}
