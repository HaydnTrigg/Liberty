#[derive(Clone, Copy, PartialEq, Eq, Hash, Debug, Default)]
pub struct ConnectionStatistics {
    pub bytes_sent: i64,
    pub bytes_received: i64,
    pub messages_sent: i64,
    pub messages_received: i64,
    pub frames_sent: i64,
    pub frames_received: i64,
    pub throughput: i64,
    pub queued_bytes: i64,
}
