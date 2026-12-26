pub(crate) struct ShaderCode;

impl ShaderCode {
    pub fn load(file: &str) -> &'static str {
        match file {
            "FixedFunction" => include_str!("fixed_function.wgsl"),
            "Screen" => include_str!("screen.wgsl"),
            "Text" => include_str!("text.wgsl"),
            _ => panic!("Liberty.Graphics has no shader {file}."),
        }
    }
}
