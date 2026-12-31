use crate::common::FrameTiming;
use crate::interface::IButtonMover;
use crate::interface::IButtonScaler;
use crate::interface::KeyMap;
use crate::interface::UserCommand;
use crate::interface::WindowCast;
use crate::interface::WindowManager;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMainButton;
use crate::screens::NeuroNetPause;
use crate::screens::PauseAction;
use crate::test::Autopilot;
use crate::test::RouteSteps;
use crate::test::TestDriver;
use crate::test::TestRoute;
use liberty_platform::VirtualKey;
use std::rc::Rc;

struct Window {
    key_map_event: UserCommand,
    name: &'static str,
}

pub struct NeuroNetWindowsRoute;

impl NeuroNetWindowsRoute {
    pub const ROUTE: TestRoute = TestRoute::new("nnwindows", || Box::pin(Self::run()));
    pub const MULTIPLAYER: TestRoute =
        TestRoute::new("mp-nnwindows", || Box::pin(Self::run_multiplayer()));
    pub const SETTLE_TIME: u64 = 300;
    pub const WINDOW_TIME: u64 = 8000;
    pub const RESEND_TIME: u64 = 2000;
    const SINGLE_PLAYER_WINDOWS: [Window; 6] = [
        Window {
            key_map_event: UserCommand::NavMap,
            name: "NeuroNetNavMap",
        },
        Window {
            key_map_event: UserCommand::Inventory,
            name: "NN_Inventory",
        },
        Window {
            key_map_event: UserCommand::StoryStar,
            name: "NeuroNetStoryStar",
        },
        Window {
            key_map_event: UserCommand::PlayerStatistics,
            name: "NN_PlayerInfo",
        },
        Window {
            key_map_event: UserCommand::Help,
            name: "NN_Help",
        },
        Window {
            key_map_event: UserCommand::None,
            name: "NN_Preferences",
        },
    ];
    const MULTIPLAYER_WINDOWS: [Window; 2] = [
        Window {
            key_map_event: UserCommand::ChatWindow,
            name: "ChatControl",
        },
        Window {
            key_map_event: UserCommand::GroupWindow,
            name: "NN_GroupControl",
        },
    ];
    async fn run() {
        if TestDriver::load_save() {
            TestDriver::report("save loaded");
            Self::open_windows(&Self::SINGLE_PLAYER_WINDOWS).await;
        }
    }
    async fn run_multiplayer() {
        RouteSteps::join_server().await;
        Self::open_windows(&Self::MULTIPLAYER_WINDOWS).await;
    }
    async fn open_windows(windows: &[Window]) {
        RouteSteps::when(TestDriver::idle_in_base).await;
        TestDriver::report("in the base");
        for place in ["in the base", "in space"] {
            if place == "in space" {
                RouteSteps::when(TestDriver::launch_and_fly).await;
            }
            for window in windows {
                Self::open_and_close(window, place).await;
            }
        }
        TestDriver::finish(true, None);
    }
    async fn open_and_close(window: &Window, place: &str) {
        let since = |time: u64| Autopilot::game_now().wrapping_sub(time);
        let settling = Autopilot::game_now();
        RouteSteps::when(|| {
            if Self::idle() {
                return since(settling) > Self::SETTLE_TIME;
            }
            if since(settling) > Self::WINDOW_TIME {
                TestDriver::finish(
                    false,
                    Some(&format!("the neural net is not available {place}")),
                );
            }
            false
        })
        .await;
        Self::open(window);
        let opening = Autopilot::game_now();
        let mut last_sent = opening;
        RouteSteps::when(|| {
            if Self::is_open(window) {
                return true;
            }
            if since(opening) > Self::WINDOW_TIME {
                TestDriver::finish(
                    false,
                    Some(&format!("{} did not open {place}", window.name)),
                );
            } else if since(last_sent) > Self::RESEND_TIME && Self::idle() {
                Self::open(window);
                last_sent = Autopilot::game_now();
            }
            false
        })
        .await;
        TestDriver::report(&format!("{} open {place}", window.name));
        Self::close(window);
        RouteSteps::until(
            || Self::is_closed(window),
            Self::WINDOW_TIME,
            &format!("{} did not close {place}", window.name),
        )
        .await;
    }
    fn buttons_moving() -> bool {
        NeuroNetMainButton::opened().is_some_and(|opened| {
            IButtonMover::is_active(&*opened) || IButtonScaler::is_active(&*opened)
        })
    }
    fn pause_window() -> Option<Rc<NeuroNetPause>> {
        WindowManager::find_by_type(Some("NN_Pause"))
            .and_then(|window| NeuroNetPause::cast_window(&window))
    }
    fn idle() -> bool {
        !NeuroNet::is_unavailable()
            && !NeuroNet::is_window_open()
            && !Self::buttons_moving()
            && Self::pause_window().is_none()
            && WindowManager::find(Some("NN_Preferences")).is_none()
    }
    fn open(asked: &Window) {
        KeyMap::send_event(
            if asked.key_map_event != UserCommand::None {
                asked.key_map_event
            } else {
                UserCommand::Pause
            },
            false,
        );
    }
    fn is_shown(asked: &Window) -> bool {
        WindowManager::find(Some(asked.name))
            .is_some_and(|window| window.window3d_base().visible.get())
    }
    fn is_open(asked: &Window) -> bool {
        if asked.key_map_event != UserCommand::None {
            return NeuroNet::is_window_open() && !Self::buttons_moving() && Self::is_shown(asked);
        }
        if let Some(pause) = Self::pause_window() {
            pause.perform_action(PauseAction::Options);
        }
        WindowManager::find(Some(asked.name)).is_some() && Self::pause_window().is_none()
    }
    fn close(asked: &Window) {
        if asked.key_map_event != UserCommand::None {
            KeyMap::send_event(asked.key_map_event, false);
        } else {
            TestDriver::post_key(VirtualKey::Escape);
        }
    }
    fn is_closed(asked: &Window) -> bool {
        if asked.key_map_event != UserCommand::None {
            return !NeuroNet::is_window_open() && !Self::is_shown(asked);
        }
        WindowManager::find(Some(asked.name)).is_none() && !FrameTiming::is_suspended()
    }
}
