use crate::common::ObjectId;
use crate::content::ContentModule;
use crate::content::ControlledObject;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcPersonality;
use crate::content::NpcShip;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsHistoryEntry;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::content::systems::SystemInfo;
use crate::game_random::GameRandom;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::rc::Rc;

pub struct GcsSettings;

impl GcsSettings {
    pub const HISTORY_LENGTH: i32 = 10;
    pub const HISTORY_RANGE_SQUARED: f32 = 100000000.0;
    pub fn set_disabled(disabled: bool) {
        ContentModule::current().gcs_enabled.set(!disabled);
    }
    pub fn is_disabled() -> bool {
        !ContentModule::current().gcs_enabled.get()
    }
    pub fn set_default_interval(interval: f64) {
        ContentModule::current().gcs_default_interval.set(interval);
    }
    pub fn set_interval(kind: GcsEventKind, interval: f32) {
        ContentModule::current()
            .gcs_intervals
            .borrow_mut()
            .entry(kind)
            .or_insert(interval);
    }
    pub fn set_chance(kind: GcsEventKind, chance: f32) {
        ContentModule::current()
            .gcs_chances
            .borrow_mut()
            .entry(kind)
            .or_insert(chance);
    }
    pub fn add_sender_kind(kind: GcsEventKind) {
        ContentModule::current()
            .sender_kinds
            .borrow_mut()
            .insert(kind);
    }
    pub fn add_receiver_kind(kind: GcsEventKind) {
        ContentModule::current()
            .receiver_kinds
            .borrow_mut()
            .insert(kind);
    }
    pub fn add_history(kind: GcsEventKind, sender: ObjectId, receiver: ObjectId) {
        let entry = GcsHistoryEntry::new();
        entry.time.set(GameSupport::get_game_time() as f32);
        entry.position.set(Vector::new(-0.1, -0.1, -0.1));

        let mut position = entry.position.get();
        SpaceObjects::get_location(
            if sender != ObjectId::none() {
                sender
            } else {
                receiver
            },
            &mut position,
        );
        entry.position.set(position);

        with_history(kind, |entries| {
            if entries.len() == Self::HISTORY_LENGTH as usize {
                entries.remove(entries.len() - 1);
            }
            entries.insert(0, entry);
        });
    }
    pub fn can_send_line(
        kind: GcsEventKind,
        system: Option<&Rc<SystemInfo>>,
        sender: ObjectId,
        receiver: ObjectId,
    ) -> bool {
        let module = ContentModule::current();
        if !module.gcs_enabled.get() {
            return false;
        }

        let scene = system.expect("The comm line has no system.");
        let ship = scene.find_npc_ship(sender);
        if let Some(ship) = ship
            && !ship.is_space_pop()
            && !module.sender_kinds.borrow().contains(&kind)
        {
            return false;
        }

        let ship = scene.find_npc_ship(receiver);
        if let Some(ship) = ship
            && !ship.is_space_pop()
            && !module.receiver_kinds.borrow().contains(&kind)
        {
            return false;
        }

        if kind >= GcsEventKind::StationHail && kind <= GcsEventKind::Launch {
            let sender_object = scene.find_object(sender);
            let Some(sender_object) = sender_object else {
                return false;
            };
            let busy = match as_npc_directives(&sender_object) {
                Some(npc) => npc.is_npc_ship(),
                None => (sender_object as Rc<dyn Any>)
                    .downcast::<NpcPersonality>()
                    .unwrap_or_else(|_| panic!("Unable to cast object to type 'NpcPersonality'."))
                    .is_in_combat(),
            };
            if busy {
                return false;
            }
            if ContentPlayer::find_by_ship(receiver).is_some() {
                return true;
            }
        }

        let now = GameSupport::get_game_time();
        let mut position = Vector::default();
        if !SpaceObjects::get_location(
            if sender != ObjectId::none() {
                sender
            } else {
                receiver
            },
            &mut position,
        ) {
            return false;
        }

        for entry in Self::get_history(kind) {
            if (entry.position.get() - position).magnitude_squared() < Self::HISTORY_RANGE_SQUARED {
                if GameSupport::get_time_difference(now, entry.time.get() as f64)
                    < Self::get_interval(kind) as f64
                {
                    return false;
                }
                return GameRandom::chance(Self::get_chance(kind));
            }
        }
        Self::get_interval(kind) != -1.0 && GameRandom::chance(Self::get_chance(kind))
    }
    pub fn get_history(kind: GcsEventKind) -> Vec<Rc<GcsHistoryEntry>> {
        with_history(kind, |entries| entries.clone())
    }
    pub fn get_interval(kind: GcsEventKind) -> f32 {
        let module = ContentModule::current();
        let interval = module.gcs_intervals.borrow().get(&kind).copied();
        interval.unwrap_or(module.gcs_default_interval.get() as f32)
    }
    pub fn get_chance(kind: GcsEventKind) -> f32 {
        ContentModule::current()
            .gcs_chances
            .borrow()
            .get(&kind)
            .copied()
            .unwrap_or(1.0)
    }
}

fn with_history<R>(kind: GcsEventKind, f: impl FnOnce(&mut Vec<Rc<GcsHistoryEntry>>) -> R) -> R {
    let module = ContentModule::current();
    let mut history = module.gcs_history.borrow_mut();
    f(history.entry(kind).or_default())
}

fn as_npc_directives(object: &Rc<dyn ControlledObject>) -> Option<Rc<dyn NpcDirectives>> {
    let any = object.clone() as Rc<dyn Any>;
    let any = match any.downcast::<NpcShip>() {
        Ok(npc) => return Some(npc),
        Err(any) => any,
    };
    any.downcast::<PlayerShip>()
        .ok()
        .map(|ship| ship as Rc<dyn NpcDirectives>)
}
