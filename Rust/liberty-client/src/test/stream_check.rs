use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::remote_server::RemoteServerModule;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::TestDriver;
use glam::Quat;
use liberty_files::file_systems::FileSystem;
use liberty_game::TestServer;
use liberty_game::common::ServerClock;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use std::cell::RefCell;
use std::fmt::Write;

thread_local! {
    static STREAM_CHECK: RefCell<StreamCheck> = RefCell::new(StreamCheck {
        path: TestDriver::variable("LIBERTY_TEST_STREAM"),
        text: String::new(),
        system: SystemId::none(),
        next_sample: 0.0,
        next_rate: 0.0,
        updates: 0,
    });
}

pub struct StreamCheck {
    path: Option<String>,
    text: String,
    system: SystemId,
    next_sample: f64,
    next_rate: f64,
    updates: u64,
}

impl StreamCheck {
    const SAMPLE_PERIOD: f64 = 0.1;
    const RATE_PERIOD: f64 = 1.0;
    pub fn received() {
        STREAM_CHECK.with(|check| check.borrow_mut().updates += 1);
    }
    pub fn updates() -> u64 {
        STREAM_CHECK.with(|check| check.borrow().updates)
    }
    pub fn update() {
        STREAM_CHECK.with(|check| check.borrow_mut().sample());
    }
    fn sample(&mut self) {
        let Some(path) = self.path.clone() else {
            return;
        };
        self.system = Player::system();
        let Some(player) = Space::get_player().filter(|_| TestDriver::in_control_in_space()) else {
            return;
        };
        let wall = TestServer::wall_clock();
        if self.text.is_empty() && self.next_rate == 0.0 {
            let _ = writeln!(
                self.text,
                "A\t{}",
                TestDriver::account().unwrap_or_default()
            );
        }
        if self.updates > 0
            && wall >= self.next_sample
            && let Some(system) =
                Universe::get_system(self.system).and_then(|system| system.get_nickname())
        {
            self.next_sample = wall + Self::SAMPLE_PERIOD;
            let _ = writeln!(
                self.text,
                "S\t{wall:.4}\t{:.4}\t{system}",
                ServerClock::render_time()
            );
            let center = player.get_position();
            for object in Autopilot::objects(ObjectKind::Ship) {
                if Autopilot::same(&object, &player) {
                    continue;
                }
                let position = object.get_position();
                let orientation = Quat::from_mat3(&object.get_orientation());
                let _ = writeln!(
                    self.text,
                    "O\t{}\t{:.3}\t{:.3}\t{:.3}\t{:.6}\t{:.6}\t{:.6}\t{:.6}\t{:.1}",
                    object.get_id().value,
                    position.x,
                    position.y,
                    position.z,
                    orientation.x,
                    orientation.y,
                    orientation.z,
                    orientation.w,
                    position.distance(center)
                );
            }
        }
        if wall >= self.next_rate {
            self.next_rate = wall + Self::RATE_PERIOD;
            let received = RemoteServerModule::current()
                .server
                .statistics()
                .bytes_received;
            let _ = writeln!(self.text, "B\t{wall:.4}\t{received}\t{}", self.updates);
            let _ = FileSystem::append_all_bytes(&path, self.text.as_bytes());
            self.text.clear();
        }
    }
}
