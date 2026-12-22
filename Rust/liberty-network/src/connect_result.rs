#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub enum ConnectResult {
    #[default]
    Ok,
    Failed,
    SessionFull,
    InvalidPassword,
    WrongProtocol,
}

impl ConnectResult {
    pub fn from_value(value: u8) -> Option<ConnectResult> {
        match value {
            0 => Some(ConnectResult::Ok),
            1 => Some(ConnectResult::Failed),
            2 => Some(ConnectResult::SessionFull),
            3 => Some(ConnectResult::InvalidPassword),
            4 => Some(ConnectResult::WrongProtocol),
            _ => None,
        }
    }
}

impl std::fmt::Display for ConnectResult {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        std::fmt::Debug::fmt(self, formatter)
    }
}
