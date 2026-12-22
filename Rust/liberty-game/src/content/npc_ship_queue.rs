use crate::common::ObjectId;
use crate::content::ContentModule;

pub struct NpcShipQueue;

impl NpcShipQueue {
    pub fn next_queue(queue: Option<ObjectId>) -> Option<ObjectId> {
        let module = ContentModule::current();
        for object in module.queued_npc_ships.borrow().keys() {
            if queue.is_none() || object.compare_to(queue.unwrap()) > 0 {
                return Some(*object);
            }
        }
        None
    }
}
