use liberty_game::server::SessionSettings;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum ServerLocation {
    Local,
    Remote,
}

impl ServerLocation {
    pub fn expected_session(self) -> SessionSettings {
        match self {
            ServerLocation::Local => SessionSettings::SINGLE_PLAYER,
            ServerLocation::Remote => SessionSettings::DEDICATED_SERVER,
        }
    }
}
