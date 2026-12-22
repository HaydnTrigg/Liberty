use crate::ClientMain;
use crate::LoginManager;
use crate::Program;
use liberty_files::profile::ProfileFile;
use liberty_graphics::RenderPipeline;
use liberty_graphics::RenderPipelineRef;

pub struct ClientEntry;

impl ClientEntry {
    pub async fn create_pipeline() -> Option<RenderPipelineRef> {
        if !ClientMain::prepare() {
            return None;
        }
        let dacom = ProfileFile::dacom();
        RenderPipeline::create_async(dacom.section("RenderPipeline")).await
    }
    pub fn start(command_line: &str, pipeline: Option<RenderPipelineRef>) -> bool {
        Program::register_event_handlers();
        LoginManager::create();
        ClientMain::begin(command_line, pipeline)
    }
    pub fn frame() -> bool {
        ClientMain::frame()
    }
    pub fn stop() -> i32 {
        let result = ClientMain::end();
        LoginManager::destroy();
        result
    }
}
