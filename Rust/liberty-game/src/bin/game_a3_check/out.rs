use glam::{Affine3, Mat3, Quat, Vec3};

pub struct Out {
    pub text: String,
    filter: Vec<String>,
}

impl Out {
    pub fn new(filter: Vec<String>) -> Self {
        Self {
            text: String::new(),
            filter,
        }
    }

    pub fn scenario(&mut self, name: &str) -> bool {
        if !self.filter.is_empty() && !self.filter.iter().any(|f| f == name) {
            return false;
        }
        self.text.push_str("== ");
        self.text.push_str(name);
        self.text.push('\n');
        true
    }

    pub fn line(&mut self, text: &str) {
        self.text.push_str(text);
        self.text.push('\n');
    }
}

pub fn f(value: f32) -> String {
    format!("{:08X}", value.to_bits())
}

pub fn d(value: f64) -> String {
    format!("{:016X}", value.to_bits())
}

pub fn v(value: Vec3) -> String {
    format!("({} {} {})", f(value.x), f(value.y), f(value.z))
}

pub fn q(value: Quat) -> String {
    format!(
        "({} {} {} {})",
        f(value.w),
        f(value.x),
        f(value.y),
        f(value.z)
    )
}

pub fn m(value: Mat3) -> String {
    format!(
        "[{} {} {} / {} {} {} / {} {} {}]",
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
    format!("{{{} {}}}", m(value.matrix3), v(value.translation))
}

pub fn b(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}
