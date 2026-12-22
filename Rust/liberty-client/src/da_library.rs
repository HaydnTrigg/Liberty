use crate::ClientMain;
use crate::audio::ClientSoundManager;
use crate::audio::ClientStreamer;
use liberty_audio::AudioEngine;
use liberty_audio::Streamer;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::SceneEngine;
use liberty_files::file_systems::FileSystem;
use liberty_files::profile::ProfileFile;
use liberty_game::common::StringId;
use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibrary;
use liberty_platform::Host;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;

pub struct DALibrary;

impl DALibrary {
    const WARNING_SOUND_INIT_FAILED: StringId = StringId(211);
    const DEFAULT_STREAMER_BUFFER_TIME: f32 = 0.0;
    pub fn set_configuration() -> bool {
        if FileSystem::file_exists("DACOM.INI") {
            return ProfileFile::open_dacom("DACOM.INI");
        }

        ProfileFile::open_dacom(&FileSystem::join(
            &Host::base_directory().to_string_lossy(),
            "DACOM.INI",
        ))
    }
    fn start_sound() -> bool {
        let mut started = AudioEngine::start(ClientMain::muted());

        if ClientSoundManager::is_available() && !ClientSoundManager::current().startup() {
            started = false;
            ClientSoundManager::current().shutdown();
            ClientSoundManager::set_current(None);
        }

        ClientStreamer::set_started(Streamer::initialize(Self::DEFAULT_STREAMER_BUFFER_TIME));
        started && ClientStreamer::started()
    }
    pub fn startup(pipeline: Option<RenderPipelineRef>) -> bool {
        if !Self::set_configuration() {
            Log::error("creating DACOM with INI file");
            return false;
        }

        let mut result = true;

        let Some(pipeline) = pipeline else {
            ClientMain::fatal_error(ClientMain::NO_DIRECT_X_TEXT_ID, None);
        };
        let dacom = ProfileFile::dacom();
        let textures = TextureLibrary::new(
            dacom.section("TextureLibrary"),
            dacom.section("TextureFormatMaps"),
            &pipeline,
        );
        RenderHost::start(&pipeline, &textures);
        ClientSoundManager::set_current(Some(ClientSoundManager::new()));

        if !Self::start_sound() {
            result = ClientMain::critical_warning(Self::WARNING_SOUND_INIT_FAILED, None);
        }

        let engine = SceneEngine::new();
        EngineHost::set_engine(engine.clone());
        engine.add_component(RenderHost::create_deformables(&engine));
        engine.add_component(RenderHost::renderer());
        engine.add_component(RenderHost::wires());

        result
    }
    pub fn shutdown() {
        if RenderHost::started() {
            RenderHost::alchemy().runtime().effect_library().shutdown();
            RenderHost::alchemy().nodes().clear_nodes();
        }

        if ClientStreamer::started() {
            Streamer::shutdown();
            ClientStreamer::set_started(false);
        }

        if ClientSoundManager::is_available() {
            ClientSoundManager::current().shutdown();
            ClientSoundManager::set_current(None);
        }
        AudioEngine::stop();

        if RenderHost::started() {
            RenderHost::pipeline().borrow_mut().dispose();
            RenderHost::stop();
        }
        EngineHost::set_engine(SceneEngine::new());
    }
}
