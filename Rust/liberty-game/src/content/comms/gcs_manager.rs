use crate::common::ObjectId;
use crate::common::SystemId;
use crate::content::ContentModule;
use crate::content::comms::GcsChatterEvent;
use crate::content::comms::GcsCombatEvent;
use crate::content::comms::GcsCombatSequence;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsCommRecord;
use crate::content::comms::GcsCopyableSequence;
use crate::content::comms::GcsDockEvent;
use crate::content::comms::GcsDockHailSequence;
use crate::content::comms::GcsDockSequence;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsLaunchEvent;
use crate::content::comms::GcsLaunchSequence;
use crate::content::comms::GcsPlayerHailEvent;
use crate::content::comms::GcsPlayerHailSequence;
use crate::content::comms::GcsScanEvent;
use crate::content::comms::GcsScanSequence;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSettings;
use crate::content::comms::GcsStationHailEvent;
use crate::content::comms::GcsTalkSequence;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::GameApi;
use crate::server::messages::CommCompleteMessage;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsManager {
    pub this: Weak<Self>,
    pub sequences: RefCell<Vec<Rc<dyn GcsSequence>>>,
    pub records: RefCell<Vec<Rc<GcsCommRecord>>>,
}

impl GcsManager {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            sequences: RefCell::new(Default::default()),
            records: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_record(
        &self,
        system: SystemId,
        sender: ObjectId,
        receiver: ObjectId,
        line: u32,
        duration: f32,
    ) {
        let record = GcsCommRecord::new(system, sender, receiver, line, duration);
        self.records.borrow_mut().push(record);
    }
    pub fn add_sequence(&self, sequence: &Rc<dyn GcsCopyableSequence>) {
        let copy = sequence.clone_sequence().gcs_sequence_rc();
        Self::start_sequence(&self.sequences, &copy);
    }
    pub fn comm_done(&self, done: &Rc<CommCompleteMessage>) {
        let mut index = 0;
        loop {
            let Some(sequence) = self.sequences.borrow().get(index).cloned() else {
                return;
            };
            if sequence.comm_done(done) {
                if sequence.is_done() {
                    sequence.delete();
                    let mut sequences = self.sequences.borrow_mut();
                    if let Some(position) = sequences.iter().position(|other| {
                        std::ptr::addr_eq(Rc::as_ptr(other), Rc::as_ptr(&sequence))
                    }) {
                        sequences.remove(position);
                    }
                }
                return;
            }
            index += 1;
        }
    }
    pub fn update(&self, delta: f32) {
        if GameApi::single_player() {
            return;
        }

        let mut ended = Vec::new();
        {
            let mut records = self.records.borrow_mut();
            let mut index = 0;
            while index < records.len() {
                let record = records[index].clone();
                record.elapsed.set(record.elapsed.get() + delta);
                if record.elapsed.get() >= record.duration {
                    let done = CommCompleteMessage::new();
                    done.receiver.set(record.receiver);
                    done.sender.set(record.sender);
                    done.line.set(record.line);
                    done.system.set(record.system);
                    ended.push(done);
                    records.remove(index);
                } else {
                    index += 1;
                }
            }
        }

        for done in ended {
            let controller = ContentModule::current().space_support_id.get();
            Controllers::send_message(controller, &(done as Rc<dyn ControllerMessage>));
        }
    }
    pub fn handle(&self, event: &Rc<dyn GcsEvent>) -> f32 {
        let kind = event.get_event_type();
        match kind {
            GcsEventKind::StationHail | GcsEventKind::Docking | GcsEventKind::Launch => {
                let comm = as_comm_event(event);
                let base = comm.gcs_comm_event_base();
                if !GcsSettings::can_send_line(
                    kind,
                    comm.gcs_event_base().system.as_ref(),
                    base.sender.get(),
                    base.receiver.get(),
                ) {
                    return 0.0;
                }
                GcsSettings::add_history(
                    kind,
                    base.sender.get(),
                    if kind == GcsEventKind::Docking {
                        base.receiver.get()
                    } else {
                        ObjectId::none()
                    },
                );

                let sequence: Rc<dyn GcsSequence> = if kind == GcsEventKind::StationHail {
                    GcsDockHailSequence::new(&comm)
                } else if kind == GcsEventKind::Docking {
                    GcsDockSequence::new(&cast::<GcsDockEvent>(event))
                } else {
                    GcsLaunchSequence::new(&cast::<GcsLaunchEvent>(event))
                };
                if Self::start_sequence(&self.sequences, &sequence) {
                    1.0
                } else {
                    0.0
                }
            }

            GcsEventKind::PlayerHail => {
                let sequence: Rc<dyn GcsSequence> =
                    GcsPlayerHailSequence::new(&cast::<GcsPlayerHailEvent>(event));
                if Self::start_sequence(&self.sequences, &sequence) {
                    1.0
                } else {
                    0.0
                }
            }

            GcsEventKind::Damage
            | GcsEventKind::Insights
            | GcsEventKind::Engage
            | GcsEventKind::AllClear
            | GcsEventKind::NoEngagement
            | GcsEventKind::Help
            | GcsEventKind::CombatDrift
            | GcsEventKind::Flight
            | GcsEventKind::FriendlyFire
            | GcsEventKind::NewLeader => {
                let sequence: Rc<dyn GcsSequence> =
                    GcsCombatSequence::new(&cast::<GcsCombatEvent>(event));
                if Self::start_sequence(&self.sequences, &sequence) {
                    1.0
                } else {
                    0.0
                }
            }

            GcsEventKind::Kill => {
                let sequence: Rc<dyn GcsSequence> =
                    GcsCombatSequence::new(&cast::<GcsCombatEvent>(event));
                if Self::start_sequence(&self.sequences, &sequence) {
                    let last = self.sequences.borrow().last().cloned().expect("Index was out of range. Must be non-negative and less than the size of the collection.");
                    let first = last.gcs_sequence_base().lines.borrow().first().cloned().expect("Index was out of range. Must be non-negative and less than the size of the collection.");
                    return first.get_length();
                }
                0.0
            }

            GcsEventKind::ScanAnnounced
            | GcsEventKind::ScanNothingFound
            | GcsEventKind::ScanCargoFound
            | GcsEventKind::ScanCargoDropped
            | GcsEventKind::ScanRefused
            | GcsEventKind::ScanAngry
            | GcsEventKind::ScanSilent
            | GcsEventKind::ScanCargoLost => {
                let sequence: Rc<dyn GcsSequence> =
                    GcsScanSequence::new(&cast::<GcsScanEvent>(event));
                if Self::start_sequence(&self.sequences, &sequence) {
                    1.0
                } else {
                    0.0
                }
            }

            GcsEventKind::Chatter => {
                let sequence: Rc<dyn GcsSequence> =
                    GcsTalkSequence::new(&cast::<GcsChatterEvent>(event));
                if Self::start_sequence(&self.sequences, &sequence) {
                    1.0
                } else {
                    0.0
                }
            }
        }
    }
    pub fn start_sequence(
        sequences: &RefCell<Vec<Rc<dyn GcsSequence>>>,
        sequence: &Rc<dyn GcsSequence>,
    ) -> bool {
        if !sequence.is_valid() || sequence.gcs_sequence_base().lines.borrow().is_empty() {
            sequence.delete();
            return false;
        }

        sequence.start();
        sequences.borrow_mut().push(sequence.clone());
        true
    }
}

fn cast<T: GcsEvent>(event: &Rc<dyn GcsEvent>) -> Rc<T> {
    (event.clone() as Rc<dyn Any>)
        .downcast::<T>()
        .unwrap_or_else(|_| {
            panic!(
                "Unable to cast object to type '{}'.",
                std::any::type_name::<T>()
            )
        })
}

fn as_comm_event(event: &Rc<dyn GcsEvent>) -> Rc<dyn GcsCommEvent> {
    let any = event.clone() as Rc<dyn Any>;
    let any = match any.downcast::<GcsStationHailEvent>() {
        Ok(event) => return event,
        Err(any) => any,
    };
    let any = match any.downcast::<GcsDockEvent>() {
        Ok(event) => return event,
        Err(any) => any,
    };
    let any = match any.downcast::<GcsLaunchEvent>() {
        Ok(event) => return event,
        Err(any) => any,
    };
    match any.downcast::<GcsCombatEvent>() {
        Ok(event) => event,
        Err(_) => panic!("Unable to cast object to type 'GcsCommEvent'."),
    }
}
