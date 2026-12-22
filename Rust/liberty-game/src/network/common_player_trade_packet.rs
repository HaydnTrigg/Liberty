use crate::common::ArchetypeId;
use crate::common::GameMode;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PlayerTradeEvent;
use crate::network::read_cell;
use crate::server::TradeResult;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonPlayerTradePacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub event: Cell<PlayerTradeEvent>,
    pub reason: Cell<TradeResult>,
    pub target: Cell<u32>,
    pub money: Cell<u32>,
    pub accept: Cell<bool>,
    pub archetype_id: Cell<ArchetypeId>,
    pub count: Cell<u32>,
    pub status: Cell<f32>,
    pub id: Cell<u16>,
}

impl CommonPlayerTradePacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            event: Cell::new(PlayerTradeEvent(0)),
            reason: Cell::new(TradeResult::Stopped),
            target: Cell::new(0),
            money: Cell::new(0),
            accept: Cell::new(false),
            archetype_id: Cell::new(ArchetypeId::new(0xFFFFFFFF)),
            count: Cell::new(0),
            status: Cell::new(0.0),
            id: Cell::new(0),
        });
        packet.set_type(PacketType::PlayerTrade);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonPlayerTradePacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) || !self.write_byte(self.event.get().0) {
            return PacketResult::WriteFailed;
        }

        let is_server = GameMode::is_multiplayer_server();
        let mut done = true;
        match self.event.get() {
            PlayerTradeEvent::Initiate
            | PlayerTradeEvent::Request
            | PlayerTradeEvent::StopRequest => {
                done = self.write_u_int32(self.target.get());
            }
            PlayerTradeEvent::Terminate => {
                done = self.write_s_byte(self.reason.get().0 as i8);
            }
            PlayerTradeEvent::SetMoney => {
                done = self.write_u_int32(self.money.get())
                    && (!is_server || self.write_u_int32(self.target.get()));
            }
            PlayerTradeEvent::AddEquipment => {
                done = self.write_id(&self.archetype_id.get())
                    && self.write_u_int32(self.count.get())
                    && self.write_single(self.status.get())
                    && self.write_u_int16(self.id.get())
                    && (!is_server || self.write_u_int32(self.target.get()));
            }
            PlayerTradeEvent::RemoveEquipment => {
                done = self.write_id(&self.archetype_id.get())
                    && self.write_u_int32(self.count.get())
                    && self.write_u_int16(self.id.get())
                    && (!is_server || self.write_u_int32(self.target.get()));
            }
            PlayerTradeEvent::Accept => {
                done = self.write_bool(self.accept.get());
            }
            _ => {}
        }

        if !done {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut event_byte = 0u8;
        if !self.read_byte(&mut event_byte) {
            return self.cursor().error.get();
        }
        self.event.set(PlayerTradeEvent(event_byte));

        let is_client = !GameMode::is_multiplayer_server();
        let mut done = true;
        match self.event.get() {
            PlayerTradeEvent::Initiate
            | PlayerTradeEvent::Request
            | PlayerTradeEvent::StopRequest => {
                done = read_cell(&self.target, |value| self.read_u_int32(value));
            }
            PlayerTradeEvent::Terminate => {
                let mut reason = 0u32;
                done = self.read_s_byte_value(&mut reason);
                self.reason.set(TradeResult(reason));
            }
            PlayerTradeEvent::SetMoney => {
                done = read_cell(&self.money, |value| self.read_u_int32(value))
                    && (!is_client || read_cell(&self.target, |value| self.read_u_int32(value)));
            }
            PlayerTradeEvent::AddEquipment => {
                done = read_cell(&self.archetype_id, |value| self.read_id(value))
                    && read_cell(&self.count, |value| self.read_u_int32(value))
                    && read_cell(&self.status, |value| self.read_single(value))
                    && read_cell(&self.id, |value| self.read_u_int16(value))
                    && (!is_client || read_cell(&self.target, |value| self.read_u_int32(value)));
            }
            PlayerTradeEvent::RemoveEquipment => {
                done = read_cell(&self.archetype_id, |value| self.read_id(value))
                    && read_cell(&self.count, |value| self.read_u_int32(value))
                    && read_cell(&self.id, |value| self.read_u_int16(value))
                    && (!is_client || read_cell(&self.target, |value| self.read_u_int32(value)));
            }
            PlayerTradeEvent::Accept => {
                done = read_cell(&self.accept, |value| self.read_bool(value));
            }
            _ => {}
        }

        if !done {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
