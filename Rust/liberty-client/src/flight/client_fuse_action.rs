use crate::flight::ClientEquippedObject;
use crate::flight::ClientIgniteFuseAction;
use crate::flight::ClientImpulseAction;
use crate::flight::StartCameraParticlesAction;
use crate::flight::StartEffectAction;
use crate::flight::StartExplosionAction;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::FuseAction;
use liberty_game::common::FuseActionBase;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ClientFuseActionBase {
    pub base: FuseActionBase,
    pub owner: RefCell<Option<Rc<dyn ClientEquippedObject>>>,
}

impl ClientFuseActionBase {
    pub fn new() -> Self {
        Self {
            base: FuseActionBase::new(),
            owner: RefCell::new(None),
        }
    }
    pub fn read_vector(ini: &mut IniReader) -> Vector {
        Vector::new(ini.get_float(0), ini.get_float(1), ini.get_float(2))
    }
}

impl Default for ClientFuseActionBase {
    fn default() -> Self {
        Self::new()
    }
}

pub(crate) fn as_client_fuse_action(
    action: &Rc<dyn FuseAction>,
) -> Option<Rc<dyn ClientFuseAction>> {
    let action: Rc<dyn Any> = action.clone();
    macro_rules! first_action {
        ($($class:ty),* $(,)?) => {
            $(if let Ok(action) = action.clone().downcast::<$class>() {
                return Some(action);
            })*
        };
    }
    first_action!(
        StartExplosionAction,
        StartCameraParticlesAction,
        StartEffectAction,
        ClientImpulseAction,
        ClientIgniteFuseAction
    );
    None
}

pub trait ClientFuseAction: FuseAction {
    fn client_fuse_action_base(&self) -> &ClientFuseActionBase;
    fn client_fuse_action_rc(&self) -> Rc<dyn ClientFuseAction>;
    fn owner(&self) -> Rc<dyn ClientEquippedObject> {
        self.client_fuse_action_base()
            .owner
            .borrow()
            .clone()
            .expect("The fuse action has no owner.")
    }
    fn set_owner(&self, value: Rc<dyn ClientEquippedObject>) {
        *self.client_fuse_action_base().owner.borrow_mut() = Some(value);
    }
}
