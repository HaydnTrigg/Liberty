use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquipment;
use crate::common::ArchetypeTractor;
use crate::common::Equip;
use crate::common::EquipBase;
use crate::common::EquipType;
use crate::common::EquipmentItem;
use crate::common::EquippedObject;
use crate::common::GameObject;
use crate::common::Hierarchy;
use crate::common::InternalEquip;
use crate::common::InternalEquipBase;
use crate::common::Loot;
use crate::common::ObjectId;
use crate::common::Ship;
use crate::common::SimpleObject;
use crate::common::TractorArm;
use crate::common::TractorFailureCode;
use crate::common::UpdateLevel;
use crate::common::equip_update;
use crate::common::equipment_archetype_as;
use crate::common::internal_equip_destruct;
use crate::common::notifications::Notification;
use crate::common::notifications::TractorRefusedNotification;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointInfo;
use liberty_engine::scene::IInstanceHandler;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TractorEquip {
    pub this: Weak<Self>,
    pub base: InternalEquipBase,
    pub source: Transform,
    pub arms: RefCell<Vec<Rc<TractorArm>>>,
}

impl TractorEquip {
    pub fn new(
        ship: &Rc<Ship>,
        id: u16,
        archetype: &Rc<ArchetypeTractor>,
        temporary: bool,
    ) -> Rc<Self> {
        let owner: Rc<dyn EquippedObject> = ship.clone();
        let equipment: Rc<dyn ArchetypeEquipment> = archetype.clone();
        let base = InternalEquipBase::new(EquipType::Tractor, &owner, id, &equipment, temporary);
        let mut source = Transform::identity();
        let mut hardpoint: Option<Rc<EngineInstance>> = None;
        let mut hardpoint_info = HardpointInfo::default();
        let instance = owner.engine_object_base().instance.borrow().clone();
        let source_hardpoint = ship
            .ship_archetype()
            .tractor_source_hardpoint
            .borrow()
            .value
            .clone();
        if Hierarchy::find_hardpoint_in_parent_space(
            instance.as_ref(),
            Some(&source_hardpoint),
            &mut hardpoint,
            &mut hardpoint_info,
        ) {
            source.orientation = hardpoint_info.orientation;
            source.translation = hardpoint_info.point;
        } else {
            source = Transform::identity();
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            source,
            arms: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn owning_ship(&self) -> Rc<Ship> {
        let owner: Rc<dyn GameObject> = self.get_owner();
        owner
            .downcast::<Ship>()
            .expect("The tractor's owner is not a ship.")
    }
    pub fn tractor_archetype(&self) -> Rc<ArchetypeTractor> {
        equipment_archetype_as::<ArchetypeTractor>(&self.equip_base().archetype)
    }
    pub fn cast(equip: Option<&Rc<dyn Equip>>) -> Option<Rc<TractorEquip>> {
        if let Some(equip) = equip.filter(|equip| equip.get_type() == EquipType::Tractor) {
            return Some(
                equip
                    .downcast::<TractorEquip>()
                    .expect("The equipment is not a tractor."),
            );
        }
        None
    }
    pub fn count_active_arms(&self) -> i32 {
        let mut count = 0;
        for arm in self.arms.borrow().iter() {
            if arm.is_on() {
                count += 1;
            }
        }
        count
    }
    pub fn add_target(&self, loot: Option<&Rc<Loot>>) -> TractorFailureCode {
        let code = self.verify_target(loot);
        if code != TractorFailureCode::Ok {
            let notification: Rc<dyn Notification> = TractorRefusedNotification::new(code);
            self.notify(&notification);
            return code;
        }
        let mut arm: Option<Rc<TractorArm>> = None;
        for candidate in self.arms.borrow().iter() {
            if !candidate.is_on() {
                arm = Some(candidate.clone());
                break;
            }
        }
        let arm = match arm {
            Some(arm) => arm,
            None => {
                let arm = TractorArm::new(self.rc());
                self.arms.borrow_mut().push(arm.clone());
                arm
            }
        };
        arm.set_target(loot);
        if !self.is_active() {
            self.activate(true);
        }
        code
    }
    pub fn remove_target(&self, id: ObjectId) {
        let mut count = 0;
        let arms = self.arms.borrow().clone();
        for arm in &arms {
            if arm.is_on() {
                let loot = arm.get_target();
                if loot.is_some_and(|loot| loot.get_id() == id) {
                    arm.turn_off();
                } else {
                    count += 1;
                }
            }
        }
        if count == 0 {
            self.activate(false);
        }
    }
    pub fn verify_target(&self, loot: Option<&Rc<Loot>>) -> TractorFailureCode {
        let Some(loot) = loot.filter(|loot| loot.units.get() != 0) else {
            return TractorFailureCode::NoTarget;
        };
        if !self.can_see_target(loot) {
            return TractorFailureCode::OutOfRange;
        }
        let ship = self.owning_ship();
        let volume = loot
            .required_contents()
            .archetype_equipment_base()
            .volume
            .get();
        if volume > 0.0 && ship.get_cargo_hold_remaining() < volume {
            return TractorFailureCode::NoCargoRoom;
        }
        match loot.required_contents().get_class_type() {
            ArchetypeClassType::RepairKit => {
                if ship.get_repair_kit_capacity_remaining() == 0 {
                    return TractorFailureCode::NoRepairKitRoom;
                }
            }
            ArchetypeClassType::ShieldBattery => {
                if ship.get_shield_battery_capacity_remaining() == 0 {
                    return TractorFailureCode::NoBatteryRoom;
                }
            }
            ArchetypeClassType::Munition
            | ArchetypeClassType::Mine
            | ArchetypeClassType::CounterMeasure
                if ship.get_ammo_capacity_remaining(&loot.required_contents()) == 0 =>
            {
                return TractorFailureCode::NoAmmoRoom;
            }
            _ => {}
        }
        TractorFailureCode::Ok
    }
    pub fn can_see_target(&self, loot: &Rc<Loot>) -> bool {
        let reach = loot.get_position() - self.get_source_position();
        let max_length = self.tractor_archetype().max_length.get();
        !(max_length != 0.0 && reach.magnitude_squared() > max_length * max_length)
    }
    pub fn get_source_position(&self) -> Vector {
        (self.get_owner().get_transform() * self.source).translation
    }
    pub fn get_range(&self) -> f32 {
        self.tractor_archetype().max_length.get()
    }
    pub fn get_tractor_arm(&self, id: ObjectId) -> Option<Rc<TractorArm>> {
        for arm in self.arms.borrow().iter() {
            let loot = arm.get_target();
            if loot.is_some_and(|loot| loot.get_id() == id) {
                return Some(arm.clone());
            }
        }
        None
    }
}

impl Equip for TractorEquip {
    fn equip_base(&self) -> &EquipBase {
        &self.base.base
    }
    fn equip_rc(&self) -> Rc<dyn Equip> {
        self.rc()
    }
    fn destruct(&self) {
        self.destroy();
        let arms = self.arms.borrow().clone();
        for arm in &arms {
            arm.delete();
        }
        internal_equip_destruct(self);
    }
    fn update(&self, delta: f32, level: UpdateLevel) -> bool {
        if self.is_functioning() {
            let mut count = 0;
            let arms = self.arms.borrow().clone();
            for arm in &arms {
                arm.update(delta);
                if arm.is_on() {
                    count += 1;
                }
            }
            if count == 0 {
                self.activate(false);
            }
        }
        equip_update(self, delta, level)
    }
    fn get_equipment_item(&self, item: &Rc<EquipmentItem>) -> bool {
        crate::common::internal_equip_get_equipment_item(self, item)
    }
}

impl InternalEquip for TractorEquip {
    fn internal_equip_base(&self) -> &InternalEquipBase {
        &self.base
    }
    fn internal_equip_rc(&self) -> Rc<dyn InternalEquip> {
        self.rc()
    }
}
