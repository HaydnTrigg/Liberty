use crate::common::NetworkQuality;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::LoginRequest;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ClientLoginPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub data: RefCell<Rc<LoginRequest>>,
}

impl ClientLoginPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            data: RefCell::new(LoginRequest::new()),
        });
        packet.set_type(PacketType::Login);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ClientLoginPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let data = self.data.borrow().clone();
        let mut account: Vec<u16> = data.account.borrow().encode_utf16().collect();
        for character in account.iter_mut() {
            if *character >= b'A' as u16 && *character <= b'Z' as u16 {
                *character += (b'a' - b'A') as u16;
            }
        }
        let account_length = account.len() as u8;
        if !self.begin_write(max_size)
            || !self.write_bool(data.new_account.get())
            || !self.write_byte(account_length)
            || !self.write_chars(&account, account_length as u32)
            || !self.write_byte(data.network_quality.get().index() as u8)
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let data = LoginRequest::new();
        *self.data.borrow_mut() = data.clone();
        let mut account_length = 0u8;
        let mut account = data.account.borrow().clone();
        let mut quality = 0u8;
        let result = read_cell(&data.new_account, |value| self.read_bool(value))
            && self.read_byte(&mut account_length)
            && self.read_chars(&mut account, account_length as u32)
            && self.read_byte(&mut quality);
        *data.account.borrow_mut() = account;
        data.network_quality.set(NetworkQuality::from_byte(quality));
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
