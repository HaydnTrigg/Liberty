use crate::common::Costume;
use crate::common::CostumeDescriptions;
use crate::common::CostumePart;
use crate::server::players::body_part_keys;
use liberty_files::ini::IniReader;
use liberty_platform::Log;

pub struct CostumeReader<'a> {
    costume: &'a mut Costume,
}

impl<'a> CostumeReader<'a> {
    pub fn new(target: &'a mut Costume) -> Self {
        Self { costume: target }
    }
    pub fn read(&mut self, ini: &mut IniReader, prefix: Option<&str>) -> bool {
        let mut key = ini.name().to_string();
        let file = ini.file_name().to_string();
        if let Some(prefix) = prefix {
            if !key.starts_with(prefix) {
                return false;
            }
            key = key[prefix.len()..].to_string();
        }
        let body_parts = body_part_keys();
        for body_part in body_parts {
            if Some(key.as_str()) == body_part.key.as_deref() {
                let id = self.get_bodypart(body_part.part, Some(&ini.value()), Some(&file));
                set_costume_part(self.costume, body_part.part, id);
                return true;
            }
        }
        if key == "hair" {
            Log::warning(&format!(
                "hair is no longer a valid bodypart in character ({})",
                file
            ));
        } else if key == "accessory" {
            let id = self.get_accessory(Some(&ini.value()), Some(&file));
            if self.costume.accessory_count() < Costume::MAX_ACCESSORIES {
                self.costume.add_accessory(id);
            }
        } else if key == "costume" {
            CostumeDescriptions::required().get_costume(Some(&ini.value()), self.costume);
        } else {
            return false;
        }
        true
    }
    fn get_bodypart(&self, part: CostumePart, name: Option<&str>, file: Option<&str>) -> u32 {
        let found = CostumeDescriptions::required().find_bodypart_name(part, name);
        let id = match found {
            Some(found) => found.id.get(),
            None => 0,
        };
        if id == 0 {
            Log::warning(&format!(
                "invalid costume part ({}) in ({})",
                name.unwrap_or(""),
                file.unwrap_or("")
            ));
        }
        id
    }
    fn get_accessory(&self, name: Option<&str>, file: Option<&str>) -> u32 {
        let part = CostumeDescriptions::required().find_accessory_name(name);
        let id = match part {
            Some(part) => part.id.get(),
            None => 0,
        };
        if id == 0 {
            Log::warning(&format!(
                "invalid accessory ({}) in character ({})",
                name.unwrap_or(""),
                file.unwrap_or("")
            ));
        }
        id
    }
}

pub(crate) fn set_costume_part(costume: &mut Costume, part: CostumePart, id: u32) {
    match part {
        CostumePart::Body => costume.body = id,
        CostumePart::Head => costume.head = id,
        CostumePart::LeftHand => costume.left_hand = id,
        _ => costume.right_hand = id,
    }
}
