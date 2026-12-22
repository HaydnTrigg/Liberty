use crate::common::ArchetypeClassType;
use crate::common::ArchetypeCommodity;
use crate::common::ArchetypeEquipment;
use crate::common::CacheString;
use crate::common::CargoPodEquip;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::equip_activate;
use crate::common::equip_destroy;
use crate::common::equip_is_destroyed;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CargoEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub container: RefCell<Option<Rc<CargoPodEquip>>>,
    pub hit_points: Cell<f32>,
    pub count: Cell<u32>,
}

impl CargoEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<dyn ArchetypeEquipment>,
        temporary: bool,
    ) -> Rc<Self> {
        let base = InternalEquipBase::new(EquipType::Cargo, owner, id, archetype, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            container: RefCell::new(None),
            hit_points: Cell::new(0.0),
            count: Cell::new(0),
        });
        equip_activate(&*value, false);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_count(&self) -> u32 {
        self.count.get()
    }
    pub fn initialize(&self, health: f32, units: u32, hardpoint: &CacheString) {
        self.hit_points.set(self.get_max_hit_points() * health);
        self.count.set(units);
        let hardpoint_name = hardpoint.get_string();
        if hardpoint_name.is_empty()
            || eq_ignore_case(
                &hardpoint_name,
                &EquipmentItem::with_cargo_bay_hardpoint_name(|name| name.borrow().get_string()),
            )
        {
            return;
        }
        let owner = self.get_owner();
        let manager = owner.equipped_object_base().equip_manager.clone();
        for pod in manager.equipment(EquipType::CargoPod, false) {
            let pod = pod
                .downcast::<CargoPodEquip>()
                .expect("The equipment is not a cargo pod.");
            if pod.is_connected()
                && eq_ignore_case(
                    &pod.get_parent_hardpoint_name().get_string(),
                    &hardpoint_name,
                )
            {
                *self.container.borrow_mut() = Some(pod.clone());
                pod.fill_pod(self.rc());
                break;
            }
        }
        if self.container.borrow().is_none() {
            Log::error(&format!(
                "{} cannot find a cargo pod attached to hardpoint {} for {}.",
                self.identify_equipment(),
                hardpoint_name,
                owner
                    .get_archetype()
                    .archetype_root_base()
                    .nickname
                    .get()
                    .get_string()
            ));
        }
    }
    pub fn add_to_stack(&self, units: u32, health: f32) {
        let mut health = health;
        if self.get_relative_health() < 1.0 {
            if health < 1.0 {
                health += self.get_relative_health();
                let total = self.count.get().wrapping_add(units);
                if health < 1.0 {
                    self.count.set(total.wrapping_sub(1));
                } else {
                    self.count.set(total);
                    health -= 1.0;
                }
                self.set_hit_points(self.get_max_hit_points() * health);
            } else {
                self.count.set(self.count.get().wrapping_add(units));
            }
        } else {
            self.count.set(self.count.get().wrapping_add(units));
            self.set_hit_points(self.get_max_hit_points() * health);
        }
    }
    pub fn remove_from_stack(&self, units: u32) {
        if self.count.get() >= units {
            self.count.set(self.count.get() - units);
        } else {
            self.count.set(0);
        }
        self.set_hit_points(self.get_max_hit_points());
    }
    pub fn set_count(&self, units: u32) {
        self.count.set(units);
    }
    pub fn get_decay_damage_per_second(&self) -> f32 {
        let archetype = &self.equip_base().archetype;
        if archetype.get_class_type() == ArchetypeClassType::Commodity {
            return equipment_archetype_as::<ArchetypeCommodity>(archetype).get_decay_per_second();
        }
        0.0
    }
    fn destroy_own(&self) {
        let container = self.container.borrow().clone();
        if let Some(container) = container {
            container.empty_pod();
        }
        equip_destroy(self);
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<CargoEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Cargo) {
            return Some(
                equip
                    .downcast::<CargoEquip>()
                    .expect("The equipment is not cargo."),
            );
        }
        None
    }
}

impl Equip for CargoEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        if self.count.get() > 0 {
            return equip_is_destroyed(self);
        }
        true
    }
    fn destruct(&self) {
        self.destroy_own();
        internal_equip_destruct(self);
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        if self.count.get() == 0 {
            return false;
        }
        let archetype = &self.equip_base().archetype;
        item.archetype_id.set(archetype.get_id());
        item.id.set(self.equip_base().id);
        item.status
            .set(self.hit_points.get() / archetype.archetype_root_base().hit_points.get());
        item.set_count(self.count.get() as i32);
        item.equipped.set(false);
        item.temporary.set(self.equip_base().temporary);
        let container = self.container.borrow().clone();
        if let Some(container) = container {
            item.set_hardpoint(&container.get_parent_hardpoint_name());
        } else {
            item.make_internal();
        }
        true
    }
    fn destroy(&self) {
        self.destroy_own();
    }
    fn get_hit_points(&self) -> f32 {
        self.hit_points.get()
    }
    fn set_hit_points(&self, hit_points: f32) {
        self.hit_points.set(hit_points);
    }
}

impl InternalEquip for CargoEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
