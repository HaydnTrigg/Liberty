use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::FormattedText;
use std::fmt::Write;
use std::rc::Rc;

pub const PENDING: [&str; 0] = [];

pub fn wanted(scenarios: &str, name: &str) -> bool {
    if scenarios
        .split(',')
        .any(|item| item.eq_ignore_ascii_case(name))
    {
        return true;
    }
    if PENDING
        .iter()
        .any(|pending| pending.eq_ignore_ascii_case(name))
    {
        return false;
    }
    scenarios == "all"
        || scenarios.split(',').any(|item| {
            name.split('-')
                .next()
                .is_some_and(|group| item.eq_ignore_ascii_case(group))
        })
}

pub fn line(out: &mut String, text: &str) {
    out.push_str(text);
    out.push('\n');
}

pub fn scenario(out: &mut String, name: &str) {
    let _ = writeln!(out, "== {name}");
}

pub fn f(value: f32) -> String {
    format!("{:08x}", value.to_bits())
}

pub fn d(value: f64) -> String {
    format!("{:016x}", value.to_bits())
}

pub fn v(value: Vector) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

pub fn m(value: Matrix3) -> String {
    format!(
        "{} {} {} {} {} {} {} {} {}",
        f(value.m00),
        f(value.m01),
        f(value.m02),
        f(value.m10),
        f(value.m11),
        f(value.m12),
        f(value.m20),
        f(value.m21),
        f(value.m22)
    )
}

pub fn t(value: Transform) -> String {
    format!("{} {}", m(value.orientation), v(value.translation))
}

pub fn b(value: bool) -> i32 {
    value as i32
}

pub fn text(value: &Rc<FormattedText>) -> String {
    let size = value.get_flattened_size();
    let mut buffer = vec![0u8; size as usize];
    let written = value.flatten(&mut buffer, size);
    let used = if written < 0 {
        0
    } else {
        (written as usize).min(buffer.len())
    };
    let bytes: String = buffer[..used]
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect();
    format!("{} {} {}", value.string_id.get().0, written, bytes)
}
