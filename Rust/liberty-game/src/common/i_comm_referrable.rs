use crate::common::CommReferrableState;
use liberty_files::ini::IniReader;
use std::any::Any;
use std::rc::Rc;

pub trait ICommReferrable: Any {
    fn comm_referrable_state(&self) -> Rc<CommReferrableState>;
    fn message_id_prefix(&self) -> String {
        self.comm_referrable_state()
            .message_id_prefix
            .borrow()
            .clone()
    }
    fn has_voice_info(&self) -> bool {
        !self.message_id_prefix().is_empty()
    }
    fn get_message_id_prefix(&self) -> String {
        self.message_id_prefix()
    }
    fn read_comm_ini_data(&self, ini: &mut IniReader) -> bool {
        if ini.is_value("msg_id_prefix") {
            *self.comm_referrable_state().message_id_prefix.borrow_mut() = ini.value();
            return true;
        }
        false
    }
}

impl dyn ICommReferrable {
    pub fn has_voice_info_self(this_value: &Rc<dyn ICommReferrable>) -> bool {
        !this_value.message_id_prefix().is_empty()
    }
    pub fn get_message_id_prefix_self(this_value: &Rc<dyn ICommReferrable>) -> String {
        this_value.message_id_prefix()
    }
    pub fn read_comm_ini_data_self(
        this_value: &Rc<dyn ICommReferrable>,
        ini: &mut IniReader,
    ) -> bool {
        if ini.is_value("msg_id_prefix") {
            *this_value
                .comm_referrable_state()
                .message_id_prefix
                .borrow_mut() = ini.value();
            return true;
        }
        false
    }
}
