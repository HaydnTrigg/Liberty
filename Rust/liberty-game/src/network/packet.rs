use crate::Text;
use crate::common::AmbientScriptType;
use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::BehaviorOfferKind;
use crate::common::FormattedText;
use crate::common::FormattedTextNavigationMarker;
use crate::common::IGameId;
use crate::common::ObjectType;
use crate::common::Occupancy;
use crate::common::OfferResponseType;
use crate::common::Posture;
use crate::common::SequenceScriptType;
use crate::common::ServerClock;
use crate::common::StringId;
use crate::content::MissionKind;
use crate::network::PacketDirection;
use crate::network::PacketEquipItem;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::server::BarLines;
use crate::server::Death;
use crate::server::DestroyType;
use crate::server::DirectiveKind;
use crate::server::GotoType;
use crate::server::LoginResponseCode;
use crate::server::MissionMessageType;
use crate::server::Pause;
use crate::server::RankSource;
use crate::server::Saves;
use crate::server::SystemLifetime;
use glam::{Quat, Vec3};
use half::f16;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

const ORIENTATION_LIMIT: f32 = i16::MAX as f32;
const ORIENTATION_SCALE: f32 = ORIENTATION_LIMIT * std::f32::consts::SQRT_2;

pub trait PacketEnum: Copy {
    const SIZE: u32;
    fn to_bits(self) -> u32;
    fn from_bits(bits: u32) -> Self;
}

#[macro_export]
macro_rules! packet_open_enum {
    ($($name:ty: $raw:ty),* $(,)?) => {
        $(impl $crate::network::PacketEnum for $name {
            const SIZE: u32 = ::core::mem::size_of::<$raw>() as u32;
            fn to_bits(self) -> u32 {
                self.0 as u32
            }
            fn from_bits(bits: u32) -> Self {
                Self(bits as $raw)
            }
        })*
    };
}

#[macro_export]
macro_rules! packet_closed_enum {
    ($name:ty: $raw:ty { $($variant:ident),* $(,)? }) => {
        impl $crate::network::PacketEnum for $name {
            const SIZE: u32 = ::core::mem::size_of::<$raw>() as u32;
            fn to_bits(self) -> u32 {
                self as $raw as u32
            }
            fn from_bits(bits: u32) -> Self {
                $(if bits as $raw == <$name>::$variant as $raw {
                    return <$name>::$variant;
                })*
                <$name as ::core::default::Default>::default()
            }
        }
    };
}

crate::packet_open_enum!(StringId: u32, MissionKind: u8, ObjectType: u32);
crate::packet_closed_enum!(OfferResponseType: i32 { None, Character, Vendor });
crate::packet_closed_enum!(SequenceScriptType: i32 { Next, Offer, Accepted, Declined, Information, Stay, Group });
crate::packet_closed_enum!(BehaviorOfferKind: i32 { Blowoff, Bribe, Rumor, Mission, Information, Story });
crate::packet_closed_enum!(AmbientScriptType: i32 { None, Ambient, Traffic, OneShot });
crate::packet_closed_enum!(Occupancy: i32 { None, Npc, Player, OtherPlayer });
crate::packet_closed_enum!(Posture: i32 { None, Stand, SitLow, SitHigh, Special });
crate::packet_closed_enum!(DirectiveKind: u32 { Cancel, Delay, Dock, Follow, Goto, Idle });
crate::packet_closed_enum!(GotoType: i32 { Object, Position, Spline, None });
crate::packet_closed_enum!(MissionMessageType: i32 { Failed, Succeeded, Failure, Success, ShipLost, Objective, History, ObjectiveHistory, Start });
crate::packet_closed_enum!(DestroyType: u8 { Vanish, Fuse, Tractored });
crate::packet_closed_enum!(LoginResponseCode: u8 { Banned, InUse, NoPlayer, Accepted, None, NoFolder, Locked });
crate::packet_closed_enum!(Pause: u8 { Never, Solo });
crate::packet_closed_enum!(Death: u8 { RespawnAtBase, ReloadCheckpoint });
crate::packet_closed_enum!(RankSource: u8 { Worth, Story });
crate::packet_closed_enum!(BarLines: u8 { Multiplayer, SinglePlayer });
crate::packet_closed_enum!(Saves: u8 { Accounts, Slots });
crate::packet_closed_enum!(SystemLifetime: u8 { Persistent, UnloadWhenEmpty });

pub fn read_cell<T: Copy>(cell: &Cell<T>, read: impl FnOnce(&mut T) -> bool) -> bool {
    let mut value = cell.get();
    let result = read(&mut value);
    cell.set(value);
    result
}

pub fn transfer_cell<T: Copy>(cell: &Cell<T>, transfer: impl FnOnce(&mut T)) {
    let mut value = cell.get();
    transfer(&mut value);
    cell.set(value);
}

pub fn utf16_length(text: &str) -> u32 {
    text.encode_utf16().count() as u32
}

pub fn latin1_string(bytes: &[u8]) -> String {
    bytes.iter().map(|&byte| byte as char).collect()
}

pub struct PacketBase {
    pub r#type: Cell<PacketType>,
    pub reading: Cell<bool>,
    pub cursor: RefCell<Rc<PacketBufferCursor>>,
}

impl PacketBase {
    pub const MAX_TEXT_LENGTH: u32 = 16384;
    pub const DIRECTION_SHIFT: i32 = 16;
    const MESSAGE_MASK: u32 = 4095;
    pub fn new() -> Self {
        Self {
            r#type: Cell::new(PacketType::default()),
            reading: Cell::new(false),
            cursor: RefCell::new(PacketBufferCursor::new()),
        }
    }
    pub fn new_type(r#type: PacketType) -> Self {
        Self {
            r#type: Cell::new(r#type),
            reading: Cell::new(false),
            cursor: RefCell::new(PacketBufferCursor::new()),
        }
    }
    pub fn ansi_text(text: &str) -> String {
        let units: Vec<u16> = Self::ansi_bytes(text)
            .iter()
            .map(|&byte| byte as u16)
            .collect();
        Text::before_nul(&units)
    }
    pub fn terminated_ansi(text: Option<&str>) -> Vec<u8> {
        let Some(text) = text else {
            return Vec::new();
        };
        let mut bytes = Self::ansi_bytes(text);
        bytes.push(0);
        bytes
    }
    pub fn ansi_bytes(text: &str) -> Vec<u8> {
        text.encode_utf16()
            .map(|unit| {
                if unit <= u8::MAX as u16 {
                    unit as u8
                } else {
                    b'?'
                }
            })
            .collect()
    }
    pub fn make_type(direction: PacketDirection, message: u32) -> PacketType {
        PacketType((direction.0 << Self::DIRECTION_SHIFT) | message)
    }
    pub fn truncate(value: f64) -> i64 {
        if !(value > -9223372036854775808.0 && value < 9223372036854775808.0) {
            return i64::MIN;
        }
        value as i64
    }
    pub fn pack_unit(value: f32) -> i8 {
        Self::truncate(f64::from(value * 127.0)) as i8
    }
    pub fn unpack_unit(value: i8) -> f32 {
        f32::from(value) / 127.0
    }
    pub fn current_cursor(&self) -> Rc<PacketBufferCursor> {
        self.cursor.borrow().clone()
    }
    fn put(&self, at: usize, bytes: &[u8]) {
        self.current_cursor().buffer.borrow_mut()[at..at + bytes.len()].copy_from_slice(bytes);
    }
    fn get<const N: usize>(&self, at: usize) -> [u8; N] {
        let mut bytes = [0u8; N];
        bytes.copy_from_slice(&self.current_cursor().buffer.borrow()[at..at + N]);
        bytes
    }
    fn get_vec(&self, at: usize, count: usize) -> Vec<u8> {
        self.current_cursor().buffer.borrow()[at..at + count].to_vec()
    }
}

impl Default for PacketBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait Packet: Any {
    fn packet_base(&self) -> &PacketBase;
    fn packet_rc(&self) -> Rc<dyn Packet>;
    fn reading(&self) -> bool {
        self.packet_base().reading.get()
    }
    fn set_reading(&self, value: bool) {
        self.packet_base().reading.set(value);
    }
    fn cursor(&self) -> Rc<PacketBufferCursor> {
        self.packet_base().current_cursor()
    }
    fn transfer(&self) {
        packet_transfer(self)
    }
    fn transfer_bool(&self, value: &mut bool) {
        if self.reading() {
            self.read_bool(value);
        } else {
            self.write_bool(*value);
        }
    }
    fn transfer_u8(&self, value: &mut u8) {
        if self.reading() {
            self.read_byte(value);
        } else {
            self.write_byte(*value);
        }
    }
    fn transfer_u16(&self, value: &mut u16) {
        if self.reading() {
            self.read_u_int16(value);
        } else {
            self.write_u_int16(*value);
        }
    }
    fn transfer_u32(&self, value: &mut u32) {
        if self.reading() {
            self.read_u_int32(value);
        } else {
            self.write_u_int32(*value);
        }
    }
    fn transfer_i32(&self, value: &mut i32) {
        let mut raw = *value as u32;
        self.transfer_u32(&mut raw);
        *value = raw as i32;
    }
    fn transfer_text(&self, text: &Rc<FormattedText>) {
        if self.reading() {
            self.read_formatted_text(text);
        } else {
            self.write_formatted_text(text);
        }
    }
    fn transfer_terminated_ansi(&self, text: &mut String) {
        let terminated = if text.is_empty() {
            Vec::new()
        } else {
            PacketBase::terminated_ansi(Some(text))
        };
        let mut length = terminated.len() as u32;
        self.transfer_u32(&mut length);
        if !self.reading() {
            self.write_bytes(&terminated, length);
            return;
        }
        let mut read = None;
        self.read_terminated_ansi(&mut read, length);
        *text = read.unwrap_or_default();
    }
    fn transfer_f32(&self, value: &mut f32) {
        if self.reading() {
            self.read_single(value);
        } else {
            self.write_single(*value);
        }
    }
    fn transfer_id<T: IGameId<T> + 'static>(&self, id: &mut T)
    where
        Self: Sized,
    {
        if self.reading() {
            self.read_id(id);
        } else {
            self.write_id(id);
        }
    }
    fn transfer_enum<T: PacketEnum>(&self, value: &mut T)
    where
        Self: Sized,
    {
        match T::SIZE {
            1 => {
                let mut raw = value.to_bits() as u8;
                self.transfer_u8(&mut raw);
                if self.reading() {
                    *value = T::from_bits(raw as u32);
                }
            }
            2 => {
                let mut raw = value.to_bits() as u16;
                self.transfer_u16(&mut raw);
                if self.reading() {
                    *value = T::from_bits(raw as u32);
                }
            }
            _ => {
                let mut raw = value.to_bits();
                self.transfer_u32(&mut raw);
                if self.reading() {
                    *value = T::from_bits(raw);
                }
            }
        }
    }
    fn transfer_vector(&self, value: &mut Vec3) {
        self.transfer_f32(&mut value.x);
        self.transfer_f32(&mut value.y);
        self.transfer_f32(&mut value.z);
    }
    fn transfer_quaternion(&self, value: &mut Quat) {
        self.transfer_f32(&mut value.w);
        self.transfer_f32(&mut value.x);
        self.transfer_f32(&mut value.y);
        self.transfer_f32(&mut value.z);
    }
    fn transfer_small(&self, id: &mut ArchetypeId) {
        let mut small = Archetype::large_id_to_small_id(*id);
        self.transfer_u16(&mut small);
        if self.reading() {
            *id = Archetype::small_id_to_large_id(small);
        }
    }
    fn transfer_packed(&self, value: &mut Quat) {
        self.transfer_packed_value(&mut value.x);
        self.transfer_packed_value(&mut value.y);
        self.transfer_packed_value(&mut value.z);
        self.transfer_packed_value(&mut value.w);
    }
    fn transfer_packed_value(&self, value: &mut f32) {
        let mut packed = PacketBase::pack_unit(*value) as u8;
        self.transfer_u8(&mut packed);
        if self.reading() {
            *value = PacketBase::unpack_unit(packed as i8);
        }
    }
    fn set_type(&self, packet_type: PacketType) {
        self.packet_base().r#type.set(packet_type);
    }
    fn write_byte(&self, value: u8) -> bool {
        self.write_raw(&[value])
    }
    fn write_s_byte(&self, value: i8) -> bool {
        self.write_byte(value as u8)
    }
    fn write_bool(&self, value: bool) -> bool {
        self.write_byte(if value { 1 } else { 0 })
    }
    fn write_u_int16(&self, value: u16) -> bool {
        self.write_raw(&value.to_le_bytes())
    }
    fn write_int16(&self, value: i16) -> bool {
        self.write_u_int16(value as u16)
    }
    fn write_u_int32(&self, value: u32) -> bool {
        self.write_raw(&value.to_le_bytes())
    }
    fn write_id<T: IGameId<T> + 'static>(&self, id: &T) -> bool
    where
        Self: Sized,
    {
        self.write_u_int32(id.value())
    }
    fn write_int32(&self, value: i32) -> bool {
        self.write_u_int32(value as u32)
    }
    fn write_single(&self, value: f32) -> bool {
        self.write_u_int32(value.to_bits())
    }
    fn write_double(&self, value: f64) -> bool {
        self.write_raw(&value.to_le_bytes())
    }
    fn write_server_time(&self, time: f64) -> bool {
        self.write_u_int32(ServerClock::to_wire(time))
    }
    fn write_vector(&self, value: Vec3) -> bool {
        self.write_raw(&value.to_array().map(f32::to_le_bytes).concat())
    }
    fn write_quaternion(&self, value: Quat) -> bool {
        self.write_raw(
            &[value.w, value.x, value.y, value.z]
                .map(f32::to_le_bytes)
                .concat(),
        )
    }
    fn write_orientation(&self, value: Quat) -> bool {
        let mut components = value.normalize().to_array();
        let largest = (0..4)
            .max_by(|&left, &right| components[left].abs().total_cmp(&components[right].abs()))
            .unwrap_or(3);
        if components[largest] < 0.0 {
            components = components.map(|component| -component);
        }
        self.write_byte(largest as u8)
            && (0..4).filter(|&index| index != largest).all(|index| {
                self.write_int16(
                    (components[index] * ORIENTATION_SCALE)
                        .round()
                        .clamp(-ORIENTATION_LIMIT, ORIENTATION_LIMIT) as i16,
                )
            })
    }
    fn write_half_vector(&self, value: Vec3) -> bool {
        value.to_array().into_iter().all(|component| {
            self.write_u_int16(
                f16::from_f32(component.clamp(f16::MIN.to_f32(), f16::MAX.to_f32())).to_bits(),
            )
        })
    }
    fn write_u_int32s(&self, values: &[u32], count: u32) -> bool {
        let Some(at) = self.take(count as u64 * 4, PacketResult::WriteFailed) else {
            return false;
        };
        let mut bytes = Vec::with_capacity(count as usize * 4);
        for value in &values[..count as usize] {
            bytes.extend_from_slice(&value.to_le_bytes());
        }
        self.packet_base().put(at, &bytes);
        true
    }
    fn write_chars(&self, text: &[u16], count: u32) -> bool {
        let Some(at) = self.take(count as u64 * 2, PacketResult::WriteFailed) else {
            return false;
        };
        let mut bytes = Vec::with_capacity(count as usize * 2);
        for character in &text[..count as usize] {
            bytes.extend_from_slice(&character.to_le_bytes());
        }
        self.packet_base().put(at, &bytes);
        true
    }
    fn write_raw(&self, bytes: &[u8]) -> bool {
        let Some(at) = self.take(bytes.len() as u64, PacketResult::WriteFailed) else {
            return false;
        };
        self.packet_base().put(at, bytes);
        true
    }
    fn read_byte(&self, value: &mut u8) -> bool {
        let Some(at) = self.take(1, PacketResult::ReadFailed) else {
            return false;
        };
        *value = self.packet_base().get::<1>(at)[0];
        true
    }
    fn read_byte_u16(&self, value: &mut u16) -> bool {
        let mut raw = 0u8;
        if !self.read_byte(&mut raw) {
            return false;
        }
        *value = raw as u16;
        true
    }
    fn read_byte_i32(&self, value: &mut i32) -> bool {
        let mut raw = 0u8;
        if !self.read_byte(&mut raw) {
            return false;
        }
        *value = raw as i32;
        true
    }
    fn read_byte_u32(&self, value: &mut u32) -> bool {
        let mut raw = 0u8;
        if !self.read_byte(&mut raw) {
            return false;
        }
        *value = raw as u32;
        true
    }
    fn read_s_byte(&self, value: &mut i8) -> bool {
        let mut raw = 0u8;
        if !self.read_byte(&mut raw) {
            return false;
        }
        *value = raw as i8;
        true
    }
    fn read_s_byte_value(&self, value: &mut u32) -> bool {
        let mut raw = 0i8;
        if !self.read_s_byte(&mut raw) {
            return false;
        }
        *value = raw as u32;
        true
    }
    fn read_bool(&self, value: &mut bool) -> bool {
        let mut raw = 0u8;
        if !self.read_byte(&mut raw) {
            return false;
        }
        *value = raw != 0;
        true
    }
    fn read_u_int16(&self, value: &mut u16) -> bool {
        let Some(at) = self.take(2, PacketResult::ReadFailed) else {
            return false;
        };
        *value = u16::from_le_bytes(self.packet_base().get::<2>(at));
        true
    }
    fn read_int16(&self, value: &mut i16) -> bool {
        let mut raw = 0u16;
        if !self.read_u_int16(&mut raw) {
            return false;
        }
        *value = raw as i16;
        true
    }
    fn read_u_int32(&self, value: &mut u32) -> bool {
        let Some(at) = self.take(4, PacketResult::ReadFailed) else {
            return false;
        };
        *value = u32::from_le_bytes(self.packet_base().get::<4>(at));
        true
    }
    fn read_id<T: IGameId<T> + 'static>(&self, id: &mut T) -> bool
    where
        Self: Sized,
    {
        let mut raw = 0u32;
        if !self.read_u_int32(&mut raw) {
            return false;
        }
        *id = T::create(raw);
        true
    }
    fn read_int32(&self, value: &mut i32) -> bool {
        let mut raw = 0u32;
        if !self.read_u_int32(&mut raw) {
            return false;
        }
        *value = raw as i32;
        true
    }
    fn read_enum<T: PacketEnum>(&self, value: &mut T) -> bool
    where
        Self: Sized,
    {
        let mut raw = 0u32;
        if !self.read_u_int32(&mut raw) {
            return false;
        }
        *value = T::from_bits(raw);
        true
    }
    fn read_single(&self, value: &mut f32) -> bool {
        let mut raw = 0u32;
        if !self.read_u_int32(&mut raw) {
            return false;
        }
        *value = f32::from_bits(raw);
        true
    }
    fn read_double(&self, value: &mut f64) -> bool {
        let Some(at) = self.take(8, PacketResult::ReadFailed) else {
            return false;
        };
        *value = f64::from_le_bytes(self.packet_base().get::<8>(at));
        true
    }
    fn read_server_time(&self, time: &mut f64) -> bool {
        let mut tick = 0u32;
        if !self.read_u_int32(&mut tick) {
            return false;
        }
        *time = ServerClock::from_wire(tick);
        true
    }
    fn read_vector(&self, value: &mut Vec3) -> bool {
        let Some(at) = self.take(12, PacketResult::ReadFailed) else {
            return false;
        };
        *value = Vec3::from_array(std::array::from_fn(|index| {
            f32::from_le_bytes(self.packet_base().get::<4>(at + index * 4))
        }));
        true
    }
    fn read_quaternion(&self, value: &mut Quat) -> bool {
        let Some(at) = self.take(16, PacketResult::ReadFailed) else {
            return false;
        };
        let [w, x, y, z]: [f32; 4] = std::array::from_fn(|index| {
            f32::from_le_bytes(self.packet_base().get::<4>(at + index * 4))
        });
        *value = Quat::from_xyzw(x, y, z, w);
        true
    }
    fn read_orientation(&self, value: &mut Quat) -> bool {
        let mut largest = 0u8;
        if !self.read_byte(&mut largest) {
            return false;
        }
        let largest = usize::from(largest & 3);
        let mut components = [0.0f32; 4];
        for index in (0..4).filter(|&index| index != largest) {
            let mut packed = 0i16;
            if !self.read_int16(&mut packed) {
                return false;
            }
            components[index] = f32::from(packed) / ORIENTATION_SCALE;
        }
        let rest: f32 = components
            .iter()
            .map(|component| component * component)
            .sum();
        components[largest] = (1.0 - rest).max(0.0).sqrt();
        *value = Quat::from_array(components).normalize();
        true
    }
    fn read_half_vector(&self, value: &mut Vec3) -> bool {
        let mut components = [0.0f32; 3];
        for component in &mut components {
            let mut raw = 0u16;
            if !self.read_u_int16(&mut raw) {
                return false;
            }
            *component = f16::from_bits(raw).to_f32();
        }
        *value = Vec3::from_array(components);
        true
    }
    fn read_u_int32s(&self, values: &mut [u32], count: u32) -> bool {
        let Some(at) = self.take(count as u64 * 4, PacketResult::ReadFailed) else {
            return false;
        };
        let bytes = self.packet_base().get_vec(at, count as usize * 4);
        for (value_index, value) in values[..count as usize].iter_mut().enumerate() {
            let offset = value_index * 4;
            *value = u32::from_le_bytes([
                bytes[offset],
                bytes[offset + 1],
                bytes[offset + 2],
                bytes[offset + 3],
            ]);
        }
        true
    }
    fn read_u_int32_array(&self, array: &mut Vec<u32>, count: u32) -> bool {
        if !self.can_read(count as u64 * 4) {
            return false;
        }
        let mut fresh = vec![0u32; count as usize + 1];
        if !self.read_u_int32s(&mut fresh, count) {
            return false;
        }
        *array = fresh;
        true
    }
    fn read_byte_array(&self, array: &mut Option<Vec<u8>>, count: u32) -> bool {
        *array = None;
        if !self.can_read(count as u64) {
            return false;
        }
        let mut fresh = vec![0u8; count as usize + 1];
        if !self.read_bytes(&mut fresh, count) {
            return false;
        }
        *array = Some(fresh);
        true
    }
    fn read_chars(&self, text: &mut String, count: u32) -> bool {
        let Some(at) = self.take(count as u64 * 2, PacketResult::ReadFailed) else {
            return false;
        };
        *text = Text::from_utf16(&self.packet_base().get_vec(at, count as usize * 2));
        true
    }
    fn write_wide_text(&self, text: &str) -> bool {
        let units: Vec<u16> = text.encode_utf16().collect();
        self.write_u_int32(units.len() as u32) && self.write_chars(&units, units.len() as u32)
    }
    fn write_ansi_text(&self, text: &str) -> bool {
        let length = utf16_length(text);
        self.write_u_int32(length) && self.write_bytes(&PacketBase::ansi_bytes(text), length)
    }
    fn read_wide_text(&self, text: &mut String) -> bool {
        let mut length = 0u32;
        self.read_text_length(&mut length) && self.read_chars(text, length)
    }
    fn read_ansi_text(&self, text: &mut String) -> bool {
        let mut length = 0u32;
        if !self.read_text_length(&mut length) {
            return false;
        }
        let Some(at) = self.take(length as u64, PacketResult::ReadFailed) else {
            return false;
        };
        *text = latin1_string(&self.packet_base().get_vec(at, length as usize));
        true
    }
    fn read_text_length(&self, length: &mut u32) -> bool {
        if !self.read_u_int32(length) {
            return false;
        }
        if *length >= PacketBase::MAX_TEXT_LENGTH {
            self.cursor().error.set(PacketResult::TooLong);
            return false;
        }
        true
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        packet_serialize(self, buffer, max_size, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        packet_deserialize(self, buffer, max_size, read)
    }
    fn claim(&self, count: u64, error_code: PacketResult) -> bool {
        let cursor = self.cursor();
        if cursor.error.get() != PacketResult::Ok {
            return false;
        }
        if cursor.size.get() as u64 + count > cursor.max_size.get() as u64 {
            cursor.error.set(error_code);
            return false;
        }
        cursor
            .size
            .set(cursor.size.get().wrapping_add(count as u32));
        true
    }
    fn take(&self, count: u64, error_code: PacketResult) -> Option<usize> {
        if !self.claim(count, error_code) {
            return None;
        }
        let cursor = self.cursor();
        let start = cursor.position.get() as usize;
        let end = start + count as usize;
        if !self.reading() {
            let mut buffer = cursor.buffer.borrow_mut();
            if buffer.len() < end {
                buffer.resize(end, 0);
            }
        }
        cursor.position.set(end as i32);
        Some(start)
    }
    fn begin_write(&self, max_size: u32) -> bool {
        let cursor = PacketBufferCursor::new();
        cursor.position.set(0);
        cursor.max_size.set(max_size);
        *self.packet_base().cursor.borrow_mut() = cursor;

        let packet_type = self.packet_base().r#type.get().0;
        let message = (packet_type & PacketBase::MESSAGE_MASK) as u16;
        let direction = ((packet_type >> PacketBase::DIRECTION_SHIFT) & 0xFF) as u16;
        self.write_u_int16(message | (direction << 8))
    }
    fn end_write(&self, buffer: &mut [u8], written: &mut u32) -> PacketResult {
        let cursor = self.cursor();
        let size = cursor.size.get();
        let data = cursor.buffer.borrow();
        buffer[..data.len()].copy_from_slice(&data);
        *written = size;
        PacketResult::Ok
    }
    fn write_bytes(&self, data: &[u8], count: u32) -> bool {
        let Some(at) = self.take(count as u64, PacketResult::WriteFailed) else {
            return false;
        };
        self.packet_base().put(at, &data[..count as usize]);
        true
    }
    fn write_size_at(&self, offset: i32) {
        let size = (self.cursor().position.get() - offset) as u32 - 4;
        self.packet_base().put(offset as usize, &size.to_le_bytes());
    }
    fn write_string(&self, text: &str) -> bool {
        let units: Vec<u16> = text.encode_utf16().collect();
        let length = units.len() as u16;
        self.write_u_int16(length) && self.write_chars(&units, length as u32)
    }
    fn begin_read(&self, buffer: &[u8], max_size: u32) {
        let cursor = PacketBufferCursor::new();
        let available = buffer.len().min(max_size as usize);
        *cursor.buffer.borrow_mut() = buffer[..available].to_vec();
        cursor.position.set(0);
        cursor.max_size.set(max_size);
        *self.packet_base().cursor.borrow_mut() = cursor;
    }
    fn end_read(&self, read: &mut u32) -> PacketResult {
        *read = self.cursor().size.get();
        PacketResult::Ok
    }
    fn read_bytes(&self, data: &mut [u8], count: u32) -> bool {
        let Some(at) = self.take(count as u64, PacketResult::ReadFailed) else {
            return false;
        };
        data[..count as usize].copy_from_slice(&self.packet_base().get_vec(at, count as usize));
        true
    }
    fn skip(&self, count: u32, error_code: PacketResult) -> bool {
        self.take(count as u64, error_code).is_some()
    }
    fn can_read(&self, bytes: u64) -> bool {
        let cursor = self.cursor();
        if cursor.error.get() != PacketResult::Ok {
            return false;
        }
        if cursor.size.get() as u64 + bytes > cursor.max_size.get() as u64 {
            cursor.error.set(PacketResult::ReadFailed);
            return false;
        }
        true
    }
    fn read_string(&self, text: &mut Option<String>) -> bool {
        *text = None;

        let mut length = 0u16;
        if !self.read_u_int16(&mut length) {
            return false;
        }

        if length == 0 {
            let cursor = self.cursor();
            cursor.position.set(cursor.position.get() - 2);
            return true;
        }
        let mut read = String::new();
        if !self.read_chars(&mut read, length as u32) {
            return false;
        }
        *text = Some(read);
        true
    }
    fn skip_formatted_text(&self, depth: i32) -> bool {
        let mut count = 0u16;
        if !self.skip(4, PacketResult::ReadFailed) || !self.read_u_int16(&mut count) {
            return false;
        }
        for _ in 0..count {
            let mut r#type = 0u16;
            if !self.read_u_int16(&mut r#type) || !self.skip(1, PacketResult::ReadFailed) {
                return false;
            }
            if r#type == b'!' as u16 {
                if depth == FormattedText::MAX_NESTING {
                    self.cursor().error.set(PacketResult::TooLong);
                    return false;
                }
                if !self.skip_formatted_text(depth + 1) {
                    return false;
                }
            } else if !self.skip(
                if r#type == b'N' as u16 {
                    FormattedTextNavigationMarker::SIZE as u32
                } else {
                    4
                },
                PacketResult::ReadFailed,
            ) {
                return false;
            }
        }
        true
    }
    fn write_formatted_text(&self, text: &Rc<FormattedText>) -> bool {
        let offset = self.cursor().position.get() as usize;
        let bytes = text.get_flattened_size();
        if !self.skip(bytes, PacketResult::WriteFailed) {
            return false;
        }
        let cursor = self.cursor();
        let mut buffer = cursor.buffer.borrow_mut();
        text.flatten(&mut buffer[offset..], bytes);
        true
    }
    fn read_formatted_text(&self, text: &Rc<FormattedText>) -> bool {
        let offset = self.cursor().position.get() as usize;
        let start = self.cursor().size.get();
        if !self.skip_formatted_text(0) {
            return false;
        }
        let cursor = self.cursor();
        let size = cursor.size.get() - start;
        let buffer = cursor.buffer.borrow();
        text.unflatten(&buffer[offset..], size);
        true
    }
    fn read_terminated_ansi(&self, text: &mut Option<String>, length: u32) -> bool {
        if length == 0 {
            *text = None;
            return true;
        }
        let Some(at) = self.take(length as u64, PacketResult::ReadFailed) else {
            return false;
        };
        let bytes = self.packet_base().get_vec(at, length as usize);
        let end = bytes
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(bytes.len());
        *text = Some(latin1_string(&bytes[..end]));
        true
    }
    fn write_equip_item(&self, item: &Rc<PacketEquipItem>) -> bool {
        let hardpoint = PacketBase::terminated_ansi(item.hardpoint.borrow().as_deref());
        self.write_int32(item.count.get())
            && self.write_single(item.status.get())
            && self.write_u_int32(item.archetype_id.get().value)
            && self.write_u_int16(item.sub_object_id.get())
            && self.write_bool(item.equipped.get())
            && self.write_bool(item.temporary.get())
            && self.write_u_int16(hardpoint.len() as u16)
            && self.write_bytes(&hardpoint, hardpoint.len() as u32)
    }
    fn read_equip_item(&self, item: &Rc<PacketEquipItem>) -> bool {
        let mut hardpoint_length = 0u16;
        let mut archetype_id = item.archetype_id.get().value;
        let mut hardpoint = item.hardpoint.borrow().clone();

        read_cell(&item.count, |value| self.read_int32(value))
            && read_cell(&item.status, |value| self.read_single(value))
            && {
                let read = self.read_u_int32(&mut archetype_id);
                item.archetype_id.set(ArchetypeId::new(archetype_id));
                read
            }
            && read_cell(&item.sub_object_id, |value| self.read_u_int16(value))
            && read_cell(&item.equipped, |value| self.read_bool(value))
            && read_cell(&item.temporary, |value| self.read_bool(value))
            && self.read_u_int16(&mut hardpoint_length)
            && {
                let read = self.read_terminated_ansi(&mut hardpoint, hardpoint_length as u32);
                *item.hardpoint.borrow_mut() = hardpoint;
                read
            }
    }
}

pub fn packet_transfer<This: Packet + ?Sized>(_this: &This) {}

pub fn packet_serialize<This: Packet + ?Sized>(
    this: &This,
    buffer: &mut [u8],
    max_size: u32,
    written: &mut u32,
) -> PacketResult {
    this.set_reading(false);
    if !this.begin_write(max_size) {
        return PacketResult::WriteFailed;
    }
    this.transfer();
    if this.cursor().error.get() != PacketResult::Ok {
        PacketResult::WriteFailed
    } else {
        this.end_write(buffer, written)
    }
}

pub fn packet_deserialize<This: Packet + ?Sized>(
    this: &This,
    buffer: &[u8],
    max_size: u32,
    read: &mut u32,
) -> PacketResult {
    this.set_reading(true);
    this.begin_read(buffer, max_size);
    this.transfer();
    let error = this.cursor().error.get();
    if error != PacketResult::Ok {
        error
    } else {
        this.end_read(read)
    }
}

#[derive(Default)]
pub struct PacketBufferCursor {
    pub this: Weak<Self>,
    pub size: Cell<u32>,
    pub max_size: Cell<u32>,
    pub buffer: RefCell<Vec<u8>>,
    pub position: Cell<i32>,
    pub error: Cell<PacketResult>,
}

impl PacketBufferCursor {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            size: Cell::new(0),
            max_size: Cell::new(0),
            buffer: RefCell::new(Default::default()),
            position: Cell::new(0),
            error: Cell::new(PacketResult::Ok),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
