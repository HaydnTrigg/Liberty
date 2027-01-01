use crate::common::FrameTiming;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::remote_server::RemoteServerModule;
use crate::test::Autopilot;
use crate::test::TestDriver;
use liberty_files::file_systems::FileSystem;
use liberty_game::TestServer;
use liberty_game::common::ServerClock;
use liberty_game::common::ai::BehaviorType;
use liberty_platform::FrameClock;
use liberty_platform::clock;
use std::cell::RefCell;
use std::fmt::Write;

thread_local! {
    static JITTER_LOG: RefCell<JitterLog> = RefCell::new(JitterLog {
        path: TestDriver::variable("LIBERTY_TEST_JITTER"),
        text: String::new(),
        frames: 0,
        answers: 0,
    });
}

pub struct JitterLog {
    path: Option<String>,
    text: String,
    frames: u32,
    answers: u32,
}

impl JitterLog {
    const RANGE: f32 = 1500.0;
    const FLUSH_FRAMES: u32 = 60;
    pub fn update() {
        JITTER_LOG.with(|log| log.borrow_mut().sample());
    }
    fn sample(&mut self) {
        let Some(path) = self.path.clone() else {
            return;
        };
        let Some(player) = Space::get_player().filter(|_| TestDriver::in_control_in_space()) else {
            return;
        };
        if ServerClock::answer_count() != self.answers {
            self.answers = ServerClock::answer_count();
            let _ = writeln!(
                self.text,
                "P\t{:.6}\t{:.6}\t{:.6}",
                TestServer::wall_clock(),
                ServerClock::round_trip(),
                ServerClock::delay()
            );
        }
        let own = player.get_position();
        let velocity = Autopilot::common_object(&player)
            .map_or_else(Default::default, |common| common.get_velocity());
        let formation = Autopilot::find_player_ship()
            .is_some_and(|ship| Autopilot::behavior(&ship) == BehaviorType::Formation);
        let ping = RemoteServerModule::current().server.ping_delay();
        let _ = writeln!(
            self.text,
            "F\t{:.6}\t{:.6}\t{:.6}\t{:.6}\t{ping}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{}",
            TestServer::wall_clock() - (clock::timestamp() - FrameClock::frame_start()),
            FrameTiming::get_delta(),
            ServerClock::render_time(),
            ServerClock::server_now(),
            own.x,
            own.y,
            own.z,
            velocity.x,
            velocity.y,
            velocity.z,
            u8::from(formation),
        );
        for object in Autopilot::objects(ObjectKind::Ship) {
            if Autopilot::same(&object, &player) {
                continue;
            }
            let position = object.get_position();
            if position.distance(own) > Self::RANGE {
                continue;
            }
            let _ = writeln!(
                self.text,
                "M\t{}\t{:.4}\t{:.4}\t{:.4}",
                object.get_id().value,
                position.x,
                position.y,
                position.z,
            );
        }
        self.frames += 1;
        if self.frames.is_multiple_of(Self::FLUSH_FRAMES) {
            let _ = FileSystem::append_all_bytes(&path, self.text.as_bytes());
            self.text.clear();
        }
    }
}
