use crate::network::Packet;
use crate::network::PacketBase;
use crate::network::PacketResult;
use crate::network::PacketType;
use crate::network::read_cell;
use crate::server::BestPath;
use crate::server::BestPathWaypoint;
use std::rc::Rc;
use std::rc::Weak;

pub struct CommonRequestBestPathPacket {
    pub this: Weak<Self>,
    pub base: PacketBase,
    pub path: Rc<BestPath>,
}

impl CommonRequestBestPathPacket {
    pub const HEADER_SIZE: u32 = 10;
    pub const WAYPOINT_SIZE: u32 = 20;
    pub fn new() -> Rc<Self> {
        let packet = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: PacketBase::new(),
            path: BestPath::new(),
        });
        packet.set_type(PacketType::RequestBestPath);
        packet
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl Packet for CommonRequestBestPathPacket {
    fn packet_base(&self) -> &PacketBase {
        &self.base
    }
    fn packet_rc(&self) -> Rc<dyn Packet> {
        self.rc()
    }
    fn serialize(&self, buffer: &mut [u8], max_size: u32, written: &mut u32) -> PacketResult {
        let waypoints = self.path.waypoints.borrow().clone();
        let count = waypoints.len() as u32;
        if !self.begin_write(max_size)
            || !self.write_u_int32(
                Self::HEADER_SIZE.wrapping_add(count.wrapping_mul(Self::WAYPOINT_SIZE)),
            )
            || !self.write_u_int32(self.path.id.get())
            || !self.write_int32(count as i32)
            || !self.write_bool(self.path.failed.get())
            || !self.write_bool(self.path.jump_holes.get())
        {
            return PacketResult::WriteFailed;
        }
        for waypoint in &waypoints {
            if !self.write_single(waypoint.position.x)
                || !self.write_single(waypoint.position.y)
                || !self.write_single(waypoint.position.z)
                || !self.write_id(&waypoint.object)
                || !self.write_id(&waypoint.system)
            {
                return PacketResult::WriteFailed;
            }
        }
        self.end_write(buffer, written)
    }
    fn deserialize(&self, buffer: &[u8], max_size: u32, read: &mut u32) -> PacketResult {
        self.begin_read(buffer, max_size);
        let mut size = 0u32;
        let mut count = 0i32;
        if !self.read_u_int32(&mut size)
            || !read_cell(&self.path.id, |value| self.read_u_int32(value))
            || !self.read_int32(&mut count)
            || !read_cell(&self.path.failed, |value| self.read_bool(value))
            || !read_cell(&self.path.jump_holes, |value| self.read_bool(value))
        {
            return self.cursor().error.get();
        }
        if count < 0
            || size as u64 != Self::HEADER_SIZE as u64 + count as u64 * Self::WAYPOINT_SIZE as u64
        {
            return PacketResult::InvalidArgument;
        }
        if !self.can_read(count as u64 * Self::WAYPOINT_SIZE as u64) {
            return self.cursor().error.get();
        }

        let mut waypoints = self.path.waypoints.borrow().clone();
        waypoints.resize(count as usize, BestPathWaypoint::default());
        let mut result = true;
        for waypoint in waypoints.iter_mut() {
            if !self.read_single(&mut waypoint.position.x)
                || !self.read_single(&mut waypoint.position.y)
                || !self.read_single(&mut waypoint.position.z)
                || !self.read_id(&mut waypoint.object)
                || !self.read_id(&mut waypoint.system)
            {
                result = false;
                break;
            }
        }
        *self.path.waypoints.borrow_mut() = waypoints;
        if !result {
            return self.cursor().error.get();
        }
        self.end_read(read)
    }
}
