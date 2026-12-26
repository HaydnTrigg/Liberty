pub struct ServerVersion;

fn product_part(index: usize) -> i32 {
    env!("CARGO_PKG_VERSION")
        .split(['.', '-', '+'])
        .nth(index)
        .and_then(|part| part.parse::<i32>().ok())
        .unwrap_or(0)
}

impl ServerVersion {
    pub fn major() -> i32 {
        product_part(0) & 0xFF
    }

    pub fn minor() -> i32 {
        product_part(1) & 0xFF
    }

    pub fn build() -> i32 {
        (liberty_network::RELEASE & 0xFFFF) as i32
    }

    pub fn packed() -> i32 {
        (Self::major() << 24) | (Self::minor() << 16) | Self::build()
    }

    pub fn text() -> String {
        format!(
            "Version {}.{} Build {}",
            Self::major(),
            Self::minor(),
            Self::build()
        )
    }
}
