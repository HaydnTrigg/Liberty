use regex::bytes::{Regex, RegexBuilder};

pub(crate) struct MaterialPattern {
    regex: Option<Regex>,
}

impl MaterialPattern {
    pub fn new(pattern: &str) -> MaterialPattern {
        MaterialPattern {
            regex: RegexBuilder::new(pattern).unicode(false).build().ok(),
        }
    }

    pub fn is_match(&self, subject: Option<&str>) -> bool {
        match (&self.regex, subject) {
            (Some(regex), Some(subject)) => regex.is_match(subject.as_bytes()),
            _ => false,
        }
    }
}
