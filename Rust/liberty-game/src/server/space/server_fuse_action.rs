use crate::common::CacheString;
use crate::common::ClientId;
use crate::common::DamageCause;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::FuseAction;
use crate::common::FuseActionBase;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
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
use crate::server::space::ServerObject;
use crate::server::space::TumbleAction;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static SERVER_FUSE_ACTION_RANDOM_NAME: RefCell<CacheString> = RefCell::new(CacheString::new_text(Some("random")));
}

#[derive(Default)]
pub struct ServerFuseActionBase {
    pub base: FuseActionBase,
    pub owner: RefCell<Option<Rc<dyn ServerEquippedObject>>>,
}

impl ServerFuseActionBase {
    pub fn with_random_name<R>(f: impl FnOnce(&RefCell<CacheString>) -> R) -> R {
        SERVER_FUSE_ACTION_RANDOM_NAME.with(f)
    }
    pub fn new() -> Self {
        Self {
            base: FuseActionBase::new(),
            owner: RefCell::new(None),
        }
    }
    pub fn fuse_damage(inflictor: ObjectId, inflictor_player: ClientId) -> Rc<DamageList> {
        let damage = DamageList::new();
        damage.cause.set(DamageCause::Fuse);
        damage.inflictor_id.set(inflictor);
        damage.inflictor_owner_player.set(inflictor_player);
        damage
    }
    pub fn is_relative(value: Option<&str>, ignore_case: bool) -> bool {
        let equal = match value {
            Some(value) => {
                if ignore_case {
                    eq_ignore_case(value, "absolute")
                } else {
                    value == "absolute"
                }
            }
            None => false,
        };
        !equal
    }
    pub fn read_fate(value: Option<&str>, fate: &mut DamageEntrySubObjectFate, loot: bool) {
        if value == Some("debris") {
            *fate = DamageEntrySubObjectFate::Debris;
        } else if value == Some("disappear") {
            *fate = DamageEntrySubObjectFate::Disappear;
        } else if loot && value == Some("loot") {
            *fate = DamageEntrySubObjectFate::LootSilent;
        }
    }
}

pub trait ServerFuseAction: FuseAction {
    fn server_fuse_action_base(&self) -> &ServerFuseActionBase;
    fn server_fuse_action_rc(&self) -> Rc<dyn ServerFuseAction>;
    fn required_owner(&self) -> Rc<dyn ServerEquippedObject> {
        self.server_fuse_action_base()
            .owner
            .borrow()
            .clone()
            .expect("The fuse action acts on no object.")
    }
    fn find_in_owner_system(&self, id: ObjectId) -> Option<Rc<dyn ServerObject>> {
        let owner = self.server_fuse_action_base().owner.borrow().clone()?;
        let system = owner.get_system()?;
        system.find_types(id, ObjectTypeSet::ships())
    }
    fn get_inflictor_player(&self, id: ObjectId) -> ClientId {
        match self.find_in_owner_system(id) {
            Some(inflictor) => inflictor.common_simple_object().get_owner_player(),
            None => ClientId::none(),
        }
    }
}

pub(crate) fn as_server_fuse_action(
    action: &Rc<dyn FuseAction>,
) -> Option<Rc<dyn ServerFuseAction>> {
    let any = action.clone() as Rc<dyn Any>;
    let any = match any.downcast::<IgniteFuseAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DestroyRootAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DamageRootAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DestroyGroupAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DamageGroupAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DestroyHardpointAttachmentAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<DamageHardpointAttachmentAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<ImpulseAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<TumbleAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    let any = match any.downcast::<MakeInvincibleAction>() {
        Ok(action) => return Some(action),
        Err(any) => any,
    };
    any.downcast::<DumpCargoAction>()
        .ok()
        .map(|action| action as Rc<dyn ServerFuseAction>)
}
