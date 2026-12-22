use crate::common::ArchetypeClassType;
use crate::common::ArchetypeEquipment;
use crate::common::ReadOnlySpaceObjectCargoEnumerator;
use crate::common::ReadOnlySpaceObjectCargoEnumeratorBase;
use crate::common::ai::HullHelper;
use crate::common::ai::PilotState;
use crate::common::ai::PotionHelper;
use crate::common::ai::ShieldHelper;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RepairManager {
    pub this: Weak<Self>,
    pub base: ReadOnlySpaceObjectCargoEnumeratorBase,
    pub pilot: Weak<PilotState>,
    pub hull: Rc<HullHelper>,
    pub shield: Rc<ShieldHelper>,
    pub time_since_cargo_count: Cell<f32>,
}

impl RepairManager {
    pub const CARGO_COUNT_INTERVAL: f32 = 3.0;
    pub fn new(pilot: Weak<PilotState>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ReadOnlySpaceObjectCargoEnumeratorBase::new(),
            pilot,
            hull: HullHelper::new(),
            shield: ShieldHelper::new(),
            time_since_cargo_count: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pilot(&self) -> Rc<PilotState> {
        self.pilot.upgrade().expect("The pilot is gone.")
    }
    pub fn initialize(&self) {
        self.time_since_cargo_count.set(0.0);
        self.hull.base.count.set(0);
        self.shield.base.count.set(0);
        self.pilot()
            .required_ship()
            .enumerate_cargo(&(self.rc() as Rc<dyn ReadOnlySpaceObjectCargoEnumerator>));
    }
    pub fn update(&self, delta_time: f32) {
        self.time_since_cargo_count
            .set(self.time_since_cargo_count.get() + delta_time);
        if self.time_since_cargo_count.get() > Self::CARGO_COUNT_INTERVAL {
            self.time_since_cargo_count.set(0.0);
            self.hull.base.count.set(0);
            self.shield.base.count.set(0);
            self.pilot()
                .required_ship()
                .enumerate_cargo(&(self.rc() as Rc<dyn ReadOnlySpaceObjectCargoEnumerator>));
        }
        self.hull.update(delta_time, &self.pilot().required_ship());
        self.shield
            .update(delta_time, &self.pilot().required_ship());
    }
    pub fn set_personality(&self) {
        let personality = PilotState::get_personality_source(&self.pilot())
            .personality
            .clone();
        self.hull
            .base
            .pre_delay
            .set(personality.repair.use_hull_repair_pre_delay.get());
        self.hull
            .base
            .post_delay
            .set(personality.repair.use_hull_repair_post_delay.get());
        self.hull
            .base
            .at_damage_percent
            .set(personality.repair.use_hull_repair_at_damage_percent.get());
        self.shield
            .base
            .pre_delay
            .set(personality.repair.use_shield_repair_pre_delay.get());
        self.shield
            .base
            .post_delay
            .set(personality.repair.use_shield_repair_post_delay.get());
        self.shield
            .base
            .at_damage_percent
            .set(personality.repair.use_shield_repair_at_damage_percent.get());
    }
}

impl ReadOnlySpaceObjectCargoEnumerator for RepairManager {
    fn read_only_space_object_cargo_enumerator_base(
        &self,
    ) -> &ReadOnlySpaceObjectCargoEnumeratorBase {
        &self.base
    }
    fn read_only_space_object_cargo_enumerator_rc(
        &self,
    ) -> Rc<dyn ReadOnlySpaceObjectCargoEnumerator> {
        self.rc()
    }
    fn cargo(&self, id: u16, archetype: &Rc<dyn ArchetypeEquipment>, count: u32) -> bool {
        let r#type = archetype.get_class_type();
        if r#type == ArchetypeClassType::RepairKit {
            self.hull.base.cargo_id.set(id);
            self.hull
                .base
                .count
                .set(self.hull.base.count.get().wrapping_add(count as i32));
        } else if r#type == ArchetypeClassType::ShieldBattery {
            self.shield.base.cargo_id.set(id);
            self.shield
                .base
                .count
                .set(self.shield.base.count.get().wrapping_add(count as i32));
        }
        true
    }
}
