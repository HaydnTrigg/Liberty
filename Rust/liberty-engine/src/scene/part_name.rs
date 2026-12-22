use liberty_platform::DacomCrc;

#[derive(Clone, Debug, Default, PartialEq, Eq, Hash)]
pub struct PartName {
    pub name: Option<String>,
    pub crc: u32,
}

impl PartName {
    pub fn new(name: Option<String>, crc: u32) -> PartName {
        PartName { name, crc }
    }

    pub fn from_name(name: &str) -> PartName {
        PartName::new(Some(name.to_string()), DacomCrc::compute_str(name))
    }

    pub fn from_optional_name(name: Option<&str>) -> PartName {
        match name {
            Some(name) => PartName::from_name(name),
            None => PartName::new(None, 0),
        }
    }

    pub fn safe_name(&self) -> &str {
        self.name.as_deref().unwrap_or("")
    }
}
