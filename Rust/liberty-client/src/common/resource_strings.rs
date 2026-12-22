use crate::common::w_string::utf16_length;
use crate::common::w_string::utf16_prefix;
use crate::common::w_string::utf16_substring;
use crate::interface::RichText;
use liberty_game::common::StringId;
use liberty_platform::Log;

pub struct ResourceStrings;

impl ResourceStrings {
    pub const IDS_LOAD_GAME: StringId = StringId(1269);
    pub const IDS_VERSION_FORMAT: StringId = StringId(1271);
    pub const IDS_CHARACTER_DESTROY_FAILED: StringId = StringId(1851);
    pub const IDS_CHARACTER_LIST_FAILED: StringId = StringId(1852);
    pub const IDS_SERVER_DESCRIPTION: StringId = StringId(1860);
    pub const IDS_NO_NEW_ACCOUNTS: StringId = StringId(1871);
    pub const IDS_PASSWORD_REQUIRED: StringId = StringId(1872);
    pub const IDS_BACK_TO_MAIN_MENU_TIP: StringId = StringId(2758);
    pub const IDS_SERVER_DESCRIPTION_TIP: StringId = StringId(2760);
    pub const IDS_OTHER_INFORMATION: StringId = StringId(393340);
    pub const IDS_CLOSE: StringId = StringId(1033);
    pub const IDS_OK: StringId = StringId(1041);
    pub const IDS_WAYPOINT: StringId = StringId(1090);
    pub const IDS_CREDITS_PREFIX: StringId = StringId(1142);
    pub const IDS_CLOSE_BUTTON: StringId = StringId(929);
    pub const IDS_ACCEPT_BUTTON: StringId = StringId(1197);
    pub const IDS_YES: StringId = StringId(1244);
    pub const IDS_NO: StringId = StringId(1245);
    pub const IDS_SHIP_LABEL: StringId = StringId(1425);
    pub const IDS_LOCATION_LABEL: StringId = StringId(1427);
    pub const IDS_CREDITS_LABEL: StringId = StringId(1428);
    pub const IDS_LEVEL_LABEL: StringId = StringId(1516);
    pub const IDS_YES_ANSWER: StringId = StringId(1831);
    pub const IDS_NO_ANSWER: StringId = StringId(1832);
    pub const IDS_RETURN_TO_GAME: StringId = StringId(1419);
    pub const IDS_YOU_ARE_DEAD: StringId = StringId(1827);
    pub const IDS_QUIT_TO_MAIN_MENU: StringId = StringId(1883);
    pub const IDS_CANCEL: StringId = StringId(8520);
    pub fn append(chars: &mut [u16], position: &mut i32, end: i32, id: StringId) {
        let text = ResourceStrings::load(id, end - *position);
        let units: Vec<u16> = text.encode_utf16().collect();
        let length = units.len() as i32;
        if length == 0 {
            Log::warning(&format!("Failed to load ids: {}", id.0));
        }

        if end - *position >= 1 {
            let start = *position as usize;
            chars[start..start + length as usize + 1].fill(0);
            chars[start..start + units.len()].copy_from_slice(&units);
        }

        *position += length;

        if end == *position {
            *position -= 1;
            chars[*position as usize] = 0;
            *position += 1;
        }
    }
    pub fn load_copy(id: StringId) -> String {
        let text = ResourceStrings::load(id, 1024);
        if text.is_empty() {
            Log::error(&format!("Failed to find string resource {}", id.0));
        }
        text
    }
    pub fn load(id: StringId, count: i32) -> String {
        if count < 1 {
            return String::new();
        }
        let mut text = match RichText::try_find_string(id) {
            Some(found) => {
                let found_length = utf16_length(&found) as i32;
                utf16_prefix(&found, (count - 1).min(found_length) as usize)
            }
            None => String::new(),
        };
        if text.is_empty()
            && let Some(infocard) = RichText::try_find_infocard(id)
        {
            let infocard_length = utf16_length(&infocard) as i32;
            if infocard_length > 1 {
                text = utf16_substring(&infocard, 1, (infocard_length - 1).min(count - 1) as usize);
            }
        }
        text
    }
}
