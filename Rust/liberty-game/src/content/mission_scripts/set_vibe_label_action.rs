use crate::common::IdString;
use crate::content::ControlledObject;
use crate::content::MissionSolar;
use crate::content::NpcShip;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SetVibeLabelAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub first_label: Cell<IdString>,
    pub second_label: Cell<IdString>,
    pub min: Cell<f32>,
    pub max: Cell<f32>,
}

impl SetVibeLabelAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            first_label: Cell::new(IdString::new()),
            second_label: Cell::new(IdString::new()),
            min: Cell::new(0.0),
            max: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl TriggerAction for SetVibeLabelAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut first_label = self.first_label.get();
        first_label.copy_from(Some(&ini.get_string(0)));
        self.first_label.set(first_label);

        let mut second_label = self.second_label.get();
        second_label.copy_from(Some(&ini.get_string(1)));
        self.second_label.set(second_label);

        let mission = self.base.mission();
        self.min
            .set(TriggerActionBase::read_reputation_value(ini, 2, &mission));
        self.max.set(self.min.get());
        if !ini.is_empty(3) {
            self.max
                .set(TriggerActionBase::read_reputation_value(ini, 3, &mission));
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let first_label = self.first_label.get().id;
        let second_label = self.second_label.get().id;
        let ships: Vec<Rc<NpcShip>> = mission
            .mission_base()
            .npc_ships
            .borrow()
            .values()
            .cloned()
            .collect();
        let solars: Vec<Rc<dyn MissionSolar>> = mission.mission_base().solars.borrow().clone();
        for ship in &ships {
            if !ship.has_label(first_label) {
                continue;
            }
            for target in &ships {
                if target.has_label(second_label)
                    && ship.get_id().is_valid()
                    && target.get_id().is_valid()
                {
                    mission.set_vibe(
                        ship.get_id(),
                        target.get_id(),
                        self.min.get(),
                        self.max.get(),
                    );
                }
            }
            for solar in &solars {
                if solar.has_label(second_label)
                    && ship.get_id().is_valid()
                    && solar.mission_solar_base().id.get().is_valid()
                {
                    mission.set_vibe(
                        ship.get_id(),
                        solar.mission_solar_base().id.get(),
                        self.min.get(),
                        self.max.get(),
                    );
                }
            }
        }
        for solar in &solars {
            if !solar.has_label(first_label) {
                continue;
            }
            for target in &ships {
                if target.has_label(second_label)
                    && solar.mission_solar_base().id.get().is_valid()
                    && target.get_id().is_valid()
                {
                    mission.set_vibe(
                        solar.mission_solar_base().id.get(),
                        target.get_id(),
                        self.min.get(),
                        self.max.get(),
                    );
                }
            }
        }
    }
}
