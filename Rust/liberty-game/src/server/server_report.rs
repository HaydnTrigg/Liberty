use liberty_platform::Log;
use liberty_platform::LogSeverity;
pub struct ServerReport;

impl ServerReport {
    pub fn log(message: &str) {
        Log::write(LogSeverity::Notice, &("LOG: ".to_string() + message));
    }
}
