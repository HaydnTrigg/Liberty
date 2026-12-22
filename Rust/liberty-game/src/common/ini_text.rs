use liberty_files::ini::Numbers;
use liberty_network::Guid;

pub struct IniText;

impl IniText {
    pub fn parse_guid(text: &str, guid: &mut Guid) {
        let candidate = match text.find('{') {
            Some(brace) => &text[brace..],
            None => text,
        };
        let candidate = candidate.trim();
        let candidate =
            if candidate.starts_with('(') && candidate.ends_with(')') && candidate.len() >= 2 {
                format!("{{{}}}", &candidate[1..candidate.len() - 1])
            } else {
                candidate.to_string()
            };
        *guid = Guid::try_parse(&candidate).unwrap_or_default();
    }
    pub fn parse_number(text: &str) -> f64 {
        Numbers::parse_number(text)
    }
    pub fn field(text: &str, index: u32) -> Option<String> {
        Some(Numbers::comma_separated_field(text, index))
    }
    pub fn field_number(text: &str, index: u32) -> f64 {
        Numbers::parse_double(&IniText::field(text, index).unwrap_or_default())
    }
}
