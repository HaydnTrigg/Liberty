use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use crate::content::StoryState;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static STORY_STATES_NAMES: RefCell<Vec<Rc<ArchetypeNameValue<StoryState>>>> = RefCell::new(initial_names());
}

fn initial_names() -> Vec<Rc<ArchetypeNameValue<StoryState>>> {
    [
        ("base_0_rank", StoryState::Base0Rank),
        ("mission_01a_loaded", StoryState::Mission01aLoaded),
        ("mission_01a_accepted", StoryState::Mission01aAccepted),
        ("mission_01b_loaded", StoryState::Mission01bLoaded),
        ("mission_01b_accepted", StoryState::Mission01bAccepted),
        ("freetime_01_02", StoryState::Freetime0102),
        ("mission_02_loaded", StoryState::Mission02Loaded),
        ("mission_02_accepted", StoryState::Mission02Accepted),
        ("freetime_02_03", StoryState::Freetime0203),
        ("mission_03_loaded", StoryState::Mission03Loaded),
        ("mission_03_accepted", StoryState::Mission03Accepted),
        ("freetime_03_04", StoryState::Freetime0304),
        ("mission_04_loaded", StoryState::Mission04Loaded),
        ("mission_04_accepted", StoryState::Mission04Accepted),
        ("freetime_04_05", StoryState::Freetime0405),
        ("mission_05_loaded", StoryState::Mission05Loaded),
        ("mission_05_accepted", StoryState::Mission05Accepted),
        ("freetime_05_06", StoryState::Freetime0506),
        ("mission_06_loaded", StoryState::Mission06Loaded),
        ("mission_06_accepted", StoryState::Mission06Accepted),
        ("freetime_06_07", StoryState::Freetime0607),
        ("mission_07_loaded", StoryState::Mission07Loaded),
        ("mission_07_accepted", StoryState::Mission07Accepted),
        ("freetime_07_08", StoryState::Freetime0708),
        ("mission_08_loaded", StoryState::Mission08Loaded),
        ("mission_08_accepted", StoryState::Mission08Accepted),
        ("freetime_08_09", StoryState::Freetime0809),
        ("mission_09_loaded", StoryState::Mission09Loaded),
        ("mission_09_accepted", StoryState::Mission09Accepted),
        ("freetime_09_10", StoryState::Freetime0910),
        ("mission_10_loaded", StoryState::Mission10Loaded),
        ("mission_10_accepted", StoryState::Mission10Accepted),
        ("freetime_10_11", StoryState::Freetime1011),
        ("mission_11_loaded", StoryState::Mission11Loaded),
        ("mission_11_accepted", StoryState::Mission11Accepted),
        ("freetime_11_12", StoryState::Freetime1112),
        ("mission_12_loaded", StoryState::Mission12Loaded),
        ("mission_12_accepted", StoryState::Mission12Accepted),
        ("freetime_12_13", StoryState::Freetime1213),
        ("mission_13_loaded", StoryState::Mission13Loaded),
        ("mission_13_accepted", StoryState::Mission13Accepted),
        ("mission_end", StoryState::End),
    ]
    .iter()
    .map(|(name, value)| ArchetypeNameValue::new_value(Some(name), *value))
    .collect()
}

pub struct StoryStates;

impl StoryStates {
    fn with_names<R>(f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<StoryState>>>>) -> R) -> R {
        STORY_STATES_NAMES.with(f)
    }
    pub fn find(name: &str, state: &mut StoryState) -> bool {
        StoryStates::with_names(|names| Archetype::find_name(&names.borrow(), Some(name), state))
    }
}
