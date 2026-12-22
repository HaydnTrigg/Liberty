use crate::common::ObjectId;
use crate::content::ControlledObject;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::comms::GcsAskStatus;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsSayStatus;
use crate::content::systems::SystemInfo;
use crate::server::messages::CommCompleteMessage;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsSequenceBase {
    pub lines: RefCell<Vec<Rc<dyn GcsLine>>>,
    pub done: Cell<bool>,
}

impl GcsSequenceBase {
    pub const HAIL_REPEAT_TIME: f64 = 15.0;
    pub fn new() -> Self {
        Self {
            lines: RefCell::new(Default::default()),
            done: Cell::new(Default::default()),
        }
    }
    pub fn add_sequence_line(
        sequence: &Rc<dyn GcsSequence>,
        system: &mut Option<Rc<SystemInfo>>,
        line: &Rc<dyn GcsLine>,
    ) -> bool {
        if !line.can_send() {
            line.delete();
            *system = None;
            return false;
        }

        sequence
            .gcs_sequence_base()
            .lines
            .borrow_mut()
            .push(line.clone());
        true
    }
    pub fn add_status_lines(
        sequence: &Rc<dyn GcsSequence>,
        line_system: &Rc<SystemInfo>,
        system: &mut Option<Rc<SystemInfo>>,
        npc: &Rc<NpcShip>,
        wing: &[Rc<dyn NpcDirectives>],
    ) {
        let ask: Rc<dyn GcsLine> = GcsAskStatus::new(line_system, npc.get_id(), ObjectId::none());
        if !Self::add_sequence_line(sequence, system, &ask) {
            return;
        }

        for member in wing.iter().skip(1) {
            let say: Rc<dyn GcsLine> =
                GcsSayStatus::new(line_system, member.get_id(), npc.get_id());
            if !Self::add_sequence_line(sequence, system, &say) {
                return;
            }
        }
    }
}

pub trait GcsSequence: Any {
    fn gcs_sequence_base(&self) -> &GcsSequenceBase;
    fn gcs_sequence_rc(&self) -> Rc<dyn GcsSequence>;
    fn is_valid(&self) -> bool;
    fn is_done(&self) -> bool {
        gcs_sequence_is_done(self)
    }
    fn destruct(&self) {
        gcs_sequence_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn start(&self) {
        gcs_sequence_start(self)
    }
    fn comm_done(&self, comm: &Rc<CommCompleteMessage>) -> bool {
        gcs_sequence_comm_done(self, comm)
    }
}

pub fn gcs_sequence_is_done<This: GcsSequence + ?Sized>(this: &This) -> bool {
    this.gcs_sequence_base().done.get()
}

pub fn gcs_sequence_destruct<This: GcsSequence + ?Sized>(this: &This) {
    let lines = this.gcs_sequence_base().lines.borrow().clone();
    for line in lines {
        line.delete();
    }
}

pub fn gcs_sequence_start<This: GcsSequence + ?Sized>(this: &This) {
    let first = this.gcs_sequence_base().lines.borrow().first().cloned();
    if let Some(first) = first {
        first.send();
    }
}

pub fn gcs_sequence_comm_done<This: GcsSequence + ?Sized>(
    this: &This,
    comm: &Rc<CommCompleteMessage>,
) -> bool {
    let base = this.gcs_sequence_base();
    let mut index = 0;
    loop {
        let Some(line) = base.lines.borrow().get(index).cloned() else {
            return false;
        };
        if line.is_done(comm) {
            line.delete();
            base.lines.borrow_mut().remove(index);

            let next = base.lines.borrow().get(index).cloned();
            match next {
                Some(next) if next.can_send() => next.send(),
                _ => base.done.set(true),
            }
            return true;
        }
        index += 1;
    }
}
