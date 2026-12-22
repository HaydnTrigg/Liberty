use std::rc::Rc;

use liberty_files::utf::UtfEntry;

use super::ChannelArchetype;
use crate::scene::PartName;

#[derive(Clone, Default)]
pub struct ChannelMapping {
    archetype: Option<Rc<ChannelArchetype>>,
    parent: u32,
    child: u32,
    parent_name: String,
    child_name: String,
}

impl ChannelMapping {
    pub fn new() -> ChannelMapping {
        ChannelMapping::default()
    }

    pub fn archetype(&self) -> Option<&Rc<ChannelArchetype>> {
        self.archetype.as_ref()
    }

    pub fn parent(&self) -> u32 {
        self.parent
    }

    pub fn child(&self) -> u32 {
        self.child
    }

    pub fn parent_name(&self) -> &str {
        &self.parent_name
    }

    pub fn child_name(&self) -> &str {
        &self.child_name
    }

    pub(crate) fn read_joint(&mut self, map: &UtfEntry) {
        (self.parent_name, self.parent) = Self::read_name(map, "Parent name", &self.parent_name);
        (self.child_name, self.child) = Self::read_name(map, "Child name", &self.child_name);
        self.read_channel(map);
    }

    pub(crate) fn read_object(&mut self, map: &UtfEntry) {
        (self.parent_name, self.parent) = Self::read_name(map, "Parent name", &self.parent_name);
        self.read_channel(map);
    }

    fn read_name(map: &UtfEntry, file_name: &str, name: &str) -> (String, u32) {
        let Some(file) = map.file(file_name) else {
            return (name.to_string(), 0);
        };

        let size = file.size();
        let mut text = vec![0u8; size.wrapping_add(1) as usize];
        file.read(&mut text[..size as usize], 0);

        let name = UtfEntry::c_string(&text);
        let crc = PartName::from_name(&name).crc;
        (name, crc)
    }

    fn read_channel(&mut self, map: &UtfEntry) {
        if let Some(channel) = map.directory("Channel") {
            let mut archetype = ChannelArchetype::new();
            archetype.load(&channel);
            self.archetype = Some(Rc::new(archetype));
        }
    }
}
