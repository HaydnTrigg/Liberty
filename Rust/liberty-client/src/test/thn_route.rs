use crate::ClientConfig;
use crate::test::AlchemyRoute;
use crate::test::TestDriver;
use crate::test::TestRoute;
use crate::test::ThornRecorder;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornPlayer;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
struct Totals {
    scripts: usize,
    entities: usize,
    events: usize,
    calls: usize,
    failed: Vec<String>,
}

pub struct ThnRoute;

impl ThnRoute {
    pub const ROUTE: TestRoute = TestRoute::new("thn", || Box::pin(Self::run()));
    pub const PLAY_TIME: u32 = 30000;
    pub const PLAY_CALLS: usize = 400;
    pub const UPDATE_MILLISECONDS: u32 = 33;
    fn play(engine: &ThornPlayer) -> usize {
        let calls = Rc::new(RefCell::new(Vec::new()));
        let events = Rc::new(engine.events());
        let bound: Vec<_> = engine
            .entities()
            .into_iter()
            .filter(|entity| entity.base().entity_type.get() != ThornEntityType::MotionPath)
            .collect();
        for entity in &bound {
            let label = entity.base().label.borrow().clone();
            entity.bind(Rc::new(ThornRecorder::new(
                label.unwrap_or_else(|| entity.base().index().to_string()),
                calls.clone(),
                events.clone(),
            )));
        }

        engine.start(0);
        let mut time = 0;
        while time <= engine.duration() + 1000
            && time < Self::PLAY_TIME
            && calls.borrow().len() < Self::PLAY_CALLS
        {
            engine.update(Self::UPDATE_MILLISECONDS as i32);
            time += Self::UPDATE_MILLISECONDS;
        }
        engine.stop();

        for entity in &bound {
            entity.release();
        }
        calls.borrow().len()
    }
    fn read(path: &str, totals: &mut Totals) {
        let engine = ThornPlayer::new();
        if DataFolder::read_all_bytes(path).is_some_and(|bytes| engine.read(Some(&bytes), path)) {
            totals.scripts += 1;
            totals.entities += engine.entities().len();
            totals.events += engine.events().len();
            totals.calls += Self::play(&engine);
        } else {
            totals.failed.push(path.to_string());
        }
        engine.read(None, "");
    }
    fn reads_copy(bytes: &[u8]) -> bool {
        let path = FileSystem::join(
            &std::env::temp_dir().to_string_lossy(),
            "liberty-thn-route.thn",
        );
        if FileSystem::write_all_bytes(&path, bytes).is_err() {
            return false;
        }

        let engine = ThornPlayer::new();
        let read = engine.load_script(&path);
        engine.read(None, "");
        let _ = FileSystem::delete_file(&path);
        read
    }
    fn check_changed_script(root: &str) -> bool {
        match FileSystem::read_all_bytes(&format!("{root}\\SCRIPTS\\INTRO\\gasminer3.thn")) {
            Ok(bytes) if !bytes.is_empty() => {
                Self::reads_copy(&bytes) && !Self::reads_copy(&bytes[..bytes.len() - 1])
            }
            _ => false,
        }
    }
    async fn run() {
        let root = ClientConfig::current().data_path.borrow().clone();
        if !Self::check_changed_script(&root) {
            TestDriver::finish(
                false,
                Some("a copy of gasminer3.thn was not read, or one a byte short was"),
            );
            return;
        }
        let begin = TestDriver::milliseconds();
        let mut files = Vec::new();
        AlchemyRoute::find_files(&root, "", ".thn", &mut files);
        let mut totals = Totals::default();
        for file in &files {
            Self::read(file, &mut totals);
        }
        TestDriver::report(&format!(
            "{} scripts read and played ({} entities, {} events, {} calls), {} ms",
            totals.scripts,
            totals.entities,
            totals.events,
            totals.calls,
            TestDriver::milliseconds() - begin
        ));
        if !totals.failed.is_empty() || totals.scripts == 0 {
            TestDriver::finish(
                false,
                Some(
                    &totals
                        .failed
                        .first()
                        .map_or("no scripts".to_string(), |failed| {
                            format!("{failed} was not read")
                        }),
                ),
            );
            return;
        }
        TestDriver::finish(true, None);
    }
}
