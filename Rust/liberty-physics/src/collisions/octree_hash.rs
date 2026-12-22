use std::rc::Rc;

use crate::collisions::OctreeNode;
use crate::utility::ValueHash;

pub struct OctreeHash {
    pub base: ValueHash<Rc<OctreeNode>>,
}

impl OctreeHash {
    pub fn add_node(&mut self, node: &Rc<OctreeNode>) {
        let hash_index = self.node_to_index(node);
        self.base.add_with_hash_index(node.clone(), hash_index);
    }

    pub fn remove_node(&mut self, node: &Rc<OctreeNode>) -> Rc<OctreeNode> {
        let hash_index = self.node_to_index(node) as u32;
        self.base.remove_with_hash_index(node, hash_index)
    }

    pub fn find_node(&mut self, node: &Rc<OctreeNode>) -> Option<Rc<OctreeNode>> {
        let hash_index = self.node_to_index(node) as u32;
        self.base.find_element(node, hash_index)
    }

    pub fn new(create_size: i32) -> OctreeHash {
        OctreeHash {
            base: ValueHash::new(create_size, OctreeHash::are_equal),
        }
    }

    pub fn node_to_index(&self, node: &Rc<OctreeNode>) -> i32 {
        let data = node.data.get();
        ValueHash::<()>::hash_index(&[data.x, data.y, data.z, data.raster_level, data.size_level])
    }

    pub fn are_equal(first_element: &Rc<OctreeNode>, second_element: &Rc<OctreeNode>) -> bool {
        let first_data = first_element.data.get();
        let second_data = second_element.data.get();

        if first_data.raster_level != second_data.raster_level {
            return false;
        }

        if first_data.x != second_data.x {
            return false;
        }
        if first_data.y != second_data.y {
            return false;
        }
        if first_data.z != second_data.z {
            return false;
        }

        true
    }
}
