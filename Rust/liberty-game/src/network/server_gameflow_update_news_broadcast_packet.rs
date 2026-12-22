use crate::common::NewsBroadcastProperties;
use crate::common::NewsIcon;
use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ServerGameflowUpdateNewsBroadcastPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub news: Rc<NewsBroadcastProperties>,
}

impl ServerGameflowUpdateNewsBroadcastPacket {
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            news: NewsBroadcastProperties::new(),
        });
        packet.set_type(PacketType::GameflowUpdateNewsBroadcast);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for ServerGameflowUpdateNewsBroadcastPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        if !self.begin_write(max_size) {
            return PacketResult::WriteFailed;
        }

        let size_at = self.cursor().position.get();
        let news = &self.news;
        let logo = news.logo.borrow().clone();
        if !self.write_u_int32(0)
            || !self.write_u_int32(news.id.get())
            || !self.write_id(&news.base_2.get())
            || !self.write_bool(news.breaking.get())
            || !self.write_bool(news.autoselect.get())
            || !self.write_int32(news.icon.get().0)
            || !self.write_formatted_text(&news.category)
            || !self.write_formatted_text(&news.headline)
            || !self.write_formatted_text(&news.text)
            || !self.write_ansi_text(&logo)
            || !self.write_u_int32(news.audio.get())
        {
            return PacketResult::WriteFailed;
        }
        self.write_size_at(size_at);
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        if !self.read_u_int32(&mut size) || !self.can_read(size as u64) {
            return self.cursor().error.get();
        }

        let end = self.cursor().size.get().wrapping_add(size);
        let news = &self.news;
        let mut breaking = 0u8;
        let mut autoselect = 0u8;
        let mut icon = 0i32;
        let mut logo = news.logo.borrow().clone();
        let result = read_cell(&news.id, |value| self.read_u_int32(value))
            && read_cell(&news.base_2, |value| self.read_id(value))
            && self.read_byte(&mut breaking)
            && self.read_byte(&mut autoselect)
            && self.read_int32(&mut icon)
            && self.read_formatted_text(&news.category)
            && self.read_formatted_text(&news.headline)
            && self.read_formatted_text(&news.text)
            && {
                let read = self.read_ansi_text(&mut logo);
                *news.logo.borrow_mut() = logo;
                read
            }
            && read_cell(&news.audio, |value| self.read_u_int32(value));
        if !result {
            return self.cursor().error.get();
        }
        if self.cursor().size.get() != end {
            return PacketResult::InvalidArgument;
        }
        news.icon.set(NewsIcon(icon));
        news.breaking.set(breaking == 1);
        news.autoselect.set(autoselect == 1);
        self.end_read(read)
    }
}
