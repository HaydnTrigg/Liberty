use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Quaternion;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;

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

pub fn v(value: Vector) -> String {
    format!("({} {} {})", f(value.x), f(value.y), f(value.z))
}

pub fn q(value: Quaternion) -> String {
    format!(
        "({} {} {} {})",
        f(value.w),
        f(value.x),
        f(value.y),
        f(value.z)
    )
}

pub fn m(value: Matrix3) -> String {
    format!(
        "[{} {} {} / {} {} {} / {} {} {}]",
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
    format!("{{{} {}}}", m(value.orientation), v(value.translation))
}

pub fn b(value: bool) -> &'static str {
    if value { "True" } else { "False" }
}
