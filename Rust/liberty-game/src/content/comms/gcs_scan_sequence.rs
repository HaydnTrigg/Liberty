use crate::common::ObjectId;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsEventKind;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsScanAngry;
use crate::content::comms::GcsScanAnnounce;
use crate::content::comms::GcsScanComply;
use crate::content::comms::GcsScanEvent;
use crate::content::comms::GcsScanHappy;
use crate::content::comms::GcsScanLootDestroyed;
use crate::content::comms::GcsScanNothingFound;
use crate::content::comms::GcsScanOrderDrop;
use crate::content::comms::GcsScanRefuse;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsScanSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub scanner: ObjectId,
    pub target: ObjectId,
}

impl GcsScanSequence {
    pub fn new(event: &Rc<GcsScanEvent>) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(event.gcs_event_base().system.clone()),
            scanner: event.scanner,
            target: event.target.get(),
        });
        this.build(event);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, event: &Rc<GcsScanEvent>) {
        self.base.lines.borrow_mut().reserve(2);

        let scanner = self.scanner;
        let target = self.target;
        let mut line: Option<Rc<dyn GcsLine>> = None;
        match event.get_event_type() {
            GcsEventKind::ScanAnnounced => {
                line = Some(GcsScanAnnounce::new(
                    &event.required_system(),
                    scanner,
                    target,
                ));
            }

            GcsEventKind::ScanNothingFound => {
                line = Some(GcsScanNothingFound::new(
                    &event.required_system(),
                    scanner,
                    target,
                ));
            }

            GcsEventKind::ScanCargoFound => {
                line = Some(GcsScanOrderDrop::new(
                    &event.required_system(),
                    scanner,
                    target,
                ));
            }

            GcsEventKind::ScanCargoDropped => {
                if ContentPlayer::find_by_ship(target).is_some() {
                    line = Some(GcsScanHappy::new(&event.required_system(), scanner, target));
                } else {
                    let comply: Rc<dyn GcsLine> =
                        GcsScanComply::new(&event.required_system(), target, scanner);
                    if comply.can_send() {
                        self.base.lines.borrow_mut().push(comply);
                        line = Some(GcsScanHappy::new(&event.required_system(), scanner, target));
                    } else {
                        line = Some(comply);
                    }
                }
            }

            GcsEventKind::ScanRefused => {
                if ContentPlayer::find_by_ship(target).is_none() {
                    line = Some(GcsScanRefuse::new(
                        &event.required_system(),
                        target,
                        scanner,
                    ));
                }
            }

            GcsEventKind::ScanAngry => {
                line = Some(GcsScanAngry::new(&event.required_system(), scanner, target));
            }

            GcsEventKind::ScanCargoLost => {
                line = Some(GcsScanLootDestroyed::new(
                    &event.required_system(),
                    scanner,
                    event.loot_taker,
                ));
            }

            _ => {}
        }

        if let Some(line) = line {
            let sequence = self.gcs_sequence_rc();
            let mut system = self.system.borrow_mut();
            GcsSequenceBase::add_sequence_line(&sequence, &mut system, &line);
        }
    }
}

impl GcsSequence for GcsScanSequence {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase {
        &self.base
    }
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence> {
        self.rc()
    }
    fn is_valid(&self) -> bool {
        self.system.borrow().is_some()
    }
}
