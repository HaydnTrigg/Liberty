use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::MissionNag;
use crate::content::mission_scripts::MissionNagBase;
use crate::content::mission_scripts::MissionNags;
use crate::content::mission_scripts::MissionState;
use crate::content::mission_scripts::message_as;
use crate::content::mission_scripts::message_is;
use crate::content::mission_scripts::mission_nag_say;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::CommResult;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::CommCompleteMessage;
use crate::server::messages::DockedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpOutMessage;
use crate::server::messages::TimerExpiredMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::TypeId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct MissionDistanceNag {
    pub this: Weak<Self>,
    pub base: MissionNagBase,
    pub mission: Option<Weak<dyn MissionBase>>,
    pub target: Cell<ObjectId>,
    pub distance: Cell<f32>,
    pub failure_text: Cell<StringId>,
    pub target_position: Cell<Vector>,
    pub last_player_position: Cell<Vector>,
    pub approach: Cell<f32>,
    pub has_position: Cell<bool>,
    pub in_combat: Cell<bool>,
    pub out_of_combat: Cell<bool>,
    pub is_mission_area_nag: Cell<bool>,
    pub timer_id: Cell<u32>,
    pub is_timer_running: Cell<bool>,
    pub nags_left: Cell<i32>,
}

impl MissionDistanceNag {
    pub fn new(mission: Rc<dyn MissionBase>) -> Rc<Self> {
        let nag = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: MissionNagBase::new(),
            mission: Some(Rc::downgrade(&mission)),
            target: Cell::new(ObjectId::default()),
            distance: Cell::new(2000.0),
            failure_text: Cell::new(MissionBaseBase::DEFAULT_RESULT_TEXT),
            target_position: Cell::new(Vector::default()),
            last_player_position: Cell::new(Vector::default()),
            approach: Cell::new(0.0),
            has_position: Cell::new(false),
            in_combat: Cell::new(false),
            out_of_combat: Cell::new(true),
            is_mission_area_nag: Cell::new(false),
            timer_id: Cell::new(0),
            is_timer_running: Cell::new(false),
            nags_left: Cell::new(MissionNags::NAG_COUNT),
        });
        {
            let mut events = nag.base.events.borrow_mut();
            events.push(TypeId::of::<HeartbeatMessage>());
            events.push(TypeId::of::<CommCompleteMessage>());
            events.push(TypeId::of::<TimerExpiredMessage>());
            events.push(TypeId::of::<TradelaneEnterMessage>());
            events.push(TypeId::of::<JumpOutMessage>());
            events.push(TypeId::of::<DockedMessage>());
        }
        nag
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn mission(&self) -> Rc<dyn MissionBase> {
        self.mission
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The nag's mission is gone.")
    }
    fn start_timer(&self, player: &Rc<ContentPlayer>) {
        self.last_player_position.set(player.get_position());
        self.approach.set(MissionNags::NAG_APPROACH);
        self.timer_id.set(ContentModule::next_timer_id());
        let expired = TimerExpiredMessage::new();
        expired.id.set(self.timer_id.get());
        GameApi::set_timer(
            self.mission().mission_base().id,
            &expired,
            MissionNags::NAG_TIME,
        );
    }
    pub fn count_nag(&self) -> bool {
        self.nags_left.set(self.nags_left.get() - 1);
        if self.nags_left.get() == 0 {
            self.mission()
                .set_result(MissionState::Failed, self.failure_text.get());
            return false;
        }
        true
    }
}

impl MissionNag for MissionDistanceNag {
    fn mission_nag_base(&self) -> &MissionNagBase {
        &self.base
    }
    fn mission_nag_rc(&self) -> Rc<dyn MissionNag> {
        self.rc()
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        let Some(info) = SystemInfo::get(self.base.system.get()) else {
            return;
        };
        let Some(player) = ContentPlayer::find(self.base.client.get()) else {
            return;
        };
        if !player.get_ship_id().is_valid() {
            return;
        }
        if message_is::<HeartbeatMessage>(message) {
            if self.target.get().is_valid() {
                let mut orientation = Matrix3::default();
                let mut target_position = self.target_position.get();
                SpaceObjects::get_location_orientation(
                    self.target.get(),
                    &mut target_position,
                    &mut orientation,
                );
                self.target_position.set(target_position);
            }
            if !self.is_timer_running.get()
                && (self.target_position.get() - player.get_position()).magnitude_squared()
                    > self.distance.get() * self.distance.get()
            {
                self.last_player_position.set(player.get_position());
                self.is_timer_running.set(true);
                self.approach.set(MissionNags::NAG_APPROACH);
                self.timer_id.set(ContentModule::next_timer_id());
                let expired = TimerExpiredMessage::new();
                expired.id.set(self.timer_id.get());
                GameApi::set_timer(
                    self.mission().mission_base().id,
                    &expired,
                    MissionNags::NAG_TIME,
                );
            }
        } else if let Some(comm) = message_as::<CommCompleteMessage>(message) {
            if (self.base.speaker.get() == comm.sender.get() || !comm.sender.get().is_valid())
                && self.base.last_line.get() == comm.line.get()
                && comm.result.get() == CommResult::Said
                && !self.count_nag()
            {}
        } else if let Some(expired) = message_as::<TimerExpiredMessage>(message) {
            if !self.is_timer_running.get() || expired.id.get() != self.timer_id.get() {
                return;
            }
            let moved = (self.last_player_position.get() - self.target_position.get()).magnitude();
            let current = (player.get_position() - self.target_position.get()).magnitude();
            if moved - current >= self.approach.get() || current <= self.distance.get() {
                self.timer_id.set(0);
                self.is_timer_running.set(false);
                self.nags_left.set(MissionNags::NAG_COUNT);
                return;
            }
            self.last_player_position.set(player.get_position());
            if self.target.get().is_valid() {
                let mut r#type = ObjectType::None;
                if SpaceObjects::get_type(self.target.get(), &mut r#type) {
                    if r#type.is_ship() {
                        let npc = info.find_npc_ship(self.target.get());
                        if let Some(npc) = npc {
                            if npc.is_in_combat() && self.in_combat.get() {
                                self.say("nag_dst_ship");
                            } else if !npc.is_in_combat() && self.out_of_combat.get() {
                                self.say("nag_pos");
                            } else {
                                self.is_timer_running.set(false);
                            }
                        }
                    } else if r#type == ObjectType::Station || r#type == ObjectType::DockingRing {
                        self.say("nag_dst_base");
                    } else if r#type == ObjectType::JumpHole {
                        self.say("nag_dst_hole");
                    } else if r#type.is_gate() {
                        self.say("nag_dst_gate");
                    } else if r#type == ObjectType::TradelaneRing {
                        self.say("nag_dst_tl");
                    }
                }
            } else {
                self.say("nag_pos");
            }
            if self.is_timer_running.get() {
                self.start_timer(&player);
            }
        } else if let Some(jump) = message_as::<JumpOutMessage>(message) {
            let mut r#type = ObjectType::None;
            if SpaceObjects::get_type(self.target.get(), &mut r#type)
                && r#type.is_gate()
                && self.target.get() == jump.gate.get()
                && player.get_ship_id() == jump.ship.get()
            {
                self.base.done.set(true);
            }
        } else if let Some(lane) = message_as::<TradelaneEnterMessage>(message) {
            if self.target.get() == lane.base.first_ring.get()
                && player.get_ship_id() == lane.base.ship.get()
            {
                self.base.done.set(true);
            }
        } else if let Some(dock) = message_as::<DockedMessage>(message) {
            let mut r#type = ObjectType::None;
            if dock.ship.get() == player.get_ship_id()
                && dock.ship.get().is_valid()
                && SpaceObjects::get_type(self.target.get(), &mut r#type)
            {
                let mut docking_target = BaseId::none();
                SpaceObjects::get_docking_target(self.target.get(), &mut docking_target);
                if (r#type == ObjectType::Station
                    && dock.target.get().is_valid()
                    && docking_target == dock.target.get())
                    || (r#type == ObjectType::DockingRing && self.target.get() == dock.host.get())
                {
                    self.base.done.set(true);
                }
            }
        }
    }
    fn say(&self, line_name: &str) {
        let player = ContentPlayer::find(self.base.client.get());
        let npc = if self.base.speaker.get().is_valid() {
            self.mission().find_ship(self.base.speaker.get())
        } else {
            None
        };
        let ship = player.and_then(|player| player.ship.borrow().clone());
        let follows = match (&npc, &ship) {
            (Some(npc), Some(ship)) => {
                npc.npc_directives_base().leader.get() == ship.npc_directives_base().leader.get()
                    && npc.npc_directives_base().leader.get() != -1
            }
            _ => false,
        };
        if !follows {
            if !self.has_position.get() {
                mission_nag_say(self, line_name);
            } else if !self.is_mission_area_nag.get() {
                mission_nag_say(self, "nag_pos");
            } else {
                mission_nag_say(self, "nag_leaving_mission_area");
            }
        }
        if !self.base.speaker.get().is_valid() {
            self.count_nag();
        }
    }
}
