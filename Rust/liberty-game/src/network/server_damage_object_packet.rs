use crate::common::DamageCause;
use crate::common::DamageEntry;
use crate::common::DamageEntrySubObjectFate;
use crate::common::DamageList;
use crate::common::ObjectId;
use crate::common::SubObjectIds;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerDamageObjectPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub object: Cell<ObjectId>,
    pub damage: Rc<DamageList>,
}

impl ServerDamageObjectPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            object: Cell::new(ObjectId::none()),
            damage: DamageList::new(),
        });
        packet.set_type(PacketType::DamageObject);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_damage(&self, list: &Rc<DamageList>) {
        list.copy_from(&self.damage);
    }
    pub fn set_damage(&self, list: &Rc<DamageList>) {
        self.damage.copy_from(list);
    }
}

impl Packet for ServerDamageObjectPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let damage = &self.damage;
        let entries = damage.damage_entries.borrow().clone();
        if !self.begin_write(max_size)
            || !self.write_id(&self.object.get())
            || !self.write_bool(damage.destroyed.get())
            || !self.write_int32(damage.cause.get().0)
            || !self.write_id(&damage.inflictor_id.get())
            || !self.write_u_int16(entries.len() as u16)
        {
            return PacketResult::WriteFailed;
        }
        for entry in &entries {
            if !self.write_u_int16(entry.sub_object_id)
                || !self.write_byte(entry.fate.0 as u8)
                || !self.write_single(entry.health)
            {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let damage = &self.damage;
        let mut count = 0u16;
        let mut cause = 0i32;
        if !read_cell(&self.object, |value| self.read_id(value))
            || !read_cell(&damage.destroyed, |value| self.read_bool(value))
            || !self.read_int32(&mut cause)
        {
            return self.cursor().error.get();
        }
        damage.cause.set(DamageCause(cause));
        if !read_cell(&damage.inflictor_id, |value| self.read_id(value))
            || !self.read_u_int16(&mut count)
        {
            return self.cursor().error.get();
        }
        for _ in 0..count as u32 {
            let mut entry = DamageEntry::new_sub_object_id_health_fate(
                SubObjectIds::NONE,
                -1.0,
                DamageEntrySubObjectFate::Alive,
            );
            let mut fate = 0u8;
            if !self.read_u_int16(&mut entry.sub_object_id)
                || !self.read_byte(&mut fate)
                || !self.read_single(&mut entry.health)
            {
                return self.cursor().error.get();
            }
            entry.fate = DamageEntrySubObjectFate(fate as i32);
            damage.damage_entries.borrow_mut().push(entry);
        }
        self.end_read(read)
    }
}
