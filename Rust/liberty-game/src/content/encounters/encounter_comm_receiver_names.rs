use crate::common::ArchetypeNameValue;
use crate::content::encounters::EncounterCommReceiver;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static ENCOUNTER_COMM_RECEIVER_NAMES_ALL: RefCell<Vec<Rc<ArchetypeNameValue<EncounterCommReceiver>>>> = RefCell::new(EncounterCommReceiverNames::initial_all());
}

pub struct EncounterCommReceiverNames;

impl EncounterCommReceiverNames {
    fn initial_all() -> Vec<Rc<ArchetypeNameValue<EncounterCommReceiver>>> {
        vec![
            ArchetypeNameValue::new_value(Some("NONE"), EncounterCommReceiver::None),
            ArchetypeNameValue::new_value(Some("BASE"), EncounterCommReceiver::Base),
            ArchetypeNameValue::new_value(Some("BIG_SOLAR"), EncounterCommReceiver::BigSolar),
            ArchetypeNameValue::new_value(Some("BIG_SHIP"), EncounterCommReceiver::BigShip),
            ArchetypeNameValue::new_value(
                Some("DEFENSIVE_SHIP"),
                EncounterCommReceiver::DefensiveShip,
            ),
            ArchetypeNameValue::new_value(
                Some("FRIENDLY_SHIP"),
                EncounterCommReceiver::FriendlyShip,
            ),
            ArchetypeNameValue::new_value(Some("PLAYER"), EncounterCommReceiver::Player),
            ArchetypeNameValue::new_value(Some("ALL_PLAYERS"), EncounterCommReceiver::AllPlayers),
            ArchetypeNameValue::new_value(
                Some("PLAYERS_IN_RANGE"),
                EncounterCommReceiver::PlayersInRange,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYERS_OUT_OF_RANGE"),
                EncounterCommReceiver::PlayersOutOfRange,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYERS_IN_SYSTEM"),
                EncounterCommReceiver::PlayersInSystem,
            ),
            ArchetypeNameValue::new_value(
                Some("PLAYERS_OUT_OF_SYSTEM"),
                EncounterCommReceiver::PlayersOutOfSystem,
            ),
        ]
    }
    pub fn with_all<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EncounterCommReceiver>>>>) -> R,
    ) -> R {
        ENCOUNTER_COMM_RECEIVER_NAMES_ALL.with(f)
    }
}
