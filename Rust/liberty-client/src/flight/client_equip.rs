use crate::bases::ClientObjectsTrait;
use crate::common::ArchetypeClientRoot;
use crate::flight::ClientCounterMeasureDropper;
use crate::flight::ClientGameObject;
use crate::flight::ClientGun;
use crate::flight::ClientLauncher;
use crate::flight::ClientLauncherBase;
use crate::flight::ExplosionResources;
use crate::flight::Space;
use crate::flight::same_client_object;
use crate::screens::Messaging;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::AttachedEquipBase;
use liberty_game::common::Equip;
use liberty_game::common::INotify;
use liberty_game::common::NicknameId;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::notifications::EquipDisconnectingNotification;
use liberty_game::common::notifications::Notification;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static CLIENT_EQUIP_MINE_DROPPER_DESTROYED: u32 = NicknameId::create(Some("mine_dropper_destroyed"));
    static CLIENT_EQUIP_SHIELD_DESTROYED: u32 = NicknameId::create(Some("shield_destroyed"));
}

pub struct ClientEquipBase {
    pub this: Weak<Self>,
    pub equipment: RefCell<Option<Rc<dyn Equip>>>,
    pub owner: Rc<dyn ClientGameObject>,
    pub separation_explosion: Option<Rc<ArchetypeExplosion>>,
    pub destroyed_message: Cell<u32>,
}

impl ClientEquipBase {
    pub fn mine_dropper_destroyed() -> u32 {
        CLIENT_EQUIP_MINE_DROPPER_DESTROYED.with(|id| *id)
    }
    pub fn shield_destroyed() -> u32 {
        CLIENT_EQUIP_SHIELD_DESTROYED.with(|id| *id)
    }
    pub fn new(equipment: Rc<dyn Equip>, owner: Rc<dyn ClientGameObject>) -> Self {
        let mut separation_explosion = None;
        if let Some(attached) = AttachedEquipBase::cast_equip(Some(&equipment)) {
            let name = attached
                .attached_equipment_archetype()
                .archetype_attached_equipment_base()
                .separation_explosion
                .get();
            if !name.is_empty() {
                separation_explosion = Archetype::get_explosion(name);
                if separation_explosion.is_some() {
                    ExplosionResources::add_reference(separation_explosion.as_ref());
                }
            }
        }
        Self {
            this: Weak::new(),
            equipment: RefCell::new(Some(equipment)),
            owner,
            separation_explosion,
            destroyed_message: Cell::new(0),
        }
    }
    pub fn new_rc(equipment: Rc<dyn Equip>, owner: Rc<dyn ClientGameObject>) -> Rc<Self> {
        connect_client_equipment(Rc::new_cyclic(|this| {
            let mut value = Self::new(equipment, owner);
            value.this = this.clone();
            value
        }))
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub(crate) fn connect_client_equipment<T: ClientEquip>(client: Rc<T>) -> Rc<T> {
    client
        .required_equipment()
        .connect_client_equip(Some(client.clone()));
    client
}

pub(crate) fn client_archetype_of_equipment<T: ArchetypeClientRoot + ?Sized + 'static>(
    equipment: &Rc<dyn Equip>,
) -> Rc<T> {
    let archetype: Rc<dyn ArchetypeRoot> = equipment.get_archetype();
    archetype.require_client_object()
}

pub(crate) fn notification_as<T: Notification>(
    notification: &Rc<dyn Notification>,
) -> Option<Rc<T>> {
    let notification: Rc<dyn Any> = notification.clone();
    notification.downcast::<T>().ok()
}

pub trait ClientEquip: Any + INotify {
    fn client_equip_base(&self) -> &ClientEquipBase;
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip>;
    fn delete(&self) {
        client_equip_delete(self)
    }
    fn update(&self, delta_time: f32) -> bool {
        client_equip_update(self, delta_time)
    }
    fn owner_is_living_player(&self) -> bool {
        let owner = &self.client_equip_base().owner;
        same_client_object(Some(owner), Space::get_player().as_ref())
            && !owner.is_vanished()
            && owner
                .required_common_object()
                .downcast::<Ship>()
                .expect("Specified cast is not valid.")
                .get_hit_points()
                > 0.0
    }
    fn required_equipment(&self) -> Rc<dyn Equip> {
        self.client_equip_base()
            .equipment
            .borrow()
            .clone()
            .expect("The equipment is disconnected.")
    }
}

impl dyn ClientEquip {
    pub fn downcast<T: ClientEquip>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }
    pub fn as_client_launcher(self: &Rc<Self>) -> Option<Rc<dyn ClientLauncher>> {
        if let Some(value) = self.downcast::<ClientGun>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ClientCounterMeasureDropper>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ClientLauncherBase>() {
            return Some(value);
        }
        None
    }
}

pub fn client_equip_delete<This: ClientEquip + ?Sized>(this: &This) {
    let base = this.client_equip_base();
    let equipment = base.equipment.borrow().clone();
    if let Some(equipment) = equipment {
        let notify: Rc<dyn INotify> = this.client_equip_rc();
        equipment.notify_disconnecting(Some(&notify));
    }
    if base.separation_explosion.is_some() {
        ExplosionResources::release(base.separation_explosion.as_ref());
    }
}

pub fn client_equip_notify<This: ClientEquip + ?Sized>(
    this: &This,
    notification: &Rc<dyn Notification>,
) {
    if notification_as::<EquipDisconnectingNotification>(notification).is_some() {
        let base = this.client_equip_base();
        if !NicknameId::is_null(base.destroyed_message.get()) && this.owner_is_living_player() {
            Messaging::say(base.destroyed_message.get());
        }
        let notify: Rc<dyn INotify> = this.client_equip_rc();
        this.required_equipment()
            .notify_disconnecting(Some(&notify));
        *base.equipment.borrow_mut() = None;
    }
}

pub fn client_equip_update<This: ClientEquip + ?Sized>(this: &This, _delta_time: f32) -> bool {
    this.client_equip_base().equipment.borrow().is_some()
}

impl ClientEquip for ClientEquipBase {
    fn client_equip_base(&self) -> &ClientEquipBase {
        self
    }
    fn client_equip_rc(&self) -> Rc<dyn ClientEquip> {
        self.rc()
    }
}

impl INotify for ClientEquipBase {
    fn notify(&self, notification: &Rc<dyn Notification>) {
        client_equip_notify(self, notification)
    }
}
