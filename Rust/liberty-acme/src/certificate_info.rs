use crate::ec_key::base64_url;

const AUTHORITY_KEY_IDENTIFIER: [u8; 3] = [0x55, 0x1d, 0x23];

#[derive(Clone, Debug)]
pub(crate) struct CertificateInfo {
    pub not_before: i64,
    pub not_after: i64,
    pub serial: String,
    pub renewal_id: String,
}

impl CertificateInfo {
    pub fn read(der: &[u8]) -> Option<CertificateInfo> {
        let (_, certificate, _) = element(der)?;
        let (_, tbs, _) = element(certificate)?;
        let (mut tag, mut serial, mut rest) = element(tbs)?;
        if tag == 0xa0 {
            (tag, serial, rest) = element(rest)?;
        }
        if tag != 0x02 {
            return None;
        }
        let (_, _, rest) = element(rest)?;
        let (_, _, rest) = element(rest)?;
        let (_, validity, rest) = element(rest)?;
        let (before_tag, before, after) = element(validity)?;
        let (after_tag, after, _) = element(after)?;
        let (_, _, rest) = element(rest)?;
        let (_, _, mut rest) = element(rest)?;
        let mut key_identifier = None;
        while let Some((tag, content, next)) = element(rest) {
            if tag == 0xa3 {
                key_identifier = authority_key_identifier(content);
            }
            rest = next;
        }
        Some(CertificateInfo {
            not_before: time(before_tag, before)?,
            not_after: time(after_tag, after)?,
            serial: serial.iter().map(|byte| format!("{byte:02x}")).collect(),
            renewal_id: key_identifier
                .map(|key| format!("{}.{}", base64_url(key), base64_url(serial)))
                .unwrap_or_default(),
        })
    }
}

fn element(data: &[u8]) -> Option<(u8, &[u8], &[u8])> {
    let (&tag, rest) = data.split_first()?;
    let (&first, rest) = rest.split_first()?;
    let (length, rest) = if first < 0x80 {
        (first as usize, rest)
    } else {
        let count = (first & 0x7f) as usize;
        if count == 0 || count > 4 || rest.len() < count {
            return None;
        }
        (
            rest[..count]
                .iter()
                .fold(0usize, |length, &byte| length << 8 | byte as usize),
            &rest[count..],
        )
    };
    (rest.len() >= length).then(|| (tag, &rest[..length], &rest[length..]))
}

fn authority_key_identifier(extensions: &[u8]) -> Option<&[u8]> {
    let (_, mut list, _) = element(extensions)?;
    while let Some((_, extension, next)) = element(list) {
        let (_, oid, rest) = element(extension)?;
        if oid == AUTHORITY_KEY_IDENTIFIER {
            let (tag, value, rest) = element(rest)?;
            let value = if tag == 0x01 { element(rest)?.1 } else { value };
            let (_, sequence, _) = element(value)?;
            let (tag, identifier, _) = element(sequence)?;
            return (tag == 0x80).then_some(identifier);
        }
        list = next;
    }
    None
}

fn time(tag: u8, content: &[u8]) -> Option<i64> {
    let text = std::str::from_utf8(content).ok()?;
    let format = match tag {
        0x17 => "%y%m%d%H%M%SZ",
        0x18 => "%Y%m%d%H%M%SZ",
        _ => return None,
    };
    chrono::NaiveDateTime::parse_from_str(text, format)
        .ok()
        .map(|time| time.and_utc().timestamp())
}
