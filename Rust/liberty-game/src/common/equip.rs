use crate::common::ArchetypeAttachedEquipment;
use crate::common::ArchetypeCargoPod;
use crate::common::ArchetypeCloakingDevice;
use crate::common::ArchetypeCounterMeasure;
use crate::common::ArchetypeCounterMeasureDropper;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeGun;
use crate::common::ArchetypeLauncher;
use crate::common::ArchetypeMine;
use crate::common::ArchetypeMineDropper;
use crate::common::ArchetypeMunition;
use crate::common::ArchetypeProjectile;
use crate::common::ArchetypeShield;
use crate::common::ArchetypeShieldGenerator;
use crate::common::ArchetypeThruster;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::GoodId;
use crate::common::GoodList;
use crate::common::INotify;
use crate::common::Solar;
use crate::common::UpdateLevel;
use crate::common::notifications::EquipActivatedNotification;
use crate::common::notifications::EquipDeactivatedNotification;
use crate::common::notifications::EquipDisconnectingNotification;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EquipBase {
    pub owner: Option<Weak<dyn EquippedObject>>,
    pub id: u16,
    pub archetype: Rc<dyn ArchetypeEquipment>,
    pub active: Cell<bool>,
    pub destroyed: Cell<bool>,
    pub temporary: bool,
    pub r#type: EquipType,
    pub server_equip: RefCell<Option<Rc<dyn INotify>>>,
    pub client_equip: RefCell<Option<Rc<dyn INotify>>>,
}

impl EquipBase {
    pub fn new(
        r#type: EquipType,
        owner: Rc<dyn EquippedObject>,
        id: u16,
        archetype: Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Self {
        Self {
            owner: Some(Rc::downgrade(&owner)),
            id,
            archetype,
            active: Cell::new(false),
            destroyed: Cell::new(false),
            temporary,
            r#type,
            server_equip: RefCell::new(None),
            client_equip: RefCell::new(None),
        }
    }
}

pub trait Equip: Any {
    fn equip_base(&self) -> &EquipBase;
    fn equip_rc(&self) -> Rc<dyn Equip>;
    fn get_id(&self) -> u16 {
        self.equip_base().id
    }
    fn is_active(&self) -> bool {
        equip_is_active(self)
    }
    fn is_destroyed(&self) -> bool {
        equip_is_destroyed(self)
    }
    fn is_functioning(&self) -> bool {
        equip_is_functioning(self)
    }
    fn is_temporary(&self) -> bool {
        equip_is_temporary(self)
    }
    fn get_archetype(&self) -> Rc<dyn ArchetypeEquipment> {
        self.equip_base().archetype.clone()
    }
    fn get_owner(&self) -> Rc<dyn EquippedObject> {
        self.equip_base()
            .owner
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The equipment's owner is gone.")
    }
    fn get_type(&self) -> EquipType {
        self.equip_base().r#type
    }
    fn destruct(&self) {
        equip_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn is_disabled(&self) -> bool {
        equip_is_disabled(self)
    }
    fn can_delete(&self) -> bool {
        equip_can_delete(self)
    }
    fn notify_collision_group_destroyed(&self, group: u16) {
        equip_notify_collision_group_destroyed(self, group)
    }
    fn is_lootable(&self) -> bool {
        equip_is_lootable(self)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        equip_get_equipment_item(self, item)
    }
    fn get_status(&self, status: &mut EquipStatus) {
        equip_get_status(self, status)
    }
    fn activate(&self, activate: bool) -> bool {
        equip_activate(self, activate)
    }
    fn destroy(&self) {
        equip_destroy(self)
    }
    fn get_max_hit_points(&self) -> f32 {
        equip_get_max_hit_points(self)
    }
    fn get_hit_points(&self) -> f32 {
        equip_get_hit_points(self)
    }
    fn set_hit_points(&self, hit_points: f32) {
        equip_set_hit_points(self, hit_points)
    }
    fn get_relative_health(&self) -> f32 {
        equip_get_relative_health(self)
    }
    fn get_connection_position_orientation(
        &self,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) {
        equip_get_connection_position_orientation(self, position, orientation)
    }
    fn get_connection_position(&self, position: &mut Vector) {
        let mut orientation = Matrix3::default();
        self.get_connection_position_orientation(position, &mut orientation);
    }
    fn enable_controller(&self) {
        equip_enable_controller(self)
    }
    fn disable_controller(&self) {
        equip_disable_controller(self)
    }
    fn is_controller_enabled(&self) -> bool {
        equip_is_controller_enabled(self)
    }
    fn connect_server_equip(&self, notify: Option<Rc<dyn INotify>>) {
        *self.equip_base().server_equip.borrow_mut() = notify;
    }
    fn connect_client_equip(&self, notify: Option<Rc<dyn INotify>>) {
        *self.equip_base().client_equip.borrow_mut() = notify;
    }
    fn notify_disconnecting(&self, notify: Option<&Rc<dyn INotify>>) {
        let base = self.equip_base();
        if same_notify(base.server_equip.borrow().as_ref(), notify) {
            *base.server_equip.borrow_mut() = None;
        } else if same_notify(base.client_equip.borrow().as_ref(), notify) {
            *base.client_equip.borrow_mut() = None;
        }
    }
    fn notify(&self, notification: &Rc<dyn Notification>) {
        let server_equip = self.equip_base().server_equip.borrow().clone();
        if let Some(server_equip) = server_equip {
            server_equip.notify(notification);
        }
        let client_equip = self.equip_base().client_equip.borrow().clone();
        if let Some(client_equip) = client_equip {
            client_equip.notify(notification);
        }
    }
    fn identify_equipment(&self) -> String {
        format!(
            "ID(0x{:X}) EQ_ID(0x{:X}) EQ_ARCH({})",
            self.get_owner().simple_object_base().id.get().value,
            self.get_id(),
            self.equip_base()
                .archetype
                .archetype_root_base()
                .nickname
                .get()
                .get_string()
        )
    }
}

pub fn equip_is_active<This: Equip + ?Sized>(this: &This) -> bool {
    this.equip_base().active.get()
}

pub fn equip_is_destroyed<This: Equip + ?Sized>(this: &This) -> bool {
    this.equip_base().destroyed.get()
}

pub fn equip_is_functioning<This: Equip + ?Sized>(this: &This) -> bool {
    this.is_active() && !this.is_disabled() && !this.is_destroyed()
}

pub fn equip_is_temporary<This: Equip + ?Sized>(this: &This) -> bool {
    this.equip_base().temporary
}

pub fn equip_destruct<This: Equip + ?Sized>(_this: &This) {}

pub fn equip_is_disabled<This: Equip + ?Sized>(_this: &This) -> bool {
    false
}

pub fn equip_can_delete<This: Equip + ?Sized>(this: &This) -> bool {
    let owner = this.get_owner();
    if (owner.as_ref() as &dyn Any).is::<Solar>() {
        return false;
    }
    this.is_destroyed()
}

pub fn equip_notify_collision_group_destroyed<This: Equip + ?Sized>(_this: &This, _group: u16) {}

pub fn equip_is_lootable<This: Equip + ?Sized>(this: &This) -> bool {
    let archetype = &this.equip_base().archetype;
    if archetype.archetype_equipment_base().lootable.get() {
        return GoodList::get_good_id(archetype.get_id()) != GoodId::none();
    }
    false
}

pub fn equip_update<This: Equip + ?Sized>(this: &This, _delta: f32, _level: UpdateLevel) -> bool {
    !this.is_destroyed()
}

pub fn equip_get_equipment_item<This: Equip + ?Sized>(
    this: &This,
    item: &Rc<EquipmentItem>,
) -> bool {
    if this.is_destroyed() {
        return false;
    }
    item.id.set(this.equip_base().id);
    item.status.set(this.get_relative_health());
    item.archetype_id.set(this.equip_base().archetype.get_id());
    item.set_count(1);
    item.equipped.set(true);
    item.temporary.set(this.equip_base().temporary);
    true
}

pub fn equip_get_status<This: Equip + ?Sized>(this: &This, status: &mut EquipStatus) {
    status.destroyed = this.is_destroyed();
    status.active = this.is_active();
    status.disabled = this.is_disabled();
}

pub fn equip_activate<This: Equip + ?Sized>(this: &This, activate: bool) -> bool {
    let active = &this.equip_base().active;
    if activate {
        if !active.get() {
            let notification: Rc<dyn Notification> = EquipActivatedNotification::new();
            this.notify(&notification);
        }
        active.set(true);
    } else {
        if active.get() {
            let notification: Rc<dyn Notification> = EquipDeactivatedNotification::new();
            this.notify(&notification);
        }
        active.set(false);
    }
    this.is_active()
}

pub fn equip_destroy<This: Equip + ?Sized>(this: &This) {
    this.equip_base().destroyed.set(true);
    let notification: Rc<dyn Notification> = EquipDisconnectingNotification::new();
    this.notify(&notification);
}

pub fn equip_get_max_hit_points<This: Equip + ?Sized>(this: &This) -> f32 {
    this.equip_base()
        .archetype
        .archetype_root_base()
        .hit_points
        .get()
}

pub fn equip_get_hit_points<This: Equip + ?Sized>(this: &This) -> f32 {
    this.get_max_hit_points()
}

pub fn equip_set_hit_points<This: Equip + ?Sized>(_this: &This, _hit_points: f32) {}

pub fn equip_get_relative_health<This: Equip + ?Sized>(this: &This) -> f32 {
    let max_hit_points = this.get_max_hit_points();
    if max_hit_points != 0.0 {
        return this.get_hit_points() / max_hit_points;
    }
    0.0
}

pub fn equip_get_connection_position_orientation<This: Equip + ?Sized>(
    _this: &This,
    _position: &mut Vector,
    _orientation: &mut Matrix3,
) {
}

pub fn equip_enable_controller<This: Equip + ?Sized>(_this: &This) {}

pub fn equip_disable_controller<This: Equip + ?Sized>(_this: &This) {}

pub fn equip_is_controller_enabled<This: Equip + ?Sized>(_this: &This) -> bool {
    false
}

pub fn equipment_archetype_as<T: ArchetypeEquipment>(
    archetype: &Rc<dyn ArchetypeEquipment>,
) -> Rc<T> {
    let any: Rc<dyn Any> = archetype.clone();
    any.downcast::<T>()
        .expect("The equipment archetype has another type.")
}

pub fn attached_equipment_archetype_of(
    archetype: &Rc<dyn ArchetypeEquipment>,
) -> Option<Rc<dyn ArchetypeAttachedEquipment>> {
    if let Some(value) = launcher_archetype_of(archetype) {
        return Some(value);
    }
    let any: Rc<dyn Any> = archetype.clone();
    let any = match any.downcast::<ArchetypeCargoPod>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    let any = match any.downcast::<ArchetypeCloakingDevice>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    let any = match any.downcast::<ArchetypeShield>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    let any = match any.downcast::<ArchetypeShieldGenerator>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    match any.downcast::<ArchetypeThruster>() {
        Ok(value) => Some(value),
        Err(_) => None,
    }
}

pub fn launcher_archetype_of(
    archetype: &Rc<dyn ArchetypeEquipment>,
) -> Option<Rc<dyn ArchetypeLauncher>> {
    let any: Rc<dyn Any> = archetype.clone();
    let any = match any.downcast::<ArchetypeGun>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    let any = match any.downcast::<ArchetypeMineDropper>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    match any.downcast::<ArchetypeCounterMeasureDropper>() {
        Ok(value) => Some(value),
        Err(_) => None,
    }
}

pub fn projectile_archetype_of(
    archetype: &Rc<dyn ArchetypeEquipment>,
) -> Option<Rc<dyn ArchetypeProjectile>> {
    let any: Rc<dyn Any> = archetype.clone();
    projectile_archetype_of_any(any)
}

pub fn projectile_archetype_of_any(any: Rc<dyn Any>) -> Option<Rc<dyn ArchetypeProjectile>> {
    let any = match any.downcast::<ArchetypeMunition>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    let any = match any.downcast::<ArchetypeMine>() {
        Ok(value) => return Some(value),
        Err(any) => any,
    };
    match any.downcast::<ArchetypeCounterMeasure>() {
        Ok(value) => Some(value),
        Err(_) => None,
    }
}

fn same_notify(left: Option<&Rc<dyn INotify>>, right: Option<&Rc<dyn INotify>>) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        (None, None) => true,
        _ => false,
    }
}

impl dyn Equip {
    pub fn downcast<T: Equip>(self: &Rc<Self>) -> Option<Rc<T>> {
        let any: Rc<dyn Any> = self.clone();
        any.downcast::<T>().ok()
    }
    pub fn is<T: Equip>(&self) -> bool {
        let any: &dyn Any = self;
        any.is::<T>()
    }
    pub fn as_external_equip(self: &Rc<Self>) -> Option<Rc<dyn crate::common::ExternalEquip>> {
        use crate::common::*;
        if let Some(value) = self.as_attached_equip() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<LightEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<AttachedFxEquip>() {
            return Some(value);
        }
        None
    }
    pub fn as_attached_equip(self: &Rc<Self>) -> Option<Rc<dyn crate::common::AttachedEquip>> {
        use crate::common::*;
        if let Some(value) = self.as_launcher_equip() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ShieldEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ThrusterEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ShieldGeneratorEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<CargoPodEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<CloakingDeviceEquip>() {
            return Some(value);
        }
        None
    }
    pub fn as_launcher_equip(self: &Rc<Self>) -> Option<Rc<dyn crate::common::LauncherEquip>> {
        use crate::common::*;
        if let Some(value) = self.downcast::<GunEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<CounterMeasureDropperEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<MineDropperEquip>() {
            return Some(value);
        }
        None
    }
    pub fn as_internal_equip(self: &Rc<Self>) -> Option<Rc<dyn crate::common::InternalEquip>> {
        use crate::common::*;
        if let Some(value) = self.downcast::<EngineEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<CargoEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<TractorEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ScannerEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<PowerEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<RepairDroidEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<InternalFxEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<TradeLaneEquip>() {
            return Some(value);
        }
        if let Some(value) = self.downcast::<ArmorEquip>() {
            return Some(value);
        }
        None
    }
}
