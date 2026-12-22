use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeLauncher;
use crate::common::ArchetypeMine;
use crate::common::ArchetypeMineDropper;
use crate::common::AttachedEquip;
use crate::common::AttachedEquipBase;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipStatus;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::ExternalEquip;
use crate::common::ExternalEquipBase;
use crate::common::FireResult;
use crate::common::GameObject;
use crate::common::LauncherEquip;
use crate::common::LauncherEquipBase;
use crate::common::Ship;
use crate::common::UpdateLevel;
use crate::common::equipment_archetype_as;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct MineDropperEquip {
    pub this: Weak<Self>,
    pub base: LauncherEquipBase,
}

impl MineDropperEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeMineDropper>,
        temporary: bool,
    ) -> Rc<Self> {
        let launcher: Rc<dyn ArchetypeLauncher> = archetype.clone();
        let base = LauncherEquipBase::new(EquipType::MineDropper, owner, id, &launcher, temporary);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn mine_archetype(&self) -> Option<Rc<ArchetypeMine>> {
        self.launcher_equip_base()
            .projectile
            .as_ref()
            .map(|projectile| {
                let projectile: Rc<dyn ArchetypeEquipment> = projectile.clone();
                equipment_archetype_as::<ArchetypeMine>(&projectile)
            })
    }
}

impl Equip for MineDropperEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn is_destroyed(&self) -> bool {
        crate::common::external_equip_is_destroyed(self)
    }
    fn destruct(&self) {
        crate::common::launcher_equip_destruct(self)
    }
    fn is_disabled(&self) -> bool {
        crate::common::launcher_equip_is_disabled(self)
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        crate::common::launcher_equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::external_equip_get_equipment_item(self, item)
    }
    fn get_status(&self, status: &mut EquipStatus) {
        crate::common::launcher_equip_get_status(self, status)
    }
    fn destroy(&self) {
        crate::common::external_equip_destroy(self)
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

impl ExternalEquip for MineDropperEquip {
    fn external_equip_base(&self) -> &ExternalEquipBase {
        &self.base.base.base
    }
    fn external_equip_rc(&self) -> Rc<dyn ExternalEquip> {
        self.rc()
    }
    fn is_connected(&self) -> bool {
        crate::common::attached_equip_is_connected(self)
    }
    fn connect(&self, hardpoint: &str) -> bool {
        crate::common::launcher_equip_connect(self, hardpoint)
    }
    fn disconnect(&self) {
        crate::common::launcher_equip_disconnect(self)
    }
    fn get_velocity(&self, velocity: &mut Vector) -> bool {
        crate::common::attached_equip_get_velocity(self, velocity)
    }
    fn get_center_of_mass(&self, center: &mut Vector) -> bool {
        crate::common::attached_equip_get_center_of_mass(self, center)
    }
}

impl AttachedEquip for MineDropperEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}

impl LauncherEquip for MineDropperEquip {
    fn launcher_equip_base(&self) -> &LauncherEquipBase {
        &self.base
    }
    fn launcher_equip_rc(&self) -> Rc<dyn LauncherEquip> {
        self.rc()
    }
    fn can_fire(&self, target: Vector) -> FireResult {
        let result = crate::common::launcher_equip_can_fire(self, target);
        if result != FireResult::Success {
            return result;
        }
        let owner: Rc<dyn GameObject> = self.get_owner();
        if let Some(ship) = owner.downcast::<Ship>()
            && ship.is_cruise_active()
        {
            return FireResult::CruiseActive;
        }
        FireResult::Success
    }
}
