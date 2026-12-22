use crate::ClientMain;
use crate::bases::LocationController;
use crate::screens::NeuroNetMissionVendor;
use crate::screens::Player;
use crate::test::RouteSteps;
use crate::test::TestDriver;

pub struct MissionTest;

impl MissionTest {
    pub const OFFER_TIME: u64 = 10000;
    pub const ANSWER_TIME: u64 = 10000;
    pub async fn accept_first_job() {
        let mut wait_start = 0;
        let mut accepted = 0;
        RouteSteps::when(|| Self::accept(&mut wait_start, &mut accepted)).await;
    }
    fn accept(wait_start: &mut u64, accepted: &mut u32) -> bool {
        let now = TestDriver::milliseconds();
        if !TestDriver::idle_in_base() {
            *wait_start = now;
            return false;
        }
        let missions = LocationController::instance().get_missions(Player::get_base());
        if *accepted == 0 {
            let Some(mission) = missions.record_at(0) else {
                if now.wrapping_sub(*wait_start) > Self::OFFER_TIME {
                    TestDriver::finish(
                        false,
                        Some(&format!(
                            "the job board has no missions (reason {})",
                            NeuroNetMissionVendor::empty_reason().0
                        )),
                    );
                }
                return false;
            };
            if Player::get_objective_count() > 0 {
                TestDriver::finish(
                    false,
                    Some("the player has objectives before accepting a mission"),
                );
                return false;
            }
            *accepted = mission.get_key();
            *wait_start = now;
            let offer = mission.offer_id.get();
            TestDriver::report(&format!(
                "{} missions; accepting offer {offer} (type {}, {} credits)",
                missions.count(),
                mission.mission_type.get(),
                mission.reward.get()
            ));
            ClientMain::server().mission_response(
                offer,
                mission.response_type.get(),
                true,
                Player::client_id(),
            );
        } else if missions.find(*accepted).is_none() && Player::get_objective_count() > 0 {
            TestDriver::report(&format!(
                "the mission started, {} objective(s)",
                Player::get_objective_count()
            ));
            return true;
        } else if now.wrapping_sub(*wait_start) > Self::ANSWER_TIME {
            let why = if missions.find(*accepted).is_some() {
                "the offer is still on the job board"
            } else {
                "the mission sent no objectives"
            };
            TestDriver::finish(false, Some(why));
        }
        false
    }
}
