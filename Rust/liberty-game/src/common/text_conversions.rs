use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use liberty_platform::Host;
use std::rc::Rc;

pub struct TextConversions;

impl TextConversions {
    pub fn to_hex(text: &str, hex: &mut String) {
        let mut result = String::new();
        for character in text.encode_utf16() {
            if character == 0 {
                break;
            }
            result.push_str(&format!("{:04x}", character));
        }
        *hex = result;
    }
    pub fn from_hex(hex: &str, text: &mut String) {
        if !hex
            .encode_utf16()
            .all(|unit| unit < 0x80 && (unit as u8).is_ascii_hexdigit())
        {
            *text = hex.to_string();
            return;
        }

        let mut result: Vec<u16> = Vec::new();
        let mut offset = 0;
        while offset < hex.len() {
            let end = (offset + 4).min(hex.len());
            let character = u16::from_str_radix(&hex[offset..end], 16).unwrap_or_else(|_| {
                panic!("Value was either too large or too small for a UInt16.")
            });
            if character == 0 {
                break;
            }
            result.push(character);
            offset += 4;
        }
        *text = String::from_utf16_lossy(&result);
    }
    pub fn file_time_to_text(file_time: i64) -> String {
        if file_time == 0 {
            return "".to_string();
        }
        if !(0..=2650467743999999999).contains(&file_time) {
            panic!("Not a valid Win32 FileTime. (Parameter 'fileTime')");
        }
        let time = DateTime::from_ticks(file_time + 504911232000000000);
        let user = Host::user_culture();
        let clock = user
            .short_time_pattern
            .replace('h', "H")
            .replace('t', "")
            .trim()
            .to_string();
        format_date_time(&time, &user.short_date_pattern) + " " + &format_date_time(&time, &clock)
    }
    pub fn select_option<T: Clone + 'static>(
        text: &str,
        options: &[Rc<ArchetypeNameValue<T>>],
        none: &T,
    ) -> T {
        let end = text.find([',', ';', '/', ' ']);
        let token = match end {
            Some(end) => &text[..end],
            None => text,
        };
        let mut value = none.clone();
        Archetype::find_name(options, Some(token), &mut value);
        value
    }
    pub fn copy_truncated(buffer: &mut String, size: u32, text: Option<&str>) {
        if let Some(text) = text {
            let units: Vec<u16> = text.encode_utf16().collect();
            let mut length = units.len() as u32;
            if length >= size {
                length = size.wrapping_sub(1);
            }
            if (length as i32) < 0 {
                panic!("Length cannot be less than zero. (Parameter 'length')");
            }
            *buffer = String::from_utf16_lossy(&units[..length as usize]);
        }
    }
}

struct DateTime {
    year: i64,
    month: i64,
    day: i64,
    day_of_week: i64,
    hour: i64,
    minute: i64,
    second: i64,
    fraction: i64,
}

impl DateTime {
    fn from_ticks(ticks: i64) -> DateTime {
        let days = ticks / 864000000000;
        let time = ticks % 864000000000;
        let (year, month, day) = civil_from_days(days - 719162);
        DateTime {
            year,
            month,
            day,
            day_of_week: (days + 1) % 7,
            hour: time / 36000000000,
            minute: time / 600000000 % 60,
            second: time / 10000000 % 60,
            fraction: time % 10000000,
        }
    }
}

fn civil_from_days(days_since_1970: i64) -> (i64, i64, i64) {
    let z = days_since_1970 + 719468;
    let era = z.div_euclid(146097);
    let day_of_era = z - era * 146097;
    let year_of_era =
        (day_of_era - day_of_era / 1460 + day_of_era / 36524 - day_of_era / 146096) / 365;
    let day_of_year = day_of_era - (365 * year_of_era + year_of_era / 4 - year_of_era / 100);
    let month_index = (5 * day_of_year + 2) / 153;
    let day = day_of_year - (153 * month_index + 2) / 5 + 1;
    let month = if month_index < 10 {
        month_index + 3
    } else {
        month_index - 9
    };
    let year = year_of_era + era * 400 + if month <= 2 { 1 } else { 0 };
    (year, month, day)
}

const DAY_NAMES: [&str; 7] = [
    "Sunday",
    "Monday",
    "Tuesday",
    "Wednesday",
    "Thursday",
    "Friday",
    "Saturday",
];

const MONTH_NAMES: [&str; 12] = [
    "January",
    "February",
    "March",
    "April",
    "May",
    "June",
    "July",
    "August",
    "September",
    "October",
    "November",
    "December",
];

fn format_date_time(time: &DateTime, pattern: &str) -> String {
    let characters: Vec<char> = pattern.chars().collect();
    let mut result = String::new();
    let mut index = 0;
    while index < characters.len() {
        let character = characters[index];
        let mut count = 1;
        while index + count < characters.len() && characters[index + count] == character {
            count += 1;
        }
        match character {
            'd' => {
                match count {
                    1 => result.push_str(&time.day.to_string()),
                    2 => result.push_str(&format!("{:02}", time.day)),
                    3 => result.push_str(&DAY_NAMES[time.day_of_week as usize][..3]),
                    _ => result.push_str(DAY_NAMES[time.day_of_week as usize]),
                }
                index += count;
            }
            'M' => {
                match count {
                    1 => result.push_str(&time.month.to_string()),
                    2 => result.push_str(&format!("{:02}", time.month)),
                    3 => result.push_str(&MONTH_NAMES[time.month as usize - 1][..3]),
                    _ => result.push_str(MONTH_NAMES[time.month as usize - 1]),
                }
                index += count;
            }
            'y' => {
                match count {
                    1 => result.push_str(&(time.year % 100).to_string()),
                    2 => result.push_str(&format!("{:02}", time.year % 100)),
                    _ => result.push_str(&format!("{:0width$}", time.year, width = count)),
                }
                index += count;
            }
            'H' => {
                result.push_str(&if count == 1 {
                    time.hour.to_string()
                } else {
                    format!("{:02}", time.hour)
                });
                index += count;
            }
            'h' => {
                let hour = if time.hour % 12 == 0 {
                    12
                } else {
                    time.hour % 12
                };
                result.push_str(&if count == 1 {
                    hour.to_string()
                } else {
                    format!("{:02}", hour)
                });
                index += count;
            }
            'm' => {
                result.push_str(&if count == 1 {
                    time.minute.to_string()
                } else {
                    format!("{:02}", time.minute)
                });
                index += count;
            }
            's' => {
                result.push_str(&if count == 1 {
                    time.second.to_string()
                } else {
                    format!("{:02}", time.second)
                });
                index += count;
            }
            'f' | 'F' => {
                let digits = format!("{:07}", time.fraction);
                let mut part = digits[..count.min(7)].to_string();
                if character == 'F' {
                    part = part.trim_end_matches('0').to_string();
                }
                result.push_str(&part);
                index += count;
            }
            't' => {
                let designator = if time.hour < 12 { "AM" } else { "PM" };
                result.push_str(if count == 1 {
                    &designator[..1]
                } else {
                    designator
                });
                index += count;
            }
            'g' => {
                result.push_str("A.D.");
                index += count;
            }
            'z' => {
                result.push_str(match count {
                    1 => "+0",
                    2 => "+00",
                    _ => "+00:00",
                });
                index += count;
            }
            '/' => {
                result.push('/');
                index += 1;
            }
            ':' => {
                result.push(':');
                index += 1;
            }
            '\'' | '"' => {
                index += 1;
                while index < characters.len() && characters[index] != character {
                    if characters[index] == '\\' && index + 1 < characters.len() {
                        index += 1;
                    }
                    result.push(characters[index]);
                    index += 1;
                }
                index += 1;
            }
            '\\' => {
                if index + 1 < characters.len() {
                    result.push(characters[index + 1]);
                }
                index += 2;
            }
            '%' => {
                index += 1;
            }
            _ => {
                result.push(character);
                index += 1;
            }
        }
    }
    result
}
