use crate::common::ClientId;
use crate::common::Costume;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::ai::BehaviorType;
use crate::content::comms::GcsLineParts;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::ShipAi;
use crate::server::players::Player;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use std::any::Any;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct MissionNagBase {
    pub speaker: Cell<ObjectId>,
    pub client: Cell<ClientId>,
    pub system: Cell<SystemId>,
    pub costume: RefCell<Option<Costume>>,
    pub voice: Cell<u32>,
    pub last_line: Cell<u32>,
    pub individual_name: Cell<StringId>,
    pub done: Cell<bool>,
    pub events: RefCell<Vec<TypeId>>,
}

impl MissionNagBase {
    pub fn new() -> Self {
        Self {
            speaker: Cell::new(Default::default()),
            client: Cell::new(Default::default()),
            system: Cell::new(Default::default()),
            costume: RefCell::new(Default::default()),
            voice: Cell::new(Default::default()),
            last_line: Cell::new(Default::default()),
            individual_name: Cell::new(Default::default()),
            done: Cell::new(Default::default()),
            events: RefCell::new(Default::default()),
        }
    }
}

pub trait MissionNag: Any {
    fn mission_nag_base(&self) -> &MissionNagBase;
    fn mission_nag_rc(&self) -> Rc<dyn MissionNag>;
    fn destruct(&self) {
        mission_nag_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>);
    fn wants(&self, message: &Rc<dyn ControllerMessage>) -> bool {
        let r#type = (**message).type_id();
        self.mission_nag_base().events.borrow().contains(&r#type)
    }
    fn say(&self, line_name: &str) {
        mission_nag_say(self, line_name)
    }
}

pub fn mission_nag_destruct<This: MissionNag + ?Sized>(_this: &This) {}

pub fn mission_nag_say<This: MissionNag + ?Sized>(this: &This, line_name: &str) {
    let base = this.mission_nag_base();
    let Some(player) = ContentPlayer::find(base.client.get()) else {
        return;
    };
    let ship = player.get_ship_id();
    if ship.is_valid() && ShipAi::get_behavior_id(ship) == BehaviorType::Dock {
        return;
    }
    if !base.speaker.get().is_valid() {
        let nickname = format!("{line_name}_01-");
        base.last_line
            .set(GameApi::get_nickname_id(Some(&nickname)));
        Player::send_neural_net_message(base.client.get(), base.last_line.get());
        return;
    }
    let (found, variant) = GcsLineParts::get_line_variant_variant(line_name, "-", base.voice.get());
    if !found {
        return;
    }
    base.last_line.set(GameApi::get_nickname_id(Some(&variant)));
    let receiver = ContentPlayer::find(base.client.get());
    let info = SystemInfo::get(base.system.get());
    let (Some(info), Some(receiver)) = (info, receiver) else {
        return;
    };
    if !receiver.get_ship_id().is_valid() {
        return;
    }
    let mut object_system = SystemId::none();
    SpaceObjects::get_system(base.speaker.get(), &mut object_system);
    if object_system.is_valid() && object_system == receiver.get_system_id() {
        info.send_comm(
            base.speaker.get(),
            receiver.get_ship_id(),
            base.last_line.get(),
            CommSpeaker::default(),
            0.5,
        );
    } else {
        let costume = base.costume.borrow().clone();
        info.send_comm(
            ObjectId::none(),
            receiver.get_ship_id(),
            base.last_line.get(),
            CommSpeaker {
                voice: base.voice.get(),
                costume,
                name: base.individual_name.get(),
            },
            0.5,
        );
    }
}
