use std::sync::LazyLock;

use liberty_platform::{Log, LogSeverity, Settings};

static ENABLED: LazyLock<bool> = LazyLock::new(|| Settings::flag("Network", "Trace", false));

pub(crate) struct NetworkTrace;

impl NetworkTrace {
    pub fn enabled() -> bool {
        *ENABLED
    }

    pub fn message(direction: &str, connection: u32, message: &[u8]) {
        let kind = if message.len() >= size_of::<u16>() {
            u16::from_le_bytes([message[0], message[1]])
        } else {
            0
        };
        Log::write(
            LogSeverity::Notice,
            &format!(
                "NETWORK {direction} {connection} {kind:04X} {}",
                message.len()
            ),
        );
    }

    pub fn queue(connection: u32, throughput: i64, queued_bytes: i64, saturation: f64) {
        Log::write(
            LogSeverity::Notice,
            &format!(
                "NETWORK queue {connection} throughput {throughput} queued {queued_bytes} saturation {saturation:.3}"
            ),
        );
    }
}
