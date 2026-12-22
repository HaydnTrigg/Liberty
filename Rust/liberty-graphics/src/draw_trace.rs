#[derive(Default, Debug, Clone)]
pub struct DrawTrace {
    lines: Vec<String>,
}

impl DrawTrace {
    pub fn new() -> Self {
        Self::default()
    }

    pub fn lines(&self) -> &[String] {
        &self.lines
    }

    pub fn lines_mut(&mut self) -> &mut Vec<String> {
        &mut self.lines
    }

    pub fn record(&mut self, line: &str) {
        self.lines.push(line.to_string());
    }
}
