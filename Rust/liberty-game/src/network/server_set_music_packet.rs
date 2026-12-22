use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerSetMusicPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub space_music: Cell<u32>,
    pub danger_music: Cell<u32>,
    pub battle_music: Cell<u32>,
    pub override_music: Cell<u32>,
    pub play_once: Cell<bool>,
    pub cross_fade_duration: Cell<f32>,
}

impl ServerSetMusicPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            space_music: Cell::new(0),
            danger_music: Cell::new(0),
            battle_music: Cell::new(0),
            override_music: Cell::new(0),
            play_once: Cell::new(false),
            cross_fade_duration: Cell::new(0.0),
        });
        packet.set_type(PacketType::SetMusic);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerSetMusicPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size)
            || !self.write_u_int32(self.space_music.get())
            || !self.write_u_int32(self.danger_music.get())
            || !self.write_u_int32(self.battle_music.get())
            || !self.write_u_int32(self.override_music.get())
            || !self.write_bool(self.play_once.get())
            || !self.write_single(self.cross_fade_duration.get())
        {
            return PacketResult::WriteFailed;
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        if !read_cell(&self.space_music, |value| self.read_u_int32(value))
            || !read_cell(&self.danger_music, |value| self.read_u_int32(value))
            || !read_cell(&self.battle_music, |value| self.read_u_int32(value))
            || !read_cell(&self.override_music, |value| self.read_u_int32(value))
            || !read_cell(&self.play_once, |value| self.read_bool(value))
            || !read_cell(&self.cross_fade_duration, |value| self.read_single(value))
        {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
