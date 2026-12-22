use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::common::TerminalType;
use crate::content::NpcDirectives;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsDockCleared;
use crate::content::comms::GcsDockDenied;
use crate::content::comms::GcsDockEvent;
use crate::content::comms::GcsDockGranted;
use crate::content::comms::GcsDockHostile;
use crate::content::comms::GcsDockRequest;
use crate::content::comms::GcsDockStandby;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsJumpGateDelayed;
use crate::content::comms::GcsJumpGateOpen;
use crate::content::comms::GcsJumpGateReady;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::comms::GcsSpeakers;
use crate::content::comms::GcsTradeLaneStart;
use crate::content::comms::GcsTradeLaneStop;
use crate::content::systems::SystemInfo;
use crate::server::DockHostResponse;
use crate::server::space::SpaceObjects;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsDockSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub station: ObjectId,
    pub ship: ObjectId,
    pub dock_index: i32,
    pub dock_type: TerminalType,
    pub response: DockHostResponse,
    pub cleared: bool,
}

impl GcsDockSequence {
    pub fn new(event: &Rc<GcsDockEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
            station: event.gcs_comm_event_base().sender.get(),
            ship: event.gcs_comm_event_base().receiver.get(),
            dock_index: event.dock_index.get(),
            dock_type: event.dock_type.get(),
            response: event.response.get(),
            cleared: event.cleared.get(),
        });
        this.build(&system);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn add(&self, line: Rc<dyn GcsLine>) -> bool {
        let sequence = self.gcs_sequence_rc();
        let mut system = self.system.borrow_mut();
        GcsSequenceBase::add_sequence_line(&sequence, &mut system, &line)
    }
    fn build(&self, system: &Rc<SystemInfo>) {
        self.base.lines.borrow_mut().reserve(2);

        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(self.station, &mut r#type);
        match r#type {
            ObjectType::TradelaneRing => {
                let npc = system.find_npc_ship(self.ship);
                if let Some(npc) = npc
                    && npc.is_space_pop()
                    && GcsSpeakers::in_group(&npc.npc_directives_rc())
                    && GcsSpeakers::is_formation_leader(&npc.npc_directives_rc())
                {
                    self.add(GcsTradeLaneStart::new(system, self.ship, ObjectId::none()));
                }
            }

            ObjectType::AirlockGate => {}

            ObjectType::JumpGate | ObjectType::JumpHole => {
                let npc = system.find_npc_ship(self.ship);
                match npc {
                    Some(npc)
                        if npc.is_space_pop()
                            && GcsSpeakers::in_group(&npc.npc_directives_rc())
                            && GcsSpeakers::is_formation_leader(&npc.npc_directives_rc()) => {}
                    _ => return,
                }

                let mut destination = SystemId::none();
                let mut gate = ObjectId::none();
                SpaceObjects::get_jump_target(self.station, &mut destination, &mut gate);
                if self.response != DockHostResponse::ProceedDock {
                    self.add(GcsJumpGateDelayed::new(
                        system,
                        self.ship,
                        ObjectId::none(),
                        destination,
                    ));
                } else if !self.cleared
                    || self.add(GcsJumpGateReady::new(system, self.ship, ObjectId::none()))
                {
                    self.add(GcsJumpGateOpen::new(
                        system,
                        self.ship,
                        ObjectId::none(),
                        destination,
                    ));
                }
            }

            _ => {
                let npc = system.find_npc_ship(self.ship);
                if self.cleared {
                    self.add(GcsDockCleared::new(
                        system,
                        self.station,
                        self.ship,
                        self.dock_type,
                    ));
                    return;
                }

                if let Some(npc) = npc
                    && npc.is_space_pop()
                {
                    if GcsSpeakers::in_group(&npc.npc_directives_rc())
                        && GcsSpeakers::is_formation_leader(&npc.npc_directives_rc())
                        && !self.add(GcsTradeLaneStop::new(system, self.ship, ObjectId::none()))
                    {
                        return;
                    }
                    if !self.add(GcsDockRequest::new(
                        system,
                        self.ship,
                        self.station,
                        self.dock_type,
                    )) {
                        return;
                    }
                }

                match self.response {
                    DockHostResponse::ProceedDock => {
                        self.add(GcsDockGranted::new(
                            system,
                            self.station,
                            self.ship,
                            self.dock_type,
                            self.dock_index,
                        ));
                    }
                    DockHostResponse::DockInUse => {
                        self.add(GcsDockStandby::new(system, self.station, self.ship));
                    }
                    DockHostResponse::DockDenied => {
                        self.add(GcsDockDenied::new(
                            system,
                            self.station,
                            self.ship,
                            self.dock_type,
                        ));
                    }
                    DockHostResponse::Hostile => {
                        self.add(GcsDockHostile::new(system, self.station, self.ship));
                    }
                    _ => {}
                }
            }
        }
    }
}

impl GcsSequence for GcsDockSequence {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase {
        &self.base
    }
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence> {
        self.rc()
    }
    fn is_valid(&self) -> bool {
        let system = self.system.borrow().clone();
        match system {
            Some(system) => {
                system.find_ship(self.ship).is_some() && system.find_object(self.station).is_some()
            }
            None => false,
        }
    }
}
