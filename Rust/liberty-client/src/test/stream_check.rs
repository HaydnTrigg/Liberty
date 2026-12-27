use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::remote_server::RemoteServerModule;
use crate::screens::Player;
use crate::test::Autopilot;
use crate::test::TestDriver;
use glam::Quat;
use liberty_files::file_systems::FileSystem;
use liberty_game::TestServer;
use liberty_game::common::ClientId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::fmt::Write;

thread_local! {
    static STREAM_CHECK: RefCell<StreamCheck> = RefCell::new(StreamCheck {
        path: TestDriver::variable("LIBERTY_TEST_STREAM"),
        text: String::new(),
        offsets: VecDeque::new(),
        offset: None,
        system: SystemId::none(),
        next_sample: 0.0,
        next_rate: 0.0,
        updates: 0,
    });
}

pub struct StreamCheck {
    path: Option<String>,
    text: String,
    offsets: VecDeque<(f64, f64)>,
    offset: Option<f64>,
    system: SystemId,
    next_sample: f64,
    next_rate: f64,
    updates: u64,
}

impl StreamCheck {
    const SAMPLE_PERIOD: f64 = 0.1;
    const RATE_PERIOD: f64 = 1.0;
    const OFFSET_WINDOW: f64 = 2.0;
    pub fn received(owner: ClientId, timestamp: f64) {
        STREAM_CHECK.with(|check| {
            let mut check = check.borrow_mut();
            if check.path.is_none() {
                return;
            }
            check.updates += 1;
            if owner != ClientId::none() {
                return;
            }
            let wall = TestServer::wall_clock();
            check.offsets.push_back((wall, timestamp - wall));
            while check
                .offsets
                .front()
                .is_some_and(|&(time, _)| wall - time > Self::OFFSET_WINDOW)
            {
                check.offsets.pop_front();
            }
            check.offset = check
                .offsets
                .iter()
                .map(|&(_, offset)| offset)
                .reduce(f64::max);
        });
    }
    pub fn update() {
        STREAM_CHECK.with(|check| check.borrow_mut().sample());
    }
    fn sample(&mut self) {
        let Some(path) = self.path.clone() else {
            return;
        };
        if self.system != Player::system() {
            self.system = Player::system();
            self.offsets.clear();
            self.offset = None;
        }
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
        if let Some(offset) = self.offset
            && wall >= self.next_sample
            && let Some(system) =
                Universe::get_system(self.system).and_then(|system| system.get_nickname())
        {
            self.next_sample = wall + Self::SAMPLE_PERIOD;
            let _ = writeln!(self.text, "S\t{wall:.4}\t{:.4}\t{system}", wall + offset);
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
