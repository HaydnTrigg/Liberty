use crate::common::EngineCameraBase;
use crate::common::FrameTiming;
use crate::flight::ClientGameObject;
use crate::flight::HudTargetableObjects;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::remote_server::RemoteServerModule;
use crate::test::Autopilot;
use crate::test::TestDriver;
use glam::Vec3;
use liberty_files::file_systems::FileSystem;
use liberty_game::TestServer;
use liberty_game::common::ServerClock;
use liberty_game::common::ai::BehaviorType;
use liberty_platform::FrameClock;
use liberty_platform::clock;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;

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
        let ping = RemoteServerModule::loaded().map_or(0, |module| module.server.ping_delay());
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
        self.lead(&player);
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
    fn lead(&mut self, player: &Rc<dyn ClientGameObject>) {
        let mut target = None;
        player.get_target(&mut target);
        let Some(target) = target else {
            return;
        };
        let Some(hud) = HudTargetableObjects::current() else {
            return;
        };
        let Some(mark) = hud
            .lead_marks
            .borrow()
            .iter()
            .find(|mark| {
                mark.object
                    .get()
                    .is_some_and(|object| object.get_id() == target.get_id())
            })
            .cloned()
        else {
            return;
        };
        let Some(camera) = EngineCameraBase::current_engine_camera() else {
            return;
        };
        let drawn = target.get_position();
        let mut screen = Vec3::ZERO;
        camera.vector_to_screen(&mut screen, drawn);
        let velocity = target.get_velocity();
        let lead = mark.lead;
        let mark_screen = mark.screen_position.get();
        let _ = writeln!(
            self.text,
            "L\t{}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.4}\t{:.3}\t{:.3}\t{:.3}\t{:.3}",
            target.get_id().value,
            drawn.x,
            drawn.y,
            drawn.z,
            velocity.x,
            velocity.y,
            velocity.z,
            lead.x,
            lead.y,
            lead.z,
            mark_screen.x,
            mark_screen.y,
            screen.x,
            screen.y,
        );
    }
}
