use crate::common::ClientId;
use crate::server::GroupMessageType;

#[derive(Clone, Copy, Default)]
pub struct GroupMessage {
    pub r#type: GroupMessageType,
    pub client: ClientId,
}

impl GroupMessage {
    pub const SIZE: i32 = 8;
    pub fn to_bytes(&self) -> Vec<u8> {
        let mut bytes = vec![0u8; Self::SIZE as usize];
        bytes[0..4].copy_from_slice(&self.r#type.0.to_le_bytes());
        bytes[4..8].copy_from_slice(&self.client.value.to_le_bytes());
        bytes
    }
    pub fn from_bytes(bytes: &[u8]) -> GroupMessage {
        GroupMessage {
            r#type: GroupMessageType(i32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]])),
            client: ClientId::new(u32::from_le_bytes([bytes[4], bytes[5], bytes[6], bytes[7]])),
        }
    }
}
