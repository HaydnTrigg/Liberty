use crate::content::comms::GcsCopyableLine;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsPlayerLineBase;
use crate::content::comms::GcsSequence;
use crate::content::comms::GcsSequenceBase;
use crate::content::encounters::EncounterCommLine;
use std::any::Any;
use std::rc::Rc;

#[derive(Default)]
pub struct GcsCopyableSequenceBase {
    pub base: GcsSequenceBase,
}

impl GcsCopyableSequenceBase {
    pub fn new() -> Self {
        Self {
            base: GcsSequenceBase::new(),
        }
    }
}

pub trait GcsCopyableSequence: GcsSequence {
    fn gcs_copyable_sequence_base(&self) -> &GcsCopyableSequenceBase;
    fn gcs_copyable_sequence_rc(&self) -> Rc<dyn GcsCopyableSequence>;
    fn clone_sequence(&self) -> Rc<dyn GcsCopyableSequence>;
    fn clone_lines(&self) {
        gcs_copyable_sequence_clone_lines(self)
    }
}

pub fn gcs_copyable_sequence_clone_lines<This: GcsCopyableSequence + ?Sized>(this: &This) {
    let lines = &this.gcs_sequence_base().lines;
    let mut index = 0;
    while index < lines.borrow().len() {
        let line = lines.borrow()[index].clone();
        let copy = as_copyable_line(&line).clone_line().gcs_line_rc();
        lines.borrow_mut()[index] = copy;
        index += 1;
    }
}

fn as_copyable_line(line: &Rc<dyn GcsLine>) -> Rc<dyn GcsCopyableLine> {
    let any = line.clone() as Rc<dyn Any>;
    let any = match any.downcast::<GcsPlayerLineBase>() {
        Ok(line) => return line,
        Err(any) => any,
    };
    match any.downcast::<EncounterCommLine>() {
        Ok(line) => line,
        Err(_) => panic!("Unable to cast object to type 'GcsCopyableLine'."),
    }
}
