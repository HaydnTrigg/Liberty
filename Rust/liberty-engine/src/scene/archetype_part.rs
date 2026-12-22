use super::{EngineArchetypeRef, PartName};

pub struct ArchetypePart {
    name: String,
    crc: u32,
    archetype: EngineArchetypeRef,
}

impl ArchetypePart {
    pub(crate) fn new(name: &str, archetype: EngineArchetypeRef) -> ArchetypePart {
        ArchetypePart {
            name: name.to_string(),
            crc: PartName::from_name(name).crc,
            archetype,
        }
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn crc(&self) -> u32 {
        self.crc
    }

    pub fn archetype(&self) -> &EngineArchetypeRef {
        &self.archetype
    }
}
