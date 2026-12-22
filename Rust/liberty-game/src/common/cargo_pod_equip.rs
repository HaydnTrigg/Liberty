use crate::common::ArchetypeCargoPod;
use crate::common::ArchetypeEquipment;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::CargoEquip;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::UpdateLevel;
use crate::common::equip_activate;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CargoPodEquip {
    pub this: Weak<Self>,
    pub base: AttachedEquipBase,
    pub cargo: RefCell<Option<Rc<CargoEquip>>>,
}

impl CargoPodEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeCargoPod>,
        temporary: bool,
    ) -> Rc<Self> {
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = AttachedEquipBase::new(EquipType::CargoPod, owner, id, &equipment, temporary);
        let value = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            cargo: RefCell::new(None),
        });
        equip_activate(&*value, true);
        value
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn fill_pod(&self, contents: Rc<CargoEquip>) {
        *self.cargo.borrow_mut() = Some(contents.clone());
        *contents.container.borrow_mut() = Some(self.rc());
    }
    pub fn empty_pod(&self) {
        let cargo = self.cargo.borrow().clone();
        if let Some(cargo) = cargo {
            *cargo.container.borrow_mut() = None;
            *self.cargo.borrow_mut() = None;
        }
    }
    pub fn get_contents(&self) -> Option<Rc<CargoEquip>> {
        self.cargo.borrow().clone()
    }
    pub fn cast_equip_2(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<CargoPodEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::CargoPod) {
            return Some(
                equip
                    .downcast::<CargoPodEquip>()
                    .expect("The equipment is not a cargo pod."),
            );
        }
        None
    }
}

impl Equip for CargoPodEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn destruct(&self) {
        self.empty_pod();
        crate::common::external_equip_destroy(self);
        crate::common::attached_equip_destruct(self);
    }
    fn is_lootable(&self) -> bool {
        let cargo = self.cargo.borrow().clone();
        cargo.is_some_and(|cargo| cargo.get_count() > 0)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        crate::common::attached_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn destroy(&self) {
        crate::common::external_equip_destroy(self);
    }
    fn get_hit_points(&self) -> f32 {
        crate::common::attached_equip_get_hit_points(self)
    }
    fn set_hit_points(&self, hit_points: f32) {
        crate::common::attached_equip_set_hit_points(self, hit_points)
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

impl ExternalEquip for CargoPodEquip {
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
        crate::common::attached_equip_connect(self, hardpoint)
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

impl AttachedEquip for CargoPodEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}
