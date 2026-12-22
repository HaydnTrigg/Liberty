use crate::common::StringId;
use crate::content::OfferReputationLevel;
use crate::content::ReputationLevels;
use crate::content::StoryState;
use crate::content::StoryStates;
use crate::content::bases::IOfferContent;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RumorRecord {
    pub this: Weak<Self>,
    pub first_story_state: Cell<StoryState>,
    pub last_story_state: Cell<StoryState>,
    pub reputation_level: Cell<OfferReputationLevel>,
    pub texts: RefCell<Vec<StringId>>,
}

impl RumorRecord {
    pub fn new() -> Rc<Self> {
        let record = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            first_story_state: Cell::new(Default::default()),
            last_story_state: Cell::new(Default::default()),
            reputation_level: Cell::new(Default::default()),
            texts: RefCell::new(vec![StringId::default(); 8]),
        });
        record.zero();
        record
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn zero(&self) {
        self.first_story_state.set(StoryState::Base0Rank);
        self.last_story_state.set(StoryState::Base0Rank);
        self.reputation_level.set(OfferReputationLevel::Level0);
        self.texts.borrow_mut().fill(StringId::default());
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        let mut first = self.first_story_state.get();
        let found_first = StoryStates::find(&ini.get_string(0), &mut first);
        self.first_story_state.set(first);
        if !found_first {
            return false;
        }
        let mut last = self.last_story_state.get();
        let found_last = StoryStates::find(&ini.get_string(1), &mut last);
        self.last_story_state.set(last);
        if !found_last {
            return false;
        }
        self.reputation_level
            .set(OfferReputationLevel(ini.get_int(2)));
        if self.reputation_level.get() < OfferReputationLevel::Level0
            || self.reputation_level.get() > OfferReputationLevel::Level3
        {
            return false;
        }

        let mut texts = self.texts.borrow_mut();
        let mut count: u32 = 0;
        let mut value_index: u32 = 3;
        while count < texts.len() as u32 && !ini.is_empty(value_index) {
            texts[count as usize] = StringId(ini.get_int(value_index) as u32);
            count += 1;
            value_index += 1;
        }
        true
    }
    pub fn get_weight(&self, player: &Rc<ContentPlayer>, reputation: f32) -> u32 {
        let state = player.story_state.get();
        let first_text = self.texts.borrow()[0];
        if state < self.first_story_state.get()
            || state > self.last_story_state.get()
            || reputation < ReputationLevels::required()[self.reputation_level.get().0 as usize]
            || player.get_known(first_text) != 0
        {
            return 0;
        }

        if self.first_story_state.get() > StoryState::Base0Rank
            && self.last_story_state.get() < StoryState::End
        {
            return 64;
        }
        ((self.reputation_level.get().0 + 1) * 5) as u32
    }
}

impl IOfferContent for RumorRecord {}
