#[cfg(feature = "testing")]
mod account_id_route;
#[cfg(feature = "testing")]
mod alchemy_route;
#[cfg(feature = "testing")]
mod attitude_route;
#[cfg(feature = "testing")]
mod audio_route;
#[cfg(feature = "testing")]
mod autopilot;
#[cfg(feature = "testing")]
mod background_route;
#[cfg(feature = "testing")]
mod bar_route;
#[cfg(feature = "testing")]
mod benchmark_route;
#[cfg(feature = "testing")]
mod camera_route;
#[cfg(feature = "testing")]
mod camera_speed_route;
#[cfg(feature = "testing")]
mod census_route;
#[cfg(feature = "testing")]
mod chat_route;
#[cfg(feature = "testing")]
mod cockpit_route;
#[cfg(feature = "testing")]
mod collide_route;
#[cfg(feature = "testing")]
mod collision_log;
#[cfg(feature = "testing")]
mod combat_route;
#[cfg(feature = "testing")]
mod contraband_route;
#[cfg(feature = "testing")]
mod cruise_strafe_kill_route;
#[cfg(feature = "testing")]
mod death_route;
#[cfg(feature = "testing")]
mod dock_route;
#[cfg(feature = "testing")]
mod docking_route;
#[cfg(feature = "testing")]
mod fly_route;
#[cfg(feature = "testing")]
mod formation_jitter_route;
#[cfg(feature = "testing")]
mod frames_route;
#[cfg(feature = "testing")]
mod freeplay_route;
#[cfg(feature = "testing")]
mod friendly_fire_route;
#[cfg(feature = "testing")]
mod gate_check;
#[cfg(feature = "testing")]
mod gate_route;
#[cfg(feature = "testing")]
mod input_route;
#[cfg(feature = "testing")]
mod jitter_log;
#[cfg(feature = "testing")]
mod jump_route;
#[cfg(feature = "testing")]
mod lane_attack_route;
#[cfg(feature = "testing")]
mod level_progress_route;
#[cfg(feature = "testing")]
mod level_up_route;
#[cfg(feature = "testing")]
mod market_test;
#[cfg(feature = "testing")]
mod market_test_purchase;
#[cfg(feature = "testing")]
mod meet_route;
#[cfg(feature = "testing")]
mod menu_route;
#[cfg(feature = "testing")]
mod mission_accept_route;
#[cfg(feature = "testing")]
mod mission_battle_route;
#[cfg(feature = "testing")]
mod mission_run_route;
#[cfg(feature = "testing")]
mod mission_test;
#[cfg(feature = "testing")]
mod movies_route;
#[cfg(feature = "testing")]
mod multiplayer_equipment_route;
#[cfg(feature = "testing")]
mod multiplayer_forgery_route;
#[cfg(feature = "testing")]
mod multiplayer_menu_route;
#[cfg(feature = "testing")]
mod multiplayer_new_character_route;
#[cfg(feature = "testing")]
mod multiplayer_preview_route;
#[cfg(feature = "testing")]
mod multiplayer_relog_route;
#[cfg(feature = "testing")]
mod multiplayer_route;
#[cfg(feature = "testing")]
mod multiplayer_trade_route;
#[cfg(feature = "testing")]
mod network_quality_route;
#[cfg(feature = "testing")]
mod neuro_net_windows_route;
#[cfg(feature = "testing")]
mod new_game_route;
#[cfg(feature = "testing")]
mod option_rows_route;
#[cfg(feature = "testing")]
mod packet_delay;
#[cfg(feature = "testing")]
mod patrol;
#[cfg(feature = "testing")]
mod pause_route;
#[cfg(feature = "testing")]
#[cfg(feature = "testing")]
mod ram_route;
#[cfg(feature = "testing")]
mod relocate_route;
#[cfg(feature = "testing")]
mod room_check;
#[cfg(feature = "testing")]
mod route_steps;
#[cfg(feature = "testing")]
mod session_leaks;
#[cfg(feature = "testing")]
mod single_player_mission_route;
#[cfg(feature = "testing")]
mod single_player_save_route;
#[cfg(feature = "testing")]
mod single_player_sessions_route;
#[cfg(feature = "testing")]
mod solar_fire_route;
#[cfg(feature = "testing")]
mod story_route;
#[cfg(feature = "testing")]
mod story_scene_route;
#[cfg(feature = "testing")]
mod story_shop;
#[cfg(feature = "testing")]
mod stream_check;
#[cfg(feature = "testing")]
mod sub_target_route;
#[cfg(feature = "testing")]
mod surroundings;
#[cfg(feature = "testing")]
mod test_driver;
#[cfg(feature = "testing")]
mod test_route;
#[cfg(feature = "testing")]
mod thn_route;
#[cfg(feature = "testing")]
mod thorn_recorder;
#[cfg(feature = "testing")]
mod trade_lane_route;
#[cfg(feature = "testing")]
mod trade_run_route;
#[cfg(feature = "testing")]
mod vendors_route;
#[cfg(feature = "testing")]
mod waypoint_route;
#[cfg(feature = "testing")]
mod wreck_run_route;

#[cfg(feature = "testing")]
pub use account_id_route::*;
#[cfg(feature = "testing")]
pub use alchemy_route::*;
#[cfg(feature = "testing")]
pub use attitude_route::*;
#[cfg(feature = "testing")]
pub use audio_route::*;
#[cfg(feature = "testing")]
pub use autopilot::*;
#[cfg(feature = "testing")]
pub use background_route::*;
#[cfg(feature = "testing")]
pub use bar_route::*;
#[cfg(feature = "testing")]
pub use benchmark_route::*;
#[cfg(feature = "testing")]
pub use camera_route::*;
#[cfg(feature = "testing")]
pub use camera_speed_route::*;
#[cfg(feature = "testing")]
pub use census_route::*;
#[cfg(feature = "testing")]
pub use chat_route::*;
#[cfg(feature = "testing")]
pub use cockpit_route::*;
#[cfg(feature = "testing")]
pub use collide_route::*;
#[cfg(feature = "testing")]
pub use collision_log::*;
#[cfg(feature = "testing")]
pub use combat_route::*;
#[cfg(feature = "testing")]
pub use contraband_route::*;
#[cfg(feature = "testing")]
pub use cruise_strafe_kill_route::*;
#[cfg(feature = "testing")]
pub use death_route::*;
#[cfg(feature = "testing")]
pub use dock_route::*;
#[cfg(feature = "testing")]
pub use docking_route::*;
#[cfg(feature = "testing")]
pub use fly_route::*;
#[cfg(feature = "testing")]
pub use formation_jitter_route::*;
#[cfg(feature = "testing")]
pub use frames_route::*;
#[cfg(feature = "testing")]
pub use freeplay_route::*;
#[cfg(feature = "testing")]
pub use friendly_fire_route::*;
#[cfg(feature = "testing")]
pub use gate_check::*;
#[cfg(feature = "testing")]
pub use gate_route::*;
#[cfg(feature = "testing")]
pub use input_route::*;
#[cfg(feature = "testing")]
pub use jitter_log::*;
#[cfg(feature = "testing")]
pub use jump_route::*;
#[cfg(feature = "testing")]
pub use lane_attack_route::*;
#[cfg(feature = "testing")]
pub use level_progress_route::*;
#[cfg(feature = "testing")]
pub use level_up_route::*;
#[cfg(feature = "testing")]
pub use market_test::*;
#[cfg(feature = "testing")]
pub use market_test_purchase::*;
#[cfg(feature = "testing")]
pub use meet_route::*;
#[cfg(feature = "testing")]
pub use menu_route::*;
#[cfg(feature = "testing")]
pub use mission_accept_route::*;
#[cfg(feature = "testing")]
pub use mission_battle_route::*;
#[cfg(feature = "testing")]
pub use mission_run_route::*;
#[cfg(feature = "testing")]
pub use mission_test::*;
#[cfg(feature = "testing")]
pub use movies_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_equipment_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_forgery_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_menu_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_new_character_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_preview_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_relog_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_route::*;
#[cfg(feature = "testing")]
pub use multiplayer_trade_route::*;
#[cfg(feature = "testing")]
pub use network_quality_route::*;
#[cfg(feature = "testing")]
pub use neuro_net_windows_route::*;
#[cfg(feature = "testing")]
pub use new_game_route::*;
#[cfg(feature = "testing")]
pub use option_rows_route::*;
#[cfg(feature = "testing")]
pub use packet_delay::*;
#[cfg(feature = "testing")]
pub use patrol::*;
#[cfg(feature = "testing")]
pub use pause_route::*;
#[cfg(feature = "testing")]
#[cfg(feature = "testing")]
pub use ram_route::*;
#[cfg(feature = "testing")]
pub use relocate_route::*;
#[cfg(feature = "testing")]
pub use room_check::*;
#[cfg(feature = "testing")]
pub use route_steps::*;
#[cfg(feature = "testing")]
pub use session_leaks::*;
#[cfg(feature = "testing")]
pub use single_player_mission_route::*;
#[cfg(feature = "testing")]
pub use single_player_save_route::*;
#[cfg(feature = "testing")]
pub use single_player_sessions_route::*;
#[cfg(feature = "testing")]
pub use solar_fire_route::*;
#[cfg(feature = "testing")]
pub use story_route::*;
#[cfg(feature = "testing")]
pub use story_scene_route::*;
#[cfg(feature = "testing")]
pub use story_shop::*;
#[cfg(feature = "testing")]
pub use stream_check::*;
#[cfg(feature = "testing")]
pub use sub_target_route::*;
#[cfg(feature = "testing")]
pub use surroundings::*;
#[cfg(feature = "testing")]
pub use test_driver::*;
#[cfg(feature = "testing")]
pub use test_route::*;
#[cfg(feature = "testing")]
pub use thn_route::*;
#[cfg(feature = "testing")]
pub use thorn_recorder::*;
#[cfg(feature = "testing")]
pub use trade_lane_route::*;
#[cfg(feature = "testing")]
pub use trade_run_route::*;
#[cfg(feature = "testing")]
pub use vendors_route::*;
#[cfg(feature = "testing")]
pub use waypoint_route::*;
#[cfg(feature = "testing")]
pub use wreck_run_route::*;
