use crate::ListedServer;

#[derive(Clone, PartialEq, Eq, Debug, Default)]
pub struct HostAnswer {
    pub address: String,
    pub round_trip: u32,
    pub is_lan: bool,
    pub server: ListedServer,
}
