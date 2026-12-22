pub struct Protocol;

impl Protocol {
    pub const DEFAULT_PORT: i32 = 15051;

    pub const LIST_SERVER_PORT: i32 = 15052;

    pub const DEFAULT_WEB_SOCKET_PORT: i32 = 15053;

    pub const LIST_SERVER_PATH: &str = "/servers";

    pub const SERVER_INFO_PATH: &str = "/info";

    pub const LIST_SERVER_ANNOUNCE_INTERVAL: i32 = 60;

    pub const LIST_SERVER_EXPIRY: i32 = 180;

    pub const DEFAULT_MAX_PLAYERS: i32 = 16;

    pub const MAX_PLAYERS: i32 = 128;

    pub const MAX_SERVER_NAME_LENGTH: i32 = 32;

    pub const MAX_SERVER_DESCRIPTION_LENGTH: i32 = 128;

    pub(crate) const VERSION: u16 = 3;

    pub(crate) const APPLICATION_SIZE: i32 = 16;

    pub(crate) const FRAME_HEADER_SIZE: i32 = 5;

    pub(crate) const FRAME_KIND_OFFSET: i32 = size_of::<u32>() as i32;

    pub(crate) const COMPRESSED_BATCH: u8 = 1;

    pub(crate) const MAX_FRAME_SIZE: i32 = 1 << 20;

    pub(crate) const MAX_BATCH_CONTENT: i32 = 512 << 10;

    pub(crate) const MAX_MESSAGE_SIZE: i32 = Self::MAX_BATCH_CONTENT - size_of::<u32>() as i32;

    pub(crate) const COMPRESS_MINIMUM: i32 = 32;

    pub(crate) const MAX_TEXT_LENGTH: i32 = 259;

    pub(crate) const DISCOVERY_PORT: i32 = 15050;

    pub(crate) const DISCOVERY_GROUP: &str = "ff02::4c42:4e51";

    pub(crate) const SEND_BUFFER_SIZE: i32 = 32 << 10;

    pub(crate) const CONNECT_TIMEOUT: i32 = 3000;

    pub(crate) const HANDSHAKE_TIMEOUT: i32 = 5000;

    pub(crate) const KEEP_ALIVE_INTERVAL: i32 = 1000;

    pub(crate) const KEEP_ALIVE_CHECK_INTERVAL: i32 = 250;

    pub(crate) const DEAD_TIMEOUT: i32 = 30000;

    pub(crate) const PING_INTERVAL: i32 = 1000;

    pub(crate) const CLOSE_TIMEOUT: i32 = 2000;
}
