use std::time::{SystemTime, UNIX_EPOCH};

use indexmap::IndexMap;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::ClientId;
use liberty_network::{Connection, ConnectionStatistics};

use crate::RemoteClient;

#[cfg(windows)]
const NEW_LINE: &str = "\r\n";
#[cfg(not(windows))]
const NEW_LINE: &str = "\n";

pub struct BandwidthLog {
    path: String,
    slots: i32,
    previous: IndexMap<Connection, ConnectionStatistics>,
}

impl BandwidthLog {
    pub fn open(path: &str, slots: i32) -> Option<BandwidthLog> {
        let mut text = String::from("Timestamp,Connection Count");
        for client in 1..=slots {
            text.push_str(&format!(", Bytes Xmit {client}, Bytes Recv {client}, Packets Xmit {client}, Packets Recv {client}"));
        }
        text.push_str(NEW_LINE);
        FileSystem::write_all_bytes(path, text.as_bytes()).ok()?;
        Some(BandwidthLog {
            path: path.to_string(),
            slots,
            previous: IndexMap::new(),
        })
    }

    pub fn sample(&mut self, remote: &RemoteClient) {
        let connections = remote.connections();
        if connections.is_empty() {
            return;
        }

        let now = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .unwrap_or_default();
        let mut text = format!(
            "{}.{:04}, {}",
            now.as_secs() as i32,
            (now.as_millis() % 1000) as i32,
            connections.len()
        );

        let mut sampled = IndexMap::new();
        for slot in 0..self.slots as u32 {
            let mut current = ConnectionStatistics::default();
            let mut before = ConnectionStatistics::default();
            if let Some(connection) = connections.get(&ClientId::from_slot(slot))
                && connection.is_open()
            {
                current = connection.statistics();
                before = self.previous.get(connection).copied().unwrap_or_default();
                sampled.insert(connection.clone(), current);
            }
            text.push_str(&format!(
                ", {}, {}, {}, {}",
                current.bytes_sent.wrapping_sub(before.bytes_sent) as u32,
                current.bytes_received.wrapping_sub(before.bytes_received) as u32,
                current.messages_sent.wrapping_sub(before.messages_sent) as u32,
                current
                    .messages_received
                    .wrapping_sub(before.messages_received) as u32
            ));
        }
        text.push_str(NEW_LINE);
        let _ = FileSystem::append_all_bytes(&self.path, text.as_bytes());

        self.previous = sampled;
    }
}
