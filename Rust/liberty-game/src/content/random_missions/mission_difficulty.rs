use crate::GameRandom;
use crate::content::ContentModule;
use crate::content::Difficulty;
use crate::content::StoryState;
use crate::content::StoryStates;
use crate::content::players::ContentPlayer;
use crate::content::random_missions::RankDifficulty;
use crate::server::GameApi;
use liberty_engine::mathematics::MathConstants;
use liberty_files::ini::IniReader;
use liberty_platform::ListSort;
use std::rc::Rc;

pub struct MissionDifficulty;

impl MissionDifficulty {
    pub const NONE: f32 = 0.0;
    pub const DIFFICULTY_STEP: f32 = 1.3689;
    pub const DIFFICULTY_RANGE: f32 = 3.0;
    pub const DIFFICULTY_FACTOR: f32 = 1.1844499;
    pub fn load_rank_difficulties(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("RankDiffDB") {
                continue;
            }
            while ini.read_value() {
                if ini.is_value("rank_diff") {
                    let mut state = StoryState::Base0Rank;
                    StoryStates::find(&ini.get_string(0), &mut state);
                    let difficulty = Difficulty::clamp(ini.get_float(1));
                    ContentModule::current()
                        .rank_difficulties
                        .borrow_mut()
                        .push(RankDifficulty::new(state, difficulty));
                }
            }
        }
        let module = ContentModule::current();
        ListSort::sort_as_visual_cpp(
            &mut module.rank_difficulties.borrow_mut(),
            |first, second| first.story_state < second.story_state,
        );
    }
    pub fn clear_rank_difficulties() {
        ContentModule::current()
            .rank_difficulties
            .borrow_mut()
            .clear();
    }
    pub fn for_player(player: &Rc<ContentPlayer>, low: f32, high: f32) -> f32 {
        if !GameApi::single_player() {
            let mut difficulty = high;
            if GameRandom::next(3) != 0 {
                difficulty = ((Self::DIFFICULTY_STEP as f64)
                    .powf(2.0 * GameRandom::next(3) as f64 + 2.0)
                    * high as f64) as f32;
            }
            difficulty = Difficulty::clamp(difficulty);
            return (difficulty as f64 - Self::random_curve() * (difficulty - low) as f64) as f32;
        }
        let spread = (Self::DIFFICULTY_STEP as f64).powf(Self::DIFFICULTY_RANGE as f64);
        let rank_difficulty = Self::find_rank_difficulty(player.story_state.get());
        let mut lowest = Difficulty::clamp((rank_difficulty as f64 / spread) as f32);
        let highest = Difficulty::clamp((rank_difficulty as f64 * spread) as f32);
        if highest <= low {
            return Self::NONE;
        }
        if highest >= high {
            let mut bottom = (high as f64 / spread) as f32;
            if low > bottom {
                bottom = low;
            }
            return (high as f64 - Self::random_curve() * (high - bottom) as f64) as f32;
        }
        if lowest < low {
            lowest = low;
        }
        (highest as f64 - Self::random_curve() * (highest - lowest) as f64) as f32
    }
    pub fn compare_to_player(player: &Rc<ContentPlayer>, difficulty: f32) -> i32 {
        let own = Self::find_rank_difficulty(player.story_state.get());
        if own / Self::DIFFICULTY_FACTOR > difficulty {
            return -1;
        }
        if difficulty > Self::DIFFICULTY_FACTOR * own {
            1
        } else {
            0
        }
    }
    pub fn census_rank_difficulties() -> Vec<RankDifficulty> {
        ContentModule::current().rank_difficulties.borrow().clone()
    }
    pub fn random_curve() -> f64 {
        (GameRandom::next_single() as f64 * (MathConstants::PI as f64 / 2.0)).cos()
    }
    pub fn find_rank_difficulty(state: StoryState) -> f32 {
        let module = ContentModule::current();
        let rank_difficulties = module.rank_difficulties.borrow();
        if rank_difficulties.is_empty() {
            return Difficulty::MINIMUM;
        }
        let mut last = rank_difficulties[0];
        for entry in rank_difficulties.iter() {
            if entry.story_state == state {
                return entry.difficulty;
            }
            if entry.story_state >= state {
                return last.difficulty;
            }
            last = *entry;
        }
        last.difficulty
    }
}
