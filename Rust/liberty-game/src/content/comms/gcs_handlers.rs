use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::comms::GcsChatterHandler;
use crate::content::comms::GcsCombatEvent;
use crate::content::comms::GcsCombatHandler;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerKind;
use crate::content::comms::GcsPhantomHandler;
use crate::content::comms::GcsSettings;
use crate::content::space::NpcGroups;
use crate::content::systems::SystemInfo;
use std::rc::Rc;

pub struct GcsHandlers;

impl GcsHandlers {
    pub const PHANTOM_RADIUS: f32 = 2500.0;
    pub const HAIL_SECONDS: i32 = 30;
    pub const CHATTER_DISTANCE_SQUARED: f32 = 6250000.0;
    pub const CHATTER_CHANCE: f32 = 0.008333334;
    pub const CHATTER_RUMOR_CHANCE: f32 = 0.033333335;
    pub const CHATTER_WING_CHANCE: f32 = 0.2;
    pub const HAIL_TIMER: u32 = 1;
    pub fn require(kind: GcsHandlerKind) -> Rc<dyn GcsHandler> {
        Self::get_handler(kind).expect("No comm handler has this kind.")
    }
    pub fn get_handler(kind: GcsHandlerKind) -> Option<Rc<dyn GcsHandler>> {
        let module = ContentModule::current();
        let existing = module.gcs_handlers_by_kind.borrow().get(&kind).cloned();
        if let Some(existing) = existing {
            return Some(existing);
        }

        let handler: Rc<dyn GcsHandler> = match kind {
            GcsHandlerKind::Phantom => GcsPhantomHandler::new(),
            GcsHandlerKind::Combat => GcsCombatHandler::new(),
            GcsHandlerKind::Chatter => GcsChatterHandler::new(),
        };

        module
            .gcs_handlers_by_kind
            .borrow_mut()
            .insert(kind, handler.clone());
        Some(handler)
    }
    pub fn is_group_in_combat(npc: &Rc<NpcShip>) -> bool {
        let group = NpcGroups::collect_followers(npc.get_leader_id());
        for ship in group {
            if ship.is_in_combat() {
                return true;
            }
        }
        false
    }
    pub fn handle_combat_event(
        system: Option<&Rc<SystemInfo>>,
        kind: GcsEventKind,
        sender: ObjectId,
        receiver: ObjectId,
    ) {
        GcsSettings::add_history(kind, sender, receiver);

        let event = GcsCombatEvent::new(system, kind);
        event.gcs_comm_event_base().sender.set(sender);
        event.gcs_comm_event_base().receiver.set(receiver);
        ContentModule::current()
            .gcs_manager
            .handle(&(event as Rc<dyn GcsEvent>));
    }
}
