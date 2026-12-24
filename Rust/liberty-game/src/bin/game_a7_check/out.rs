use glam::{Affine3, Mat3, Vec3};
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

pub fn v(value: Vec3) -> String {
    format!("{} {} {}", f(value.x), f(value.y), f(value.z))
}

pub fn m(value: Mat3) -> String {
    format!(
        "{} {} {} {} {} {} {} {} {}",
        f(value.x_axis.x),
        f(value.y_axis.x),
        f(value.z_axis.x),
        f(value.x_axis.y),
        f(value.y_axis.y),
        f(value.z_axis.y),
        f(value.x_axis.z),
        f(value.y_axis.z),
        f(value.z_axis.z)
    )
}

pub fn t(value: Affine3) -> String {
    format!("{} {}", m(value.matrix3), v(value.translation))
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
