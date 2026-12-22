use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeRoot;
use crate::common::ArchetypeShield;
use crate::common::ArchetypeShieldGenerator;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::DamageEntrySubObjectFate;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::IdString;
use crate::common::ShieldGeneratorEquip;
use crate::common::Timing;
use crate::common::UpdateLevel;
use crate::common::WeaponModifierDatabase;
use crate::common::equip_activate;
use crate::common::equip_is_functioning;
use crate::common::notifications::Notification;
use crate::common::notifications::RemoveShieldGeneratorNotification;
use crate::common::notifications::SetShieldInternalNotification;
use crate::common::notifications::ShieldOfflineNotification;
use crate::common::notifications::UpdateShieldHealthNotification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct ShieldState {
    pub hit_points: f32,
    pub rebuild_time_left: Option<f32>,
}

pub struct ShieldEquip {
    pub this: Weak<Self>,
    pub base: AttachedEquipBase,
    pub online: Cell<bool>,
    pub shield_hit_points: Cell<f32>,
    pub rebuild_end_time: Cell<f64>,
    pub generators: RefCell<Vec<Rc<ShieldGeneratorEquip>>>,
    pub generator_archetype: RefCell<Option<Rc<ArchetypeShieldGenerator>>>,
    pub offline_threshold: Cell<f32>,
    pub offline_rebuild_time: Cell<f32>,
    pub max_hit_points: Cell<f32>,
}

impl ShieldEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeShield>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = AttachedEquipBase::new(EquipType::Shield, owner, id, &equipment, temporary);
        base.fate.set(DamageEntrySubObjectFate::Disappear);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            online: Cell::new(false),
            shield_hit_points: Cell::new(0.0),
            rebuild_end_time: Cell::new(0.0),
            generators: RefCell::new(Vec::new()),
            generator_archetype: RefCell::new(None),
            offline_threshold: Cell::new(0.0),
            offline_rebuild_time: Cell::new(0.0),
            max_hit_points: Cell::new(0.0),
        });
        value.activate(true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn shield_generator_archetype(&self) -> Option<Rc<ArchetypeShieldGenerator>> {
        self.generator_archetype.borrow().clone()
    }
    pub fn cast_equip_2(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<ShieldEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Shield) {
            return Some(
                equip
                    .downcast::<ShieldEquip>()
                    .expect("The equipment is not a shield."),
            );
        }
        None
    }
    pub fn add_generator(&self, generator: &Rc<ShieldGeneratorEquip>) {
        let added_archetype = generator.shield_generator_archetype();
        let replace = match self.generator_archetype.borrow().as_ref() {
            None => true,
            Some(current) => current.base.toughness.get() < added_archetype.base.toughness.get(),
        };
        if replace {
            *self.generator_archetype.borrow_mut() = Some(added_archetype.clone());
        }
        let count = self.generators.borrow().len() as i32;
        self.offline_threshold.set(
            (count as f32 * self.offline_threshold.get() + added_archetype.offline_threshold.get())
                / (count + 1) as f32,
        );
        if added_archetype.offline_rebuild_time.get() > self.offline_rebuild_time.get() {
            self.offline_rebuild_time
                .set(added_archetype.offline_rebuild_time.get());
        }
        let capacity = added_archetype.max_capacity.get();
        self.max_hit_points
            .set(self.max_hit_points.get() + capacity);
        self.set_hit_points(self.get_hit_points() + capacity);
        self.generators.borrow_mut().push(generator.clone());
        self.update(0.0, UpdateLevel::Full);
    }
    pub fn remove_generator(&self, generator: Option<&Rc<ShieldGeneratorEquip>>) {
        let previous_archetype = self.generator_archetype.borrow_mut().take();
        self.offline_threshold.set(0.0);
        self.offline_rebuild_time.set(0.0);
        self.max_hit_points.set(0.0);
        self.generators
            .borrow_mut()
            .retain(|other| !generator.is_some_and(|generator| Rc::ptr_eq(other, generator)));
        let generators = self.generators.borrow().clone();
        for other in &generators {
            let other_archetype = other.shield_generator_archetype();
            let replace = match self.generator_archetype.borrow().as_ref() {
                None => true,
                Some(current) => {
                    current.base.toughness.get() < other_archetype.base.toughness.get()
                }
            };
            if replace {
                *self.generator_archetype.borrow_mut() = Some(other_archetype.clone());
            }
            self.offline_threshold
                .set(self.offline_threshold.get() + other_archetype.offline_threshold.get());
            if other_archetype.offline_rebuild_time.get() > self.offline_rebuild_time.get() {
                self.offline_rebuild_time
                    .set(other_archetype.offline_rebuild_time.get());
            }
            self.max_hit_points
                .set(self.max_hit_points.get() + other_archetype.max_capacity.get());
        }
        let current = self.generator_archetype.borrow().clone();
        if let Some(current) = current
            && current.get_id()
                != previous_archetype
                    .expect("The shield had no generator.")
                    .get_id()
        {
            let notification: Rc<dyn Notification> = RemoveShieldGeneratorNotification::new();
            self.notify(&notification);
        }
        let count = self.generators.borrow().len();
        if count != 0 {
            self.offline_threshold
                .set(self.offline_threshold.get() / count as i32 as f32);
        }
        if self.max_hit_points.get() == 0.0 {
            self.set_hit_points(0.0);
        }
        self.update(0.0, UpdateLevel::Full);
    }
    pub fn get_weapon_modifier(&self, weapon_type: IdString) -> f32 {
        let mut sum = 0.0;
        let generators = self.generators.borrow().clone();
        for generator in &generators {
            sum += WeaponModifierDatabase::get_modifier(
                weapon_type,
                generator.shield_generator_archetype().shield_type.get(),
            );
        }
        let count = generators.len() as i32 as f32;
        if count != 0.0 {
            return sum / count;
        }
        1.0
    }
    pub fn can_activate(&self) -> bool {
        Timing::get_global_time() >= self.rebuild_end_time.get()
            && self.offline_threshold.get() < self.get_relative_health()
    }
    pub fn shield_battery_boost(&self, amount: f32) {
        if self.max_hit_points.get() > 0.0 {
            self.rebuild_end_time.set(0.0);
            self.set_hit_points(amount);
        }
    }
    pub fn state(&self) -> ShieldState {
        ShieldState {
            hit_points: self.get_hit_points(),
            rebuild_time_left: (!self.online.get())
                .then(|| (self.rebuild_end_time.get() - Timing::get_global_time()).max(0.0) as f32),
        }
    }
    pub fn set_state(&self, state: ShieldState) {
        if let Some(time) = state.rebuild_time_left {
            self.rebuild_end_time
                .set(Timing::get_global_time() + f64::from(time));
            self.activate_internal(false);
        }
        self.set_hit_points(state.hit_points);
    }
    pub fn activate_internal(&self, raise: bool) {
        if self.online.get() != raise {
            let attachment = self.attached_equip_base().attachment.borrow().clone();
            if let Some(attachment) = attachment {
                attachment.enable_collisions(raise);
                self.online.set(raise);
                let notification: Rc<dyn Notification> =
                    SetShieldInternalNotification::new(self.online.get());
                self.notify(&notification);
            } else {
                Log::warning("Tried to change change activation state on non-connected shield.");
            }
        }
    }
}

impl Equip for ShieldEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn is_functioning(&self) -> bool {
        equip_is_functioning(self) && self.online.get()
    }
    fn destruct(&self) {
        self.destroy();
        crate::common::attached_equip_destruct(self);
    }
    fn is_lootable(&self) -> bool {
        false
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if !self.is_functioning() && self.is_active() && self.can_activate() {
            let notification: Rc<dyn Notification> = UpdateShieldHealthNotification::new();
            self.notify(&notification);
            self.activate_internal(true);
        }
        crate::common::attached_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, _item: &Rc<EquipmentItem>) -> bool {
        false
    }
    fn activate(&self, activate: bool) -> bool {
        equip_activate(self, activate);
        if !self.is_active() {
            self.activate_internal(false);
            return false;
        }
        if self.can_activate() {
            self.activate_internal(true);
        }
        true
    }
    fn destroy(&self) {
        let generators = self.generators.borrow().clone();
        for generator in &generators {
            *generator.shield.borrow_mut() = None;
        }
        self.generators.borrow_mut().clear();
        crate::common::external_equip_destroy(self);
    }
    fn get_max_hit_points(&self) -> f32 {
        self.max_hit_points.get()
    }
    fn get_hit_points(&self) -> f32 {
        self.shield_hit_points.get()
    }
    fn set_hit_points(&self, hit_points: f32) {
        let mut new_hit_points = hit_points;
        if new_hit_points > self.max_hit_points.get() {
            new_hit_points = self.max_hit_points.get();
        }
        self.shield_hit_points.set(new_hit_points);
        if self.is_functioning() {
            if self.offline_threshold.get() >= self.get_relative_health() {
                let notification: Rc<dyn Notification> = ShieldOfflineNotification::new();
                self.notify(&notification);
                self.rebuild_end_time
                    .set(self.offline_rebuild_time.get() as f64 + Timing::get_global_time());
                self.activate_internal(false);
            }
        } else if self.is_active() && self.can_activate() {
            let notification: Rc<dyn Notification> = UpdateShieldHealthNotification::new();
            self.notify(&notification);
            self.activate_internal(true);
        }
    }
    fn get_connection_position_orientation(
        &self,
        position: &mut Vector,
        orientation: &mut Matrix3,
    ) {
        crate::common::external_equip_get_connection_position_orientation(
            self,
            position,
            orientation,
        )
    }
}

impl ExternalEquip for ShieldEquip {
    fn external_equip_base(&self) -> &ExternalEquipBase {
        &self.base.base
    }
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip> {
        self.rc()
    }
    fn is_connected(&self) -> bool {
        crate::common::attached_equip_is_connected(self)
    }
    fn connect(&self, hardpoint: &str) -> bool {
        let result = crate::common::attached_equip_connect(self, hardpoint);
        if result {
            let object = self.required_attachment().required_physics_owner();
            object.flag_part_as_shield(
                object.instance_to_part(self.required_attachment().get_root_instance().as_ref()),
            );
            self.required_attachment()
                .enable_collisions(self.online.get());
            let root = self.required_attachment().get_root_instance();
            let mut center = Vector::default();
            let radius = self
                .required_attachment()
                .required_physics_owner()
                .get_physical_radius(&mut center);
            center = root
                .as_ref()
                .map_or(Transform::identity(), |root| root.transform())
                .inverse_rotate_translate(center);
            if let Some(root) = &root {
                root.set_bounding_sphere(radius, center, false);
            }
        }
        result
    }
    fn disconnect(&self) {
        crate::common::attached_equip_disconnect(self)
    }
    fn get_velocity(&self, velocity: &mut Vector) -> bool {
        crate::common::attached_equip_get_velocity(self, velocity)
    }
    fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        crate::common::attached_equip_get_center_of_mass(self, center)
    }
}

impl AttachedEquip for ShieldEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
    fn set_fate(&self, _fate: DamageEntrySubObjectFate) {}
}
