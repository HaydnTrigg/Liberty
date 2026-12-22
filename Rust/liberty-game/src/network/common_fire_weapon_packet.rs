use crate::common::ObjectId;
use crate::network::FireWeaponFlags;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::PacketVector;
use crate::network::read_cell;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonFireWeaponPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub object: Cell<ObjectId>,
    pub target: Cell<PacketVector>,
    pub hardpoint_ids: RefCell<Vec<u16>>,
}

impl CommonFireWeaponPacket {
    const BYTE_RANGE: f64 = 64.0;
    const SHORT_RANGE: f64 = 8192.0;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            object: Cell::new(ObjectId::none()),
            target: Cell::new(PacketVector::new(f32::MAX, f32::MAX, f32::MAX)),
            hardpoint_ids: RefCell::new(Vec::new()),
        });
        packet.set_type(PacketType::FireWeapon);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonFireWeaponPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) || !self.write_id(&self.object.get()) {
            return PacketResult::WriteFailed;
        }

        let target = self.target.get();
        let mut flags = FireWeaponFlags::default();
        let absolute_x = (target.x as f64).abs() as f32;
        if (absolute_x as f64) < Self::BYTE_RANGE {
            flags = FireWeaponFlags::XByte;
        } else if (absolute_x as f64) < Self::SHORT_RANGE {
            flags = FireWeaponFlags::XShort;
        }
        let absolute_y = (target.y as f64).abs() as f32;
        if (absolute_y as f64) < Self::BYTE_RANGE {
            flags |= FireWeaponFlags::YByte;
        } else if (absolute_y as f64) < Self::SHORT_RANGE {
            flags |= FireWeaponFlags::YShort;
        }
        if (target.z as f64).abs() < Self::BYTE_RANGE {
            flags |= FireWeaponFlags::ZByte;
        }
        let hardpoint_ids = self.hardpoint_ids.borrow().clone();
        if hardpoint_ids.len() == 1 {
            flags |= FireWeaponFlags::OneHardpoint;
        }

        let write_coordinate =
            |value: f32, byte_flag: FireWeaponFlags, short_flag: FireWeaponFlags| -> bool {
                if flags.contains(byte_flag) {
                    return self.write_s_byte(PacketBase::truncate(
                        (value * (1.0f32 / Self::BYTE_RANGE as f32)) as f64 * 127.0,
                    ) as i8);
                }
                if flags.contains(short_flag) {
                    return self.write_int16(PacketBase::truncate(
                        (value * (1.0f32 / Self::SHORT_RANGE as f32)) as f64 * 32767.0,
                    ) as i16);
                }
                self.write_single(value)
            };

        if !self.write_byte(flags.bits())
            || !write_coordinate(target.x, FireWeaponFlags::XByte, FireWeaponFlags::XShort)
            || !write_coordinate(target.y, FireWeaponFlags::YByte, FireWeaponFlags::YShort)
            || !write_coordinate(target.z, FireWeaponFlags::ZByte, FireWeaponFlags::ZShort)
        {
            return PacketResult::WriteFailed;
        }

        let hardpoint_count = hardpoint_ids.len() as u8;
        if hardpoint_count != 1 && !self.write_byte(hardpoint_count) {
            return PacketResult::WriteFailed;
        }

        for hardpoint_id in hardpoint_ids {
            if !self.write_u_int16(hardpoint_id) {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.object, |value| self.read_id(value)) {
            return self.cursor().error.get();
        }

        let mut flag_byte = 0u8;
        if !self.read_byte(&mut flag_byte) {
            return self.cursor().error.get();
        }
        let flags = FireWeaponFlags(flag_byte);

        let read_coordinate =
            |value: &mut f32, byte_flag: FireWeaponFlags, short_flag: FireWeaponFlags| -> bool {
                if flags.contains(byte_flag) {
                    let mut packed = 0i8;
                    if !self.read_s_byte(&mut packed) {
                        return false;
                    }
                    *value = (packed as f64 * (Self::BYTE_RANGE / 127.0)) as f32;
                    return true;
                }
                if flags.contains(short_flag) {
                    let mut packed = 0i16;
                    if !self.read_int16(&mut packed) {
                        return false;
                    }
                    *value = (packed as f64 * (Self::SHORT_RANGE / 32767.0)) as f32;
                    return true;
                }
                self.read_single(value)
            };

        let mut target = self.target.get();
        let result = read_coordinate(
            &mut target.x,
            FireWeaponFlags::XByte,
            FireWeaponFlags::XShort,
        ) && read_coordinate(
            &mut target.y,
            FireWeaponFlags::YByte,
            FireWeaponFlags::YShort,
        ) && read_coordinate(
            &mut target.z,
            FireWeaponFlags::ZByte,
            FireWeaponFlags::ZShort,
        );
        self.target.set(target);
        if !result {
            return self.cursor().error.get();
        }

        let mut hardpoint_count = 0u8;
        if flags.contains(FireWeaponFlags::OneHardpoint) {
            hardpoint_count = 1;
        } else if !self.read_byte(&mut hardpoint_count) {
            return self.cursor().error.get();
        }

        for _ in 0..hardpoint_count {
            let mut hardpoint_id = 0u16;
            if !self.read_u_int16(&mut hardpoint_id) {
                return self.cursor().error.get();
            }
            self.hardpoint_ids.borrow_mut().push(hardpoint_id);
        }
        self.end_read(read)
    }
}
