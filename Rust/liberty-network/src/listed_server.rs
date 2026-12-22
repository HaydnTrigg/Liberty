use serde::{Deserialize, Deserializer, Serialize};

use crate::Guid;

#[derive(Clone, PartialEq, Eq, Debug, Default, Serialize, Deserialize)]
#[serde(rename_all = "camelCase", default)]
pub struct ListedServer {
    pub guid: Guid,
    #[serde(deserialize_with = "nullable")]
    pub ipv4: String,
    #[serde(deserialize_with = "nullable")]
    pub ipv6: String,
    pub port: u16,
    #[serde(deserialize_with = "nullable")]
    pub name: String,
    #[serde(deserialize_with = "nullable")]
    pub description: String,
    pub players: i32,
    pub max_players: i32,
    pub has_password: bool,
    pub allow_pvp: bool,
    pub allow_new_players: bool,
    pub version: u32,
    pub id: u32,
    #[serde(deserialize_with = "nullable")]
    pub key: String,
    pub web_socket_port: u16,
    pub web_socket_secure: bool,
    pub experimental: bool,
}

fn nullable<'de, D: Deserializer<'de>>(deserializer: D) -> Result<String, D::Error> {
    Ok(Option::<String>::deserialize(deserializer)?.unwrap_or_default())
}
