use crate::common::FormattedText;
use crate::common::ReputationGroupId;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::SetReputationFlags;
use crate::network::read_cell;
use crate::server::ReputationRelation;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerSetReputationPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub first_name: Rc<FormattedText>,
    pub second_name: Rc<FormattedText>,
    pub attitude: Cell<f32>,
    pub relations: RefCell<Vec<ReputationRelation>>,
    pub reputation: Cell<u32>,
    pub affiliation: Cell<ReputationGroupId>,
    pub name: RefCell<Option<String>>,
}

impl ServerSetReputationPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            first_name: FormattedText::new(),
            second_name: FormattedText::new(),
            attitude: Cell::new(0.0),
            relations: RefCell::new(Vec::new()),
            reputation: Cell::new(0),
            affiliation: Cell::new(ReputationGroupId::none()),
            name: RefCell::new(None),
        });
        packet.set_type(PacketType::SetReputation);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_name(&self, name: String) {
        if !name.is_empty() {
            *self.name.borrow_mut() = Some(name);
        }
    }
}

impl Packet for ServerSetReputationPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let mut flags = SetReputationFlags::default();
        if self.affiliation.get() != ReputationGroupId::none() {
            flags |= SetReputationFlags::Affiliation;
        }
        let name = self.name.borrow();
        if name.is_some() {
            flags |= SetReputationFlags::Name;
        }
        let relations = self.relations.borrow();
        if !self.begin_write(max_size)
            || !self.write_byte(flags.bits())
            || !self.write_u_int32(self.reputation.get())
            || (flags.contains(SetReputationFlags::Affiliation)
                && !self.write_id(&self.affiliation.get()))
            || !self.write_single(self.attitude.get())
            || name
                .as_deref()
                .is_some_and(|name| !self.write_wide_text(name))
            || !self.write_formatted_text(&self.first_name)
            || !self.write_formatted_text(&self.second_name)
            || !self.write_byte(relations.len() as u8)
            || !relations.iter().all(|relation| {
                self.write_id(&relation.group) && self.write_single(relation.feeling)
            })
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut bits = 0u8;
        if !self.read_byte(&mut bits)
            || !read_cell(&self.reputation, |value| self.read_u_int32(value))
        {
            return self.cursor().error.get();
        }
        let flags = SetReputationFlags(bits);
        if flags.contains(SetReputationFlags::Affiliation) {
            if !read_cell(&self.affiliation, |value| self.read_id(value)) {
                return self.cursor().error.get();
            }
        } else {
            self.affiliation.set(ReputationGroupId::none());
        }
        if !read_cell(&self.attitude, |value| self.read_single(value)) {
            return self.cursor().error.get();
        }
        if flags.contains(SetReputationFlags::Name) {
            let mut name = String::new();
            if !self.read_wide_text(&mut name) {
                return self.cursor().error.get();
            }
            *self.name.borrow_mut() = Some(name);
        } else {
            *self.name.borrow_mut() = None;
        }
        let mut count = 0u8;
        if !self.read_formatted_text(&self.first_name)
            || !self.read_formatted_text(&self.second_name)
            || !self.read_byte(&mut count)
        {
            return self.cursor().error.get();
        }
        let mut relations = Vec::with_capacity(count as usize);
        for _ in 0..count {
            let mut relation = ReputationRelation::default();
            if !self.read_id(&mut relation.group) || !self.read_single(&mut relation.feeling) {
                return self.cursor().error.get();
            }
            relations.push(relation);
        }
        *self.relations.borrow_mut() = relations;
        self.end_read(read)
    }
}
