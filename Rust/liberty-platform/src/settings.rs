use std::sync::OnceLock;

use crate::{Log, eq_ignore_case};

const SETTINGS_VARIABLE: &str = "LIBERTY_SETTINGS";

const LIST_SEPARATORS: [char; 2] = [';', ','];

static VALUES: OnceLock<Vec<(String, String, String)>> = OnceLock::new();

pub struct Settings;

impl Settings {
    pub const FILE_NAME: &str = "Liberty.ini";

    pub fn provide(overrides: Option<&str>, file_text: Option<&str>) -> bool {
        VALUES
            .set(read_values(
                overrides,
                file_text.map(read_lines).unwrap_or_default(),
            ))
            .is_ok()
    }

    pub fn get_value(section: &str, key: &str) -> Option<String> {
        values()
            .iter()
            .find(|entry| eq_ignore_case(&entry.0, section) && eq_ignore_case(&entry.1, key))
            .map(|entry| entry.2.clone())
    }

    pub fn number(section: &str, key: &str, default_value: f64) -> f64 {
        Self::get_value(section, key)
            .and_then(|value| parse_double(&value))
            .unwrap_or(default_value)
    }

    pub fn flag(section: &str, key: &str, default_value: bool) -> bool {
        match Self::get_value(section, key) {
            None => default_value,
            Some(value) => value != "0" && !eq_ignore_case(&value, "false"),
        }
    }
}

fn values() -> &'static Vec<(String, String, String)> {
    VALUES.get_or_init(|| {
        let overrides = std::env::var(SETTINGS_VARIABLE).ok();
        read_values(
            overrides.as_deref(),
            read(&crate::host::base_directory().join(Settings::FILE_NAME)),
        )
    })
}

fn read_values(
    overrides: Option<&str>,
    file_values: Vec<(String, String, String)>,
) -> Vec<(String, String, String)> {
    let mut values = Vec::new();
    if let Some(overrides) = overrides {
        for setting in overrides
            .split(LIST_SEPARATORS)
            .map(str::trim)
            .filter(|setting| !setting.is_empty())
        {
            let split = setting
                .find('=')
                .and_then(|equals| setting[..equals].find('.').map(|dot| (dot, equals)));
            let Some((dot, equals)) = split.filter(|&(dot, _)| dot > 0) else {
                Log::warning(&format!(
                    "{SETTINGS_VARIABLE}: '{setting}' is not Section.Key=value"
                ));
                continue;
            };
            values.push((
                setting[..dot].trim().to_string(),
                setting[dot + 1..equals].trim().to_string(),
                setting[equals + 1..].trim().to_string(),
            ));
        }
    }
    values.extend(file_values);
    values
}

fn read(path: &std::path::Path) -> Vec<(String, String, String)> {
    match std::fs::read(path) {
        Ok(bytes) => read_lines(&String::from_utf8_lossy(&bytes)),
        Err(_) => Vec::new(),
    }
}

fn read_lines(text: &str) -> Vec<(String, String, String)> {
    let text = text.strip_prefix('\u{feff}').unwrap_or(text);
    let mut values = Vec::new();
    let mut section = String::new();
    for raw_line in text.lines() {
        let line = match raw_line.find(';') {
            Some(comment) => &raw_line[..comment],
            None => raw_line,
        }
        .trim();
        if line.is_empty() {
            continue;
        }
        if let Some(rest) = line.strip_prefix('[') {
            section = match line.find(']') {
                Some(end) if end > 0 => line[1..end].trim().to_string(),
                _ => rest.trim().to_string(),
            };
            continue;
        }
        match line.find('=') {
            None => values.push((section.clone(), line.to_string(), String::new())),
            Some(equals) => values.push((
                section.clone(),
                line[..equals].trim().to_string(),
                line[equals + 1..].trim().to_string(),
            )),
        }
    }
    values
}

pub(crate) fn parse_double(text: &str) -> Option<f64> {
    let text = text.trim();
    let (sign, unsigned) = match text.as_bytes().first() {
        Some(b'-') => (-1.0, &text[1..]),
        Some(b'+') => (1.0, &text[1..]),
        _ => (1.0, text),
    };
    if eq_ignore_case(unsigned, "Infinity") || unsigned == "\u{221e}" {
        return Some(sign * f64::INFINITY);
    }
    if eq_ignore_case(text, "NaN") {
        return Some(f64::NAN);
    }
    if unsigned.is_empty()
        || !unsigned
            .bytes()
            .all(|byte| byte.is_ascii_digit() || matches!(byte, b'.' | b'e' | b'E' | b'+' | b'-'))
    {
        return None;
    }
    unsigned.parse::<f64>().ok().map(|value| sign * value)
}
