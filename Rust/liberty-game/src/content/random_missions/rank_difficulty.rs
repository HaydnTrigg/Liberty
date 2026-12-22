use crate::content::StoryState;

#[derive(Clone, Copy, Default, PartialEq)]
pub struct RankDifficulty {
    pub story_state: StoryState,
    pub difficulty: f32,
}

impl RankDifficulty {
    pub fn new(story_state: StoryState, difficulty: f32) -> Self {
        Self {
            story_state,
            difficulty,
        }
    }
    pub fn story_state(&self) -> StoryState {
        self.story_state
    }
    pub fn difficulty(&self) -> f32 {
        self.difficulty
    }
}
