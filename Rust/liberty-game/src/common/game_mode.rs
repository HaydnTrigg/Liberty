use std::cell::Cell;

thread_local! {
    static GAME_MODE_SINGLE_PLAYER: Cell<bool> = const { Cell::new(true) };
}

pub struct GameMode;

impl GameMode {
    pub fn set_multiplayer(multi_player: bool) {
        GAME_MODE_SINGLE_PLAYER.with(|cell| cell.set(!multi_player));
    }
    pub fn is_single_player() -> bool {
        GAME_MODE_SINGLE_PLAYER.with(Cell::get)
    }
}
