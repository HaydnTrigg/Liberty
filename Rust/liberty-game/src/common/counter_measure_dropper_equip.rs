use crate::common::ArchetypeCounterMeasure;
use crate::common::ArchetypeCounterMeasureDropper;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeLauncher;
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
use crate::common::LauncherEquip;
use crate::common::LauncherEquipBase;
use crate::common::ObjectType;
use crate::common::ScannerEquip;
use crate::common::SpaceObject;
use crate::common::UpdateLevel;
use crate::common::equipment_archetype_as;
use crate::common::notifications::CountermeasureAutoFireNotification;
use crate::common::notifications::Notification;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct CounterMeasureDropperEquip {
    pub this: Weak<Self>,
    pub base: LauncherEquipBase,
}

impl CounterMeasureDropperEquip {
    pub fn new(
        owner: &Rc<dyn EquippedObject>,
        id: u16,
        archetype: &Rc<ArchetypeCounterMeasureDropper>,
        temporary: bool,
    ) -> Rc<Self> {
        let launcher: Rc<dyn ArchetypeLauncher> = archetype.clone();
        let base = LauncherEquipBase::new(
            EquipType::CountermeasureDropper,
            owner,
            id,
            &launcher,
            temporary,
        );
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
    pub fn counter_measure_archetype(&self) -> Option<Rc<ArchetypeCounterMeasure>> {
        self.launcher_equip_base()
            .projectile
            .as_ref()
            .map(|projectile| {
                let projectile: Rc<dyn ArchetypeEquipment> = projectile.clone();
                equipment_archetype_as::<ArchetypeCounterMeasure>(&projectile)
            })
    }
    pub fn counter_measure_dropper_archetype(&self) -> Rc<ArchetypeCounterMeasureDropper> {
        equipment_archetype_as::<ArchetypeCounterMeasureDropper>(&self.equip_base().archetype)
    }
}

impl Equip for CounterMeasureDropperEquip {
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
        if self.is_functioning()
            && level != UpdateLevel::Dumb
            && self
                .counter_measure_dropper_archetype()
                .ai_range_squared
                .get()
                > 0.0
        {
            let owner = self.get_owner();
            let scanner = owner
                .equipped_object_base()
                .equip_manager
                .find_first(EquipType::Scanner)
                .map(|scanner| {
                    scanner
                        .downcast::<ScannerEquip>()
                        .expect("The equipment is not a scanner.")
                });
            let mut scan_index = 0;
            while let Some(scanner) = scanner
                .as_ref()
                .filter(|scanner| scan_index < scanner.scan_list.count.get())
            {
                let index = scan_index;
                scan_index += 1;
                let Some(object) = scanner.scan_list.objects[index as usize].get() else {
                    continue;
                };
                let mut r#type = ObjectType::None;
                object.query_object_type(&mut r#type);
                if r#type != ObjectType::Guided {
                    continue;
                }
                let mut target: Option<Rc<dyn SpaceObject>> = None;
                object.get_target(&mut target);
                if target
                    .is_some_and(|target| target.get_id() == owner.simple_object_base().id.get())
                {
                    let mut center = Vector::default();
                    self.get_center_of_mass(&mut center);
                    if (object.get_position() - center).magnitude_squared()
                        < self
                            .counter_measure_dropper_archetype()
                            .ai_range_squared
                            .get()
                    {
                        let notification: Rc<dyn Notification> =
                            CountermeasureAutoFireNotification::new();
                        self.notify(&notification);
                        break;
                    }
                }
            }
        }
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

impl ExternalEquip for CounterMeasureDropperEquip {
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

impl AttachedEquip for CounterMeasureDropperEquip {
    fn attached_equip_base(&self) -> &AttachedEquipBase {
        &self.base.base
    }
    fn attached_equip_rc(&self) -> Rc<dyn AttachedEquip> {
        self.rc()
    }
}

impl LauncherEquip for CounterMeasureDropperEquip {
    fn launcher_equip_base(&self) -> &LauncherEquipBase {
        &self.base
    }
    fn launcher_equip_rc(&self) -> Rc<dyn LauncherEquip> {
        self.rc()
    }
}
