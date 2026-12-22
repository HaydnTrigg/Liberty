use crate::common::ArchetypeId;
use crate::common::ReputationGroupId;
use crate::common::WeightedVector;
use crate::content::ContentModule;
use crate::server::GameApi;
use crate::server::Reputations;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub type WeightedBonusLoot = (Rc<BonusLoot>, f32);

#[derive(Default)]
pub struct BonusLoot {
    pub this: Weak<Self>,
    pub archetype: Cell<ArchetypeId>,
    pub min_count: Cell<i32>,
    pub max_count: Cell<i32>,
    pub min_difficulty: Cell<f32>,
    pub max_difficulty: Cell<f32>,
}

impl BonusLoot {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            archetype: Cell::new(Default::default()),
            min_count: Cell::new(Default::default()),
            max_count: Cell::new(Default::default()),
            min_difficulty: Cell::new(Default::default()),
            max_difficulty: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pick(group: ReputationGroupId, difficulty: f32) -> Option<Rc<BonusLoot>> {
        let choices = WeightedVector::<Option<Rc<BonusLoot>>>::new();
        let module = ContentModule::current();
        let any = module.bonus_loot.borrow().get(&Self::any_group()).cloned();
        if let Some(any) = any {
            Self::add_choices(&choices, &any, difficulty);
        }
        let own = module.bonus_loot.borrow().get(&group).cloned();
        if let Some(own) = own {
            Self::add_choices(&choices, &own, difficulty);
        }
        let choice = choices.pick();
        if choice != -1 {
            choices.base.borrow()[choice as usize].0.clone()
        } else {
            None
        }
    }
    pub fn get_chance() -> f32 {
        ContentModule::current().bonus_loot_chance.get()
    }
    pub fn read(ini: &mut IniReader) {
        while ini.read_header() {
            if ini.is_header("Global") {
                while ini.read_value() {
                    if ini.is_value("BonusLootDropChance") {
                        let chance = ini.get_float(0);
                        let module = ContentModule::current();
                        if chance > 0.0 && chance.partial_cmp(&1.0).is_none_or(Ordering::is_ge) {
                            module.bonus_loot_chance.set(1.0);
                        } else if chance.partial_cmp(&0.0).is_none_or(Ordering::is_le) {
                            module.bonus_loot_chance.set(0.0);
                        } else {
                            module.bonus_loot_chance.set(chance);
                        }
                    }
                }
            } else if ini.is_header("RMBonusLoot") {
                Self::read_block(ini);
            }
        }
    }
    pub fn census() -> BTreeMap<ReputationGroupId, Vec<WeightedBonusLoot>> {
        ContentModule::current().bonus_loot.borrow().clone()
    }
    fn any_group() -> ReputationGroupId {
        ReputationGroupId::none()
    }
    fn read_block(ini: &mut IniReader) {
        let loot = BonusLoot::new();
        let mut weight = 0.0f32;
        let mut groups: Vec<ReputationGroupId> = Vec::new();
        let add_group = |groups: &mut Vec<ReputationGroupId>, group: ReputationGroupId| {
            if !groups.contains(&group) {
                groups.push(group);
            }
        };
        while ini.read_value() {
            if ini.is_value("archetype") {
                let mut archetype = loot.archetype.get();
                GameApi::get_equipment_id(&mut archetype, Some(&ini.get_string(0)));
                loot.archetype.set(archetype);
            } else if ini.is_value("num_to_drop") {
                loot.min_count.set(ini.get_int(0));
                loot.max_count.set(if ini.is_empty(1) {
                    loot.min_count.get()
                } else {
                    ini.get_int(1)
                });
            } else if ini.is_value("faction") {
                if eq_ignore_case(&ini.get_string(0), "all") {
                    add_group(&mut groups, Self::any_group());
                } else {
                    let mut value_index: u32 = 0;
                    while !ini.is_empty(value_index) {
                        let mut group = ReputationGroupId::default();
                        Reputations::get_reputation_group(
                            &mut group,
                            Some(&ini.get_string(value_index)),
                        );
                        add_group(&mut groups, group);
                        value_index += 1;
                    }
                }
            } else if ini.is_value("difficulty_range") {
                loot.min_difficulty.set(ini.get_float(0));
                loot.max_difficulty.set(ini.get_float(1));
            } else if ini.is_value("weight") {
                weight = ini.get_int(0) as f32;
            }
        }
        let module = ContentModule::current();
        let mut bonus_loot = module.bonus_loot.borrow_mut();
        for group in groups {
            bonus_loot
                .entry(group)
                .or_default()
                .push((loot.clone(), weight));
        }
    }
    fn add_choices(
        choices: &Rc<WeightedVector<Option<Rc<BonusLoot>>>>,
        loots: &[WeightedBonusLoot],
        difficulty: f32,
    ) {
        for (loot, weight) in loots {
            if loot.min_difficulty.get() <= difficulty && difficulty <= loot.max_difficulty.get() {
                choices
                    .base
                    .borrow_mut()
                    .push((Some(loot.clone()), *weight));
            }
        }
    }
}
