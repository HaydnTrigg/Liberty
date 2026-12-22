pub struct Product;

impl Product {
    pub const NAME: &str = "Liberty";
    pub const INI_FILE: &str = "Liberty.ini";
    pub const REGISTRY_KEY: &str = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";
    pub const ENVIRONMENT_ERROR: &str =
        "Could not join the server or select the character - exiting Liberty";
    pub const KEYMAP_HEADER: &str = "; Liberty - User Key Commands\n";
    pub const FATAL_CAPTION: &str = "Liberty Fatal Error";
    pub const FATAL_MESSAGE: &str =
        "Liberty has encountered a fatal error and will now terminate.\n";
    pub const WARNING_CAPTION: &str = "Liberty Critical Warning";
    pub const WARNING_MESSAGE: &str = "Liberty has encountered an unknown issue.\n";
}
