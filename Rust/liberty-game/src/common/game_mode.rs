use std::cell::Cell;

thread_local! {
    static GAME_MODE_SINGLE_PLAYER: Cell<bool> = const { Cell::new(true) };
    static GAME_MODE_MULTIPLAYER_SERVER: Cell<bool> = const { Cell::new(false) };
}

pub struct GameMode;

impl GameMode {
    pub fn single_player() -> bool {
        GAME_MODE_SINGLE_PLAYER.with(Cell::get)
    }
    pub fn set_single_player(value: bool) {
        GAME_MODE_SINGLE_PLAYER.with(|cell| cell.set(value));
    }
    pub fn static_multiplayer_server() -> bool {
        GAME_MODE_MULTIPLAYER_SERVER.with(Cell::get)
    }
    pub fn set_static_multiplayer_server(value: bool) {
        GAME_MODE_MULTIPLAYER_SERVER.with(|cell| cell.set(value));
    }
    pub fn set_multiplayer(multi_player: bool) {
        GameMode::set_single_player(!multi_player);
    }
    pub fn set_multiplayer_server(is_server: bool) {
        GameMode::set_static_multiplayer_server(is_server);
        if is_server {
            GameMode::set_single_player(false);
        }
    }
    pub fn is_multiplayer_server() -> bool {
        GameMode::static_multiplayer_server()
    }
    pub fn is_single_player() -> bool {
        GameMode::single_player()
    }
}
