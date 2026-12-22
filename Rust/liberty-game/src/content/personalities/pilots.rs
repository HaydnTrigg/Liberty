use crate::common::ICopyFrom;
use crate::common::IdString;
use crate::common::IniFields;
use crate::content::ContentModule;
use crate::content::personalities::PersonalityBlocks;
use crate::content::personalities::PilotRecord;
use crate::server::ShipAiPersonality;
use crate::server::ShipAiPersonalityBuzzHeadTowardUse;
use crate::server::ShipAiPersonalityBuzzPassByUse;
use crate::server::ShipAiPersonalityCountermeasureUse;
use crate::server::ShipAiPersonalityDamageReactionSettings;
use crate::server::ShipAiPersonalityEngineKillUse;
use crate::server::ShipAiPersonalityEvadeBreakUse;
use crate::server::ShipAiPersonalityEvadeDodgeUse;
use crate::server::ShipAiPersonalityFormationUse;
use crate::server::ShipAiPersonalityGunUse;
use crate::server::ShipAiPersonalityJobSettings;
use crate::server::ShipAiPersonalityMineUse;
use crate::server::ShipAiPersonalityMissileReactionSettings;
use crate::server::ShipAiPersonalityMissileUse;
use crate::server::ShipAiPersonalityRepairUse;
use crate::server::ShipAiPersonalityStrafeUse;
use crate::server::ShipAiPersonalityTrailUse;
use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static PILOTS_PILOT_FIELDS: Rc<IniFields<Rc<PilotRecord>>> = Pilots::initial_pilot_fields();
}

pub struct Pilots;

impl Pilots {
    fn initial_pilot_fields() -> Rc<IniFields<Rc<PilotRecord>>> {
        IniFields::new()
            .with("evade_dodge_id", |record: &Rc<PilotRecord>, ini| {
                record.evade_dodge.set(IdString::from(ini.value().as_str()))
            })
            .with("evade_break_id", |record: &Rc<PilotRecord>, ini| {
                record.evade_break.set(IdString::from(ini.value().as_str()))
            })
            .with("buzz_head_toward_id", |record: &Rc<PilotRecord>, ini| {
                record
                    .buzz_head_toward
                    .set(IdString::from(ini.value().as_str()))
            })
            .with("buzz_pass_by_id", |record: &Rc<PilotRecord>, ini| {
                record
                    .buzz_pass_by
                    .set(IdString::from(ini.value().as_str()))
            })
            .with("trail_id", |record: &Rc<PilotRecord>, ini| {
                record.trail.set(IdString::from(ini.value().as_str()))
            })
            .with("strafe_id", |record: &Rc<PilotRecord>, ini| {
                record.strafe.set(IdString::from(ini.value().as_str()))
            })
            .with("engine_kill_id", |record: &Rc<PilotRecord>, ini| {
                record.engine_kill.set(IdString::from(ini.value().as_str()))
            })
            .with("repair_id", |record: &Rc<PilotRecord>, ini| {
                record.repair.set(IdString::from(ini.value().as_str()))
            })
            .with("gun_id", |record: &Rc<PilotRecord>, ini| {
                record.gun.set(IdString::from(ini.value().as_str()))
            })
            .with("mine_id", |record: &Rc<PilotRecord>, ini| {
                record.mine.set(IdString::from(ini.value().as_str()))
            })
            .with("missile_id", |record: &Rc<PilotRecord>, ini| {
                record.missile.set(IdString::from(ini.value().as_str()))
            })
            .with("damage_reaction_id", |record: &Rc<PilotRecord>, ini| {
                record
                    .damage_reaction
                    .set(IdString::from(ini.value().as_str()))
            })
            .with("missile_reaction_id", |record: &Rc<PilotRecord>, ini| {
                record
                    .missile_reaction
                    .set(IdString::from(ini.value().as_str()))
            })
            .with("countermeasure_id", |record: &Rc<PilotRecord>, ini| {
                record
                    .countermeasure
                    .set(IdString::from(ini.value().as_str()))
            })
            .with("formation_id", |record: &Rc<PilotRecord>, ini| {
                record.formation.set(IdString::from(ini.value().as_str()))
            })
            .with("job_id", |record: &Rc<PilotRecord>, ini| {
                record.job.set(IdString::from(ini.value().as_str()))
            })
    }
    fn pilot_fields() -> Rc<IniFields<Rc<PilotRecord>>> {
        PILOTS_PILOT_FIELDS.with(Clone::clone)
    }
    pub fn clear() {
        let module = ContentModule::current();
        module.evade_dodge_blocks.borrow_mut().clear();
        module.evade_break_blocks.borrow_mut().clear();
        module.buzz_head_toward_blocks.borrow_mut().clear();
        module.buzz_pass_by_blocks.borrow_mut().clear();
        module.trail_blocks.borrow_mut().clear();
        module.strafe_blocks.borrow_mut().clear();
        module.engine_kill_blocks.borrow_mut().clear();
        module.repair_blocks.borrow_mut().clear();
        module.gun_blocks.borrow_mut().clear();
        module.mine_blocks.borrow_mut().clear();
        module.missile_blocks.borrow_mut().clear();
        module.damage_reaction_blocks.borrow_mut().clear();
        module.missile_reaction_blocks.borrow_mut().clear();
        module.countermeasure_blocks.borrow_mut().clear();
        module.formation_blocks.borrow_mut().clear();
        module.job_blocks.borrow_mut().clear();
        module.pilots.borrow_mut().clear();
    }
    pub fn load(ini: &mut IniReader) {
        let module = ContentModule::current();
        while ini.read_header() {
            if ini.is_header("EvadeDodgeBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_evade_dodge_block,
                    ShipAiPersonalityEvadeDodgeUse::new,
                    &module.evade_dodge_blocks,
                );
            } else if ini.is_header("EvadeBreakBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_evade_break_block,
                    ShipAiPersonalityEvadeBreakUse::new,
                    &module.evade_break_blocks,
                );
            } else if ini.is_header("BuzzHeadTowardBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_buzz_head_toward_block,
                    ShipAiPersonalityBuzzHeadTowardUse::new,
                    &module.buzz_head_toward_blocks,
                );
            } else if ini.is_header("BuzzPassByBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_buzz_pass_by_block,
                    ShipAiPersonalityBuzzPassByUse::new,
                    &module.buzz_pass_by_blocks,
                );
            } else if ini.is_header("TrailBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_trail_block,
                    ShipAiPersonalityTrailUse::new,
                    &module.trail_blocks,
                );
            } else if ini.is_header("StrafeBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_strafe_block,
                    ShipAiPersonalityStrafeUse::new,
                    &module.strafe_blocks,
                );
            } else if ini.is_header("EngineKillBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_engine_kill_block,
                    ShipAiPersonalityEngineKillUse::new,
                    &module.engine_kill_blocks,
                );
            } else if ini.is_header("RepairBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_repair_block,
                    ShipAiPersonalityRepairUse::new,
                    &module.repair_blocks,
                );
            } else if ini.is_header("GunBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_gun_block,
                    ShipAiPersonalityGunUse::new,
                    &module.gun_blocks,
                );
            } else if ini.is_header("MineBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_mine_block,
                    ShipAiPersonalityMineUse::new,
                    &module.mine_blocks,
                );
            } else if ini.is_header("MissileBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_missile_block,
                    ShipAiPersonalityMissileUse::new,
                    &module.missile_blocks,
                );
            } else if ini.is_header("DamageReactionBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_damage_reaction_block,
                    ShipAiPersonalityDamageReactionSettings::new,
                    &module.damage_reaction_blocks,
                );
            } else if ini.is_header("MissileReactionBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_missile_reaction_block,
                    ShipAiPersonalityMissileReactionSettings::new,
                    &module.missile_reaction_blocks,
                );
            } else if ini.is_header("CountermeasureBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_countermeasure_block,
                    ShipAiPersonalityCountermeasureUse::new,
                    &module.countermeasure_blocks,
                );
            } else if ini.is_header("FormationBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_formation_block,
                    ShipAiPersonalityFormationUse::new,
                    &module.formation_blocks,
                );
            } else if ini.is_header("JobBlock") {
                Self::load_block(
                    ini,
                    &PersonalityBlocks::read_job_block,
                    ShipAiPersonalityJobSettings::new,
                    &module.job_blocks,
                );
            } else if ini.is_header("Pilot") {
                Self::read_pilot(ini);
            }
        }
    }
    pub fn load_personality(pilot: u32, personality: &Rc<ShipAiPersonality>) -> bool {
        let module = ContentModule::current();
        let Some(record) = module.pilots.borrow().get(&pilot).cloned() else {
            return false;
        };
        Self::apply_block(
            record.evade_dodge.get(),
            &module.evade_dodge_blocks.borrow(),
            &personality.evade_dodge,
        );
        Self::apply_block(
            record.evade_break.get(),
            &module.evade_break_blocks.borrow(),
            &personality.evade_break,
        );
        Self::apply_block(
            record.buzz_head_toward.get(),
            &module.buzz_head_toward_blocks.borrow(),
            &personality.buzz_head_toward,
        );
        Self::apply_block(
            record.buzz_pass_by.get(),
            &module.buzz_pass_by_blocks.borrow(),
            &personality.buzz_pass_by,
        );
        Self::apply_block(
            record.trail.get(),
            &module.trail_blocks.borrow(),
            &personality.trail,
        );
        Self::apply_block(
            record.strafe.get(),
            &module.strafe_blocks.borrow(),
            &personality.strafe,
        );
        Self::apply_block(
            record.engine_kill.get(),
            &module.engine_kill_blocks.borrow(),
            &personality.engine_kill,
        );
        Self::apply_block(
            record.repair.get(),
            &module.repair_blocks.borrow(),
            &personality.repair,
        );
        Self::apply_block(
            record.gun.get(),
            &module.gun_blocks.borrow(),
            &personality.gun,
        );
        Self::apply_block(
            record.mine.get(),
            &module.mine_blocks.borrow(),
            &personality.mine,
        );
        Self::apply_block(
            record.missile.get(),
            &module.missile_blocks.borrow(),
            &personality.missile,
        );
        Self::apply_block(
            record.damage_reaction.get(),
            &module.damage_reaction_blocks.borrow(),
            &personality.damage_reaction,
        );
        Self::apply_block(
            record.missile_reaction.get(),
            &module.missile_reaction_blocks.borrow(),
            &personality.missile_reaction,
        );
        Self::apply_block(
            record.countermeasure.get(),
            &module.countermeasure_blocks.borrow(),
            &personality.countermeasure,
        );
        Self::apply_block(
            record.formation.get(),
            &module.formation_blocks.borrow(),
            &personality.formation,
        );
        if !record.job.get().is_empty() {
            if !record.inherit.get().is_empty() {
                let parent = module
                    .pilots
                    .borrow()
                    .get(&record.inherit.get().id)
                    .cloned();
                if let Some(parent) = parent {
                    Self::apply_job_block(parent.job.get(), personality);
                }
            }
            Self::apply_job_block(record.job.get(), personality);
        }
        true
    }
    pub fn apply(pilot: IdString, job: IdString, personality: &Rc<ShipAiPersonality>) {
        if !Self::load_personality(pilot.id, personality) {
            return;
        }
        if !job.is_empty() {
            Self::apply_job_block(job, personality);
        }
    }
    pub fn census_ids() -> Vec<u32> {
        let mut ids: Vec<u32> = ContentModule::current()
            .pilots
            .borrow()
            .keys()
            .copied()
            .collect();
        ids.sort();
        ids
    }
    pub fn load_block<T: 'static>(
        ini: &mut IniReader,
        read: &dyn Fn(&mut IniReader, &T, &mut IdString),
        make: impl FnOnce() -> T,
        blocks: &RefCell<IndexMap<u32, T>>,
    ) {
        let block = make();
        let mut nickname = IdString::new();
        read(ini, &block, &mut nickname);
        if !nickname.is_empty() {
            blocks.borrow_mut().entry(nickname.id).or_insert(block);
        }
    }
    pub fn inherit_block(block: &mut IdString, parent: IdString) {
        if !parent.is_empty() {
            *block = parent;
        }
    }
    fn inherit_cell(block: &Cell<IdString>, parent: IdString) {
        let mut value = block.get();
        Self::inherit_block(&mut value, parent);
        block.set(value);
    }
    pub fn read_pilot(ini: &mut IniReader) {
        let module = ContentModule::current();
        let record = PilotRecord::new();
        let mut nickname = IdString::new();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = IdString::from(ini.value().as_str());
            } else if ini.is_value("inherit") {
                record.inherit.set(IdString::from(ini.value().as_str()));
                if record.inherit.get().is_empty() {
                    continue;
                }
                let parent = module
                    .pilots
                    .borrow()
                    .get(&record.inherit.get().id)
                    .cloned();
                if let Some(parent) = parent {
                    Self::inherit_cell(&record.evade_dodge, parent.evade_dodge.get());
                    Self::inherit_cell(&record.evade_break, parent.evade_break.get());
                    Self::inherit_cell(&record.buzz_head_toward, parent.buzz_head_toward.get());
                    Self::inherit_cell(&record.buzz_pass_by, parent.buzz_pass_by.get());
                    Self::inherit_cell(&record.trail, parent.trail.get());
                    Self::inherit_cell(&record.strafe, parent.strafe.get());
                    Self::inherit_cell(&record.engine_kill, parent.engine_kill.get());
                    Self::inherit_cell(&record.repair, parent.repair.get());
                    Self::inherit_cell(&record.gun, parent.gun.get());
                    Self::inherit_cell(&record.mine, parent.mine.get());
                    Self::inherit_cell(&record.missile, parent.missile.get());
                    Self::inherit_cell(&record.damage_reaction, parent.damage_reaction.get());
                    Self::inherit_cell(&record.missile_reaction, parent.missile_reaction.get());
                    Self::inherit_cell(&record.countermeasure, parent.countermeasure.get());
                    Self::inherit_cell(&record.formation, parent.formation.get());
                    Self::inherit_cell(&record.job, parent.job.get());
                }
            } else {
                Self::pilot_fields().read(ini, &record);
            }
        }
        if !nickname.is_empty() {
            module
                .pilots
                .borrow_mut()
                .entry(nickname.id)
                .or_insert(record);
        }
    }
    pub fn apply_block<T: ICopyFrom<Rc<T>> + ?Sized + 'static>(
        nickname: IdString,
        blocks: &IndexMap<u32, Rc<T>>,
        block: &Rc<T>,
    ) {
        if !nickname.is_empty()
            && let Some(found) = blocks.get(&nickname.id)
        {
            block.copy_from(found);
        }
    }
    pub fn apply_job_block(job: IdString, personality: &Rc<ShipAiPersonality>) {
        if job.is_empty() {
            return;
        }
        let Some(block) = ContentModule::current()
            .job_blocks
            .borrow()
            .get(&job.id)
            .cloned()
        else {
            return;
        };
        let force = if block.force_attack_formation_used.get() {
            block.force_attack_formation.get()
        } else {
            personality.job.force_attack_formation.get()
        };
        personality.job.copy_from(&block);
        personality.job.force_attack_formation.set(force);
    }
}

pub type PilotsBlockReader<Block> = Rc<dyn Fn(&mut IniReader, &Block, &mut IdString)>;
