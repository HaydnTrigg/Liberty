use crate::common::ObjectId;
use crate::common::TerminalType;
use crate::content::comms::GcsAcknowledge;
use crate::content::comms::GcsCommEvent;
use crate::content::comms::GcsDockLaunch;
use crate::content::comms::GcsEvent;
use crate::content::comms::GcsLaunchEvent;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::players::ContentPlayer;
use crate::content::systems::SystemInfo;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsLaunchSequence {
    pub this: Weak<Self>,
    pub base: GcsSequenceBase,
    pub system: RefCell<Option<Rc<SystemInfo>>>,
    pub station: ObjectId,
    pub ship: ObjectId,
    pub dock_type: TerminalType,
}

impl GcsLaunchSequence {
    pub fn new(event: &Rc<GcsLaunchEvent>) -> Rc<Self> {
        let system = event.required_system();
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsSequenceBase::new(),
            system: RefCell::new(Some(system.clone())),
            station: event.gcs_comm_event_base().sender.get(),
            ship: event.gcs_comm_event_base().receiver.get(),
            dock_type: event.dock_type.get(),
        });
        this.base.lines.borrow_mut().reserve(2);

        if this.add(GcsDockLaunch::new(
            &system,
            this.station,
            this.ship,
            this.dock_type,
        )) && ContentPlayer::find_by_ship(this.ship).is_none()
        {
            this.add(GcsAcknowledge::new(&system, this.ship, this.station));
        }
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
}

impl GcsSequence for GcsLaunchSequence {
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
