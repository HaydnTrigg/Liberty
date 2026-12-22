use crate::common::FormattedText;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::DialogButton;
use crate::server::DialogButtons;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonPopUpDialogPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub title: Rc<FormattedText>,
    pub text: Rc<FormattedText>,
    buttons: Cell<u32>,
}

impl CommonPopUpDialogPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            title: FormattedText::new(),
            text: FormattedText::new(),
            buttons: Cell::new(0),
        });
        packet.set_type(PacketType::PopUpDialog);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn buttons(&self) -> DialogButtons {
        DialogButtons {
            yes: self.offers(DialogButton::Yes),
            no: self.offers(DialogButton::No),
            later: self.offers(DialogButton::Later),
            close: self.offers(DialogButton::Close),
        }
    }
    pub fn set_buttons(&self, value: DialogButtons) {
        self.buttons.set(
            Self::bit(value.yes, DialogButton::Yes)
                | Self::bit(value.no, DialogButton::No)
                | Self::bit(value.later, DialogButton::Later)
                | Self::bit(value.close, DialogButton::Close),
        );
    }
    pub fn button(&self) -> DialogButton {
        DialogButton(self.buttons.get())
    }
    pub fn set_button(&self, value: DialogButton) {
        self.buttons.set(value.0);
    }
    fn offers(&self, button: DialogButton) -> bool {
        (self.buttons.get() & button.0) != 0
    }
    fn bit(offered: bool, button: DialogButton) -> u32 {
        if offered { button.0 } else { 0 }
    }
}

impl Packet for CommonPopUpDialogPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_formatted_text(&self.title)
            || !self.write_formatted_text(&self.text)
            || !self.write_u_int32(self.buttons.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !self.read_formatted_text(&self.title)
            || !self.read_formatted_text(&self.text)
            || !read_cell(&self.buttons, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
