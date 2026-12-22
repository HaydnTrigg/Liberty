use crate::common::FormattedText;
use crate::common::StringId;
use crate::content::IReferenceCounted;
use crate::content::KillableSolar;
use crate::content::NpcNames;
use crate::content::NpcReputationInfo;
use crate::content::SolarKind;
use crate::content::encounters::BattleShipSpawner;
use crate::content::encounters::BattleShipSpawnerBase;
use crate::content::encounters::EncounterDescription;
use crate::content::encounters::EncounterDescriptionBase;
use crate::content::encounters::EncounterKind;
use crate::content::encounters::EncounterPartKind;
use crate::content::encounters::EncounterShipGroups;
use crate::content::encounters::EncounterSpawner;
use crate::content::encounters::EncounterSpawnerBase;
use crate::content::encounters::EncounterTextParameter;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::encounters::MainBattleSolarSpawner;
use crate::content::encounters::PreBattleSpawner;
use crate::content::random_missions::FactionNames;
use crate::content::random_missions::VignetteCriticalLoot;
use crate::content::random_missions::VignetteTables;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct BattleEncounterDescription {
    pub this: Weak<Self>,
    pub base: EncounterDescriptionBase,
    pub spawner: Rc<dyn EncounterSpawner>,
    pub pre_battle: Rc<PreBattleSpawner>,
    pub main_solars: Rc<MainBattleSolarSpawner>,
    pub main_battle: Rc<dyn BattleShipSpawner>,
    pub npc: Rc<NpcReputationInfo>,
}

impl BattleEncounterDescription {
    pub fn new(kind: EncounterKind) -> Rc<Self> {
        let spawner: Rc<dyn EncounterSpawner> = EncounterSpawnerBase::new_rc();
        let pre_battle = PreBattleSpawner::new();
        let main_solars = MainBattleSolarSpawner::new();
        let main_battle: Rc<dyn BattleShipSpawner> = BattleShipSpawnerBase::new_rc();
        let npc = NpcReputationInfo::new();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EncounterDescriptionBase::new(kind),
            spawner,
            pre_battle,
            main_solars,
            main_battle,
            npc,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn main_position(&self) -> Vector {
        if self.main_solars.base.active.get() {
            self.main_solars.position.get()
        } else {
            self.main_battle.battle_ship_spawner_base().position.get()
        }
    }
    pub fn release_names(&self) {
        if self.npc.name.string_id.get() == StringId::None
            && self.npc.call_sign.string_id.get() == StringId::None
        {
            return;
        }
        let mut named_ship_found = false;
        let mut keep_names = false;
        let pre_battle: Rc<dyn BattleShipSpawner> = self.pre_battle.clone();
        for spawner in [pre_battle, self.main_battle.clone()] {
            let groups = spawner
                .battle_ship_spawner_base()
                .groups
                .base
                .borrow()
                .clone();
            let mut group_index = 0;
            while !named_ship_found && group_index < groups.len() {
                let group = &groups[group_index];
                for ship in group.ships.borrow().iter() {
                    if ship.name.borrow().is_some() {
                        named_ship_found = true;
                        keep_names = group.spawned.get();
                        break;
                    }
                }
                group_index += 1;
            }
        }
        if named_ship_found && keep_names {
            return;
        }
        let names = FactionNames::require(self.npc.affiliation.get());
        let mut letter = StringId::None;
        let mut number = StringId::None;
        NpcNames::get_call_sign(&self.npc.call_sign, &mut letter, &mut number);
        if letter != StringId::None && number != StringId::None {
            names.release_name(letter, number, true);
        } else {
            let mut ship_name = StringId::None;
            NpcNames::get_large_ship_name(&self.npc.call_sign, &mut ship_name);
            if ship_name != StringId::None {
                names.release_large_ship_name(ship_name, true);
            }
        }
        let mut first_name = StringId::None;
        NpcNames::get_formation_designation(&self.npc.name, &mut first_name);
        let mut last_name = -1;
        NpcNames::get_formation_number(&self.npc.name, &mut last_name);
        names.release_formation(first_name, last_name, true);
    }
    pub fn count_loot(
        groups: &Rc<EncounterShipGroups>,
        loot: &mut Option<Rc<VignetteCriticalLoot>>,
        count: &mut i32,
    ) {
        let groups = groups.base.borrow().clone();
        for group in groups {
            let ships = group.ships.borrow().clone();
            for ship in ships {
                let parts = ship.parts.borrow().clone();
                for part in parts {
                    if part.kind.get() == EncounterPartKind::CriticalLoot {
                        *loot = Some(part.required_critical_loot());
                        *count = count.wrapping_add(part.base.loot.count.get() as i32);
                        if *count > 1 {
                            break;
                        }
                    }
                }
            }
        }
    }
}

impl EncounterDescription for BattleEncounterDescription {
    fn encounter_description_base(&self) -> &EncounterDescriptionBase {
        &self.base
    }
    fn encounter_description_rc(&self) -> Rc<dyn EncounterDescription> {
        self.rc()
    }
    fn destruct(&self) {
        self.release_names();
        self.npc.delete();
        self.main_battle.delete();
        self.main_solars.delete();
        self.pre_battle.delete();
        self.spawner.delete();
        crate::content::encounters::encounter_description_destruct(self);
    }
}

impl IEncounterTextParameters for BattleEncounterDescription {
    fn append_parameter(
        &self,
        parameter: EncounterTextParameter,
        text: &Rc<FormattedText>,
    ) -> bool {
        if crate::content::encounters::encounter_description_append_parameter(self, parameter, text)
        {
            return true;
        }
        match parameter {
            EncounterTextParameter::BigSolar => {
                let groups = self.main_solars.groups.borrow().clone();
                for group in groups {
                    if group.kind.get() == SolarKind::Big {
                        text.append_installation(group.solar().description_index.get());
                        return true;
                    }
                }
            }
            EncounterTextParameter::OtherSolar => {
                let mut count = 0;
                let mut solar: Option<Rc<KillableSolar>> = None;
                let groups = self.main_solars.groups.borrow().clone();
                for group in groups {
                    if group.kind.get() == SolarKind::Defensive
                        || group.kind.get() == SolarKind::KillableNeutral
                    {
                        let current = group.solar();
                        solar = Some(current.clone());
                        count += 1;
                        if count > 1 {
                            text.append_installation(
                                current.description_index.get().wrapping_add(1),
                            );
                            return true;
                        }
                    }
                }
                if let Some(solar) = solar {
                    text.append_installation(solar.description_index.get());
                    return true;
                }
            }
            EncounterTextParameter::CriticalLoot => {
                let mut loot: Option<Rc<VignetteCriticalLoot>> = None;
                let mut count = 0;
                Self::count_loot(&self.pre_battle.base.groups, &mut loot, &mut count);
                if count <= 1 {
                    Self::count_loot(
                        &self.main_battle.battle_ship_spawner_base().groups,
                        &mut loot,
                        &mut count,
                    );
                    if count <= 1 {
                        let groups = self.main_solars.groups.borrow().clone();
                        for group in groups {
                            let parts = group.parts.borrow().clone();
                            for part in parts {
                                if part.kind.get() == EncounterPartKind::CriticalLoot {
                                    loot = Some(part.required_critical_loot());
                                    count = count.wrapping_add(part.base.loot.count.get() as i32);
                                    if count > 1 {
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                let Some(loot) = loot else {
                    return false;
                };
                text.append_loot(loot.description_index.get());
                return true;
            }
            EncounterTextParameter::TargetFullName => {
                let mut letter = StringId::None;
                let mut number = StringId::None;
                NpcNames::get_call_sign(&self.npc.call_sign, &mut letter, &mut number);
                if letter != StringId::None && number != StringId::None {
                    text.append_string(letter);
                    text.append_string(number);
                    return true;
                }
                let mut ship_name = StringId::None;
                NpcNames::get_large_ship_name(&self.npc.call_sign, &mut ship_name);
                if ship_name != StringId::None {
                    text.append_string(
                        FactionNames::require(self.npc.affiliation.get())
                            .large_ship_designation
                            .get(),
                    );
                    text.append_string(ship_name);
                    return true;
                }
            }
            EncounterTextParameter::TargetZone => {
                let position = if self.pre_battle.encounter_spawner_base().active.get() {
                    self.pre_battle.base.position.get()
                } else if self.main_battle.encounter_spawner_base().active.get() {
                    self.main_battle.battle_ship_spawner_base().position.get()
                } else {
                    self.main_solars.position.get()
                };
                text.append_zone_id(VignetteTables::get_vignette_zone(
                    &self.required_system(),
                    position,
                ));
                return true;
            }
            _ => {}
        }
        false
    }
}

impl IReferenceCounted for BattleEncounterDescription {
    fn reference_count(&self) -> i32 {
        crate::content::encounters::encounter_description_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::encounters::encounter_description_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::encounters::encounter_description_delete(self)
    }
}
