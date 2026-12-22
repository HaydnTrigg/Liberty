use crate::common::ArchetypeNameValue;
use crate::content::encounters::EncounterCommEvent;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static ENCOUNTER_COMM_EVENT_NAMES_ALL: RefCell<Vec<Rc<ArchetypeNameValue<EncounterCommEvent>>>> = RefCell::new(EncounterCommEventNames::initial_all());
}

pub struct EncounterCommEventNames;

impl EncounterCommEventNames {
    fn initial_all() -> Vec<Rc<ArchetypeNameValue<EncounterCommEvent>>> {
        vec![
            ArchetypeNameValue::new_value(Some("NONE"), EncounterCommEvent::None),
            ArchetypeNameValue::new_value(
                Some("IN_SPACE_IN_SYSTEM"),
                EncounterCommEvent::InSpaceInSystem,
            ),
            ArchetypeNameValue::new_value(
                Some("IN_SPACE_NOT_IN_SYSTEM"),
                EncounterCommEvent::InSpaceNotInSystem,
            ),
            ArchetypeNameValue::new_value(
                Some("LEFT_COMBAT_AREA"),
                EncounterCommEvent::LeftCombatArea,
            ),
            ArchetypeNameValue::new_value(
                Some("REENTERED_COMBAT_AREA"),
                EncounterCommEvent::ReenteredCombatArea,
            ),
            ArchetypeNameValue::new_value(
                Some("GLOBAL_SUCCESS"),
                EncounterCommEvent::GlobalSuccess,
            ),
            ArchetypeNameValue::new_value(
                Some("GLOBAL_FAIL_COMBAT_RANGE"),
                EncounterCommEvent::GlobalFailCombatRange,
            ),
            ArchetypeNameValue::new_value(
                Some("GLOBAL_FAIL_DESTROYED_CRITICAL_LOOT"),
                EncounterCommEvent::GlobalFailDestroyedCriticalLoot,
            ),
            ArchetypeNameValue::new_value(
                Some("GLOBAL_FAIL_OTHER"),
                EncounterCommEvent::GlobalFailOther,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYER_IN_PRE_BATTLE_SPAWN_RANGE"),
                EncounterCommEvent::PlayerInPreBattleSpawnRange,
            ),
            ArchetypeNameValue::new_value(
                Some("SUCCESS_KILLED_ALL_GOING_TO_MAIN"),
                EncounterCommEvent::SuccessKilledAllGoingToMain,
            ),
            ArchetypeNameValue::new_value(
                Some("SUCCESS_NOT_KILLED_ALL_GOING_TO_MAIN"),
                EncounterCommEvent::SuccessNotKilledAllGoingToMain,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYER_IN_MAIN_BATTLE_SOLAR_SPAWN_RANGE"),
                EncounterCommEvent::PlayerInMainBattleSolarSpawnRange,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYER_IN_MAIN_BATTLE_SHIP_SPAWN_RANGE"),
                EncounterCommEvent::PlayerInMainBattleShipSpawnRange,
            ),
            ArchetypeNameValue::new_value(
                Some("FIRST_FRIENDLY_SPAWN"),
                EncounterCommEvent::FirstFriendlySpawn,
            ),
            ArchetypeNameValue::new_value(
                Some("FIRST_BIG_SHIP_SPAWN"),
                EncounterCommEvent::FirstBigShipSpawn,
            ),
            ArchetypeNameValue::new_value(
                Some("FIRST_DEFENSIVE_SHIP_SPAWN"),
                EncounterCommEvent::FirstDefensiveShipSpawn,
            ),
        ]
    }
    pub fn with_all<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EncounterCommEvent>>>>) -> R,
    ) -> R {
        ENCOUNTER_COMM_EVENT_NAMES_ALL.with(f)
    }
}
