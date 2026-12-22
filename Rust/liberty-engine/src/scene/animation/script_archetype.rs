use std::cell::RefCell;
use std::rc::Rc;

use liberty_files::utf::UtfEntry;

use super::{ChannelArchetype, ChannelMapping};

pub type ScriptArchetypeRef = Rc<RefCell<ScriptArchetype>>;

#[derive(Clone, Default)]
pub struct ScriptArchetype {
    name: String,
    channels: Vec<ChannelMapping>,
    longest_channel: Option<Rc<ChannelArchetype>>,
    start_height_valid: bool,
    start_height: f32,
}

impl ScriptArchetype {
    pub fn new() -> ScriptArchetype {
        ScriptArchetype::default()
    }

    pub fn name(&self) -> &str {
        &self.name
    }

    pub fn channels(&self) -> &Vec<ChannelMapping> {
        &self.channels
    }

    pub fn channels_mut(&mut self) -> &mut Vec<ChannelMapping> {
        &mut self.channels
    }

    pub fn start_height_valid(&self) -> bool {
        self.start_height_valid
    }

    pub fn start_height(&self) -> f32 {
        self.start_height
    }

    pub fn duration(&self) -> f32 {
        self.longest_channel
            .as_ref()
            .map_or(-1.0, |channel| channel.duration())
    }

    pub(crate) fn load(&mut self, name: &str, directory: &UtfEntry) {
        self.name = name.to_string();

        let mut longest_duration = -1.0f32;
        for entry in directory.children() {
            let entry_name = entry.name();
            if !entry.is_directory() {
                if entry_name == "Root height" {
                    let mut bytes = self.start_height.to_le_bytes();
                    entry.read(&mut bytes, 0);
                    self.start_height = f32::from_le_bytes(bytes);
                    self.start_height_valid = true;
                }
            } else if !entry_name.starts_with('.') && !entry_name.starts_with("Event map") {
                let mut mapping = ChannelMapping::new();

                if entry_name.starts_with("Joint map") {
                    mapping.read_joint(&entry);
                } else if entry_name.starts_with("Object map") {
                    mapping.read_object(&entry);
                }

                if let Some(archetype) = mapping.archetype() {
                    let channel_duration = archetype.duration();
                    if longest_duration < channel_duration {
                        self.longest_channel = Some(archetype.clone());
                        longest_duration = channel_duration;
                    }
                }

                self.channels.push(mapping);
            }
        }
    }
}
