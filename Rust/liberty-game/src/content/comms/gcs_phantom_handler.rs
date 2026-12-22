use crate::common::BaseId;
use crate::common::ICommReferrable;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::NpcDirectives;
use crate::content::bases::BaseInfo;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsHandler;
use crate::content::comms::GcsHandlerBase;
use crate::content::comms::GcsHandlers;
use crate::content::comms::GcsSpeakers;
use crate::content::comms::GcsStationHailEvent;
use crate::content::systems::SystemInfo;
use crate::server::ControllerMessage;
use crate::server::GameApi;
use crate::server::messages::PhantomEnterMessage;
use crate::server::messages::SystemLoadedMessage;
use crate::server::messages::SystemUnloadedMessage;
use crate::server::messages::TimerExpiredMessage;
use crate::server::space::Phantom;
use crate::server::space::PhantomListener;
use crate::server::space::SpaceObjects;
use crate::server::space::StarSystems;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

pub type PhantomWatch = (Rc<PhantomListener>, ObjectId);

#[derive(Default)]
pub struct GcsPhantomHandler {
    pub this: Weak<Self>,
    pub base: GcsHandlerBase,
    pub phantoms: RefCell<IndexMap<SystemId, Vec<PhantomWatch>>>,
    pub pending: RefCell<VecDeque<(Option<Rc<PhantomListener>>, ObjectId)>>,
}

impl GcsPhantomHandler {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsHandlerBase::new(),
            phantoms: RefCell::new(Default::default()),
            pending: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_pending(&self, ship: ObjectId, phantom: Option<&Rc<PhantomListener>>) -> bool {
        for (pending_phantom, pending_ship) in self.pending.borrow().iter() {
            let same = match (pending_phantom, phantom) {
                (Some(pending), Some(phantom)) => Rc::ptr_eq(pending, phantom),
                (None, None) => true,
                _ => false,
            };
            if (same || pending_phantom.is_none()) && *pending_ship == ship {
                return true;
            }
        }
        false
    }
    pub fn add_pending_hail(
        &self,
        ship: ObjectId,
        phantom: Option<&Rc<PhantomListener>>,
        seconds: i32,
    ) {
        self.pending
            .borrow_mut()
            .push_back((phantom.cloned(), ship));

        let expired = TimerExpiredMessage::new();
        expired.id.set(GcsHandlers::HAIL_TIMER);
        GameApi::set_timer(
            ContentModule::current().space_support_id.get(),
            &expired,
            seconds as f32,
        );
    }
    pub fn create_phantoms(&self, system: SystemId) {
        let base_types = ObjectTypeSet::create(&[ObjectType::Station, ObjectType::Capital]);
        const MAX_OBJECTS: usize = 64;
        let mut objects = [ObjectId::none(); MAX_OBJECTS];
        let mut count = 0u32;
        StarSystems::scan_objects(
            system,
            &mut objects,
            MAX_OBJECTS as u32,
            Vector::new(0.0, 0.0, 0.0),
            -1.0,
            base_types,
            &mut count,
        );

        for object in objects.iter().take(count as usize).copied() {
            let mut r#type = ObjectType::None;
            SpaceObjects::get_type(object, &mut r#type);
            if !base_types.contains(r#type) {
                continue;
            }

            let mut base = BaseId::none();
            SpaceObjects::get_docking_target(object, &mut base);
            let info = BaseInfo::find(base);
            match info {
                Some(info) if ICommReferrable::has_voice_info(&*info) => {}
                _ => continue,
            }

            let mut position = Vector::default();
            let mut phantom = None;
            SpaceObjects::get_location(object, &mut position);
            Phantom::create(
                system,
                GcsHandlers::PHANTOM_RADIUS,
                position,
                ObjectTypeSet::ships(),
                &mut phantom,
            );
            Phantom::set_active(phantom.as_ref(), true);
            if let Some(phantom) = phantom {
                let mut phantoms = self.phantoms.borrow_mut();
                let stations = phantoms.entry(system).or_default();
                match stations
                    .iter_mut()
                    .find(|(listener, _)| Rc::ptr_eq(listener, &phantom))
                {
                    Some(entry) => entry.1 = object,
                    None => stations.push((phantom, object)),
                }
            }
        }
    }
    pub fn remove_phantoms(&self, system: SystemId) {
        if system != SystemId::none() {
            let stations = self.phantoms.borrow().get(&system).cloned();
            if let Some(stations) = stations {
                for (phantom, _) in &stations {
                    Phantom::destroy(Some(phantom));
                }
                if let Some(stations) = self.phantoms.borrow_mut().get_mut(&system) {
                    stations.clear();
                }
            }
            return;
        }

        let all = self.phantoms.borrow().values().cloned().collect::<Vec<_>>();
        for stations in &all {
            for (phantom, _) in stations {
                Phantom::destroy(Some(phantom));
            }
        }
        self.phantoms.borrow_mut().clear();
    }
}

impl GcsHandler for GcsPhantomHandler {
    fn gcs_handler_base(&self) -> &GcsHandlerBase {
        &self.base
    }
    fn gcs_handler_rc(&self) -> Rc<dyn GcsHandler> {
        self.rc()
    }
    fn handle(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        let any = match any.downcast::<TimerExpiredMessage>() {
            Ok(expired) => {
                if expired.id.get() == GcsHandlers::HAIL_TIMER {
                    self.pending.borrow_mut().pop_front().expect("Queue empty.");
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<PhantomEnterMessage>() {
            Ok(enter) => {
                let enter = &enter.base;
                let stations = self.phantoms.borrow().get(&enter.system).cloned();
                let Some(stations) = stations else {
                    return;
                };
                if self.is_pending(enter.object, Some(&enter.phantom)) {
                    return;
                }

                let Some(station) = stations
                    .iter()
                    .find(|(listener, _)| Rc::ptr_eq(listener, &enter.phantom))
                    .map(|(_, station)| *station)
                else {
                    return;
                };

                self.add_pending_hail(
                    enter.object,
                    Some(&enter.phantom),
                    GcsHandlers::HAIL_SECONDS,
                );

                let event = GcsStationHailEvent::new(Some(&SystemInfo::require(enter.system)));
                let npc = event.required_system().find_npc_ship(enter.object);
                if let Some(npc) = npc
                    && GcsSpeakers::is_formation_leader(&npc.npc_directives_rc())
                    && npc.is_space_pop()
                {
                    event.gcs_comm_event_base().sender.set(station);
                    event.gcs_comm_event_base().receiver.set(enter.object);
                    ContentModule::current()
                        .gcs_manager
                        .handle(&(event as Rc<dyn GcsEvent>));
                }
                return;
            }
            Err(any) => any,
        };
        let any = match any.downcast::<SystemLoadedMessage>() {
            Ok(loaded) => {
                self.create_phantoms(loaded.system);
                return;
            }
            Err(any) => any,
        };
        if let Ok(unloaded) = any.downcast::<SystemUnloadedMessage>() {
            self.remove_phantoms(unloaded.system);
        }
    }
}
