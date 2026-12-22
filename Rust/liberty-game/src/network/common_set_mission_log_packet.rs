use crate::common::FormattedText;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::MissionLogChange;
use crate::server::MissionLogData;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonSetMissionLogPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub log: Rc<MissionLogData>,
}

impl CommonSetMissionLogPacket {
    pub const HEADER_SIZE: u32 = 8;
    pub const MINIMUM_ENTRY_SIZE: u32 = 6;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            log: MissionLogData::new(),
        });
        packet.set_type(PacketType::SetMissionLog);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonSetMissionLogPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let entries = self.log.entries.borrow().clone();
        let mut size = Self::HEADER_SIZE;
        for entry in &entries {
            size = size.wrapping_add(entry.get_flattened_size());
        }
        if !self.begin_write(max_size)
            || !self.write_u_int32(size)
            || !self.write_int32(self.log.change.get().0)
            || !self.write_int32(entries.len() as i32)
        {
            return PacketResult::WriteFailed;
        }
        for entry in &entries {
            if !self.write_formatted_text(entry) {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        let mut change = 0i32;
        let mut count = 0i32;
        if !self.read_u_int32(&mut size) {
            return self.cursor().error.get();
        }
        if size < Self::HEADER_SIZE {
            return PacketResult::InvalidArgument;
        }
        if !self.can_read(size as u64)
            || !self.read_int32(&mut change)
            || !self.read_int32(&mut count)
        {
            return self.cursor().error.get();
        }
        self.log.change.set(MissionLogChange(change));
        if count < 0 || count as u32 > (size - Self::HEADER_SIZE) / Self::MINIMUM_ENTRY_SIZE {
            return PacketResult::InvalidArgument;
        }

        let entries_end = self
            .cursor()
            .size
            .get()
            .wrapping_add(size)
            .wrapping_sub(Self::HEADER_SIZE);
        {
            let mut entries = self.log.entries.borrow_mut();
            if entries.len() > count as usize {
                entries.truncate(count as usize);
            }
            while entries.len() < count as usize {
                entries.push(FormattedText::new());
            }
        }
        let entries = self.log.entries.borrow().clone();
        for entry in &entries {
            if !self.read_formatted_text(entry) {
                return self.cursor().error.get();
            }
        }
        if self.cursor().size.get() != entries_end {
            return PacketResult::InvalidArgument;
        }
        self.end_read(read)
    }
}
