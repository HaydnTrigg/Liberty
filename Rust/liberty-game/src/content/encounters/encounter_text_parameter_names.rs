use crate::common::ArchetypeNameValue;
use crate::content::encounters::EncounterTextParameter;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static ENCOUNTER_TEXT_PARAMETER_NAMES_ALL: RefCell<Vec<Rc<ArchetypeNameValue<EncounterTextParameter>>>> = RefCell::new(EncounterTextParameterNames::initial_all());
}

pub struct EncounterTextParameterNames;

impl EncounterTextParameterNames {
    fn initial_all() -> Vec<Rc<ArchetypeNameValue<EncounterTextParameter>>> {
        vec![
            ArchetypeNameValue::new_value(Some("FSTRING_PARAM_NONE"), EncounterTextParameter::None),
            ArchetypeNameValue::new_value(Some("OFFER_GROUP"), EncounterTextParameter::OfferGroup),
            ArchetypeNameValue::new_value(
                Some("HOSTILE_GROUP"),
                EncounterTextParameter::HostileGroup,
            ),
            ArchetypeNameValue::new_value(Some("BIG_SOLAR"), EncounterTextParameter::BigSolar),
            ArchetypeNameValue::new_value(Some("OTHER_SOLAR"), EncounterTextParameter::OtherSolar),
            ArchetypeNameValue::new_value(
                Some("CRITICAL_LOOT"),
                EncounterTextParameter::CriticalLoot,
            ),
            ArchetypeNameValue::new_value(
                Some("TARGET_FULL_NAME"),
                EncounterTextParameter::TargetFullName,
            ),
            ArchetypeNameValue::new_value(
                Some("REWARD_MONEY"),
                EncounterTextParameter::RewardMoney,
            ),
            ArchetypeNameValue::new_value(
                Some("FACTION_REWARD"),
                EncounterTextParameter::FactionReward,
            ),
            ArchetypeNameValue::new_value(Some("FACTION_HIT"), EncounterTextParameter::FactionHit),
            ArchetypeNameValue::new_value(
                Some("TIME_TO_RETURN_TO_BATTLE"),
                EncounterTextParameter::TimeToReturnToBattle,
            ),
            ArchetypeNameValue::new_value(
                Some("MISSION_DIFFICULTY"),
                EncounterTextParameter::MissionDifficulty,
            ),
            ArchetypeNameValue::new_value(Some("OFFER_BASE"), EncounterTextParameter::OfferBase),
            ArchetypeNameValue::new_value(Some("TARGET_ZONE"), EncounterTextParameter::TargetZone),
            ArchetypeNameValue::new_value(
                Some("TARGET_SYSTEM"),
                EncounterTextParameter::TargetSystem,
            ),
        ]
    }
    pub fn with_all<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EncounterTextParameter>>>>) -> R,
    ) -> R {
        ENCOUNTER_TEXT_PARAMETER_NAMES_ALL.with(f)
    }
}
