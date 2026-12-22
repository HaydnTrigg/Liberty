use std::cell::RefCell;
use std::rc::{Rc, Weak};

use liberty_platform::{FloatConversion, Log};

use crate::collisions::{OctreeElement, OctreeHash, OctreeNode, OctreeNodeData};
use crate::utility::{FloatMath, FloatPoint, ListExtensions, OptLink};

pub struct OctreeManager {
    this: Weak<OctreeManager>,
    pub powers_of_two: [f32; 81],
    pub search_node: Rc<OctreeNode>,
    pub collision_partners: RefCell<Option<Vec<Rc<OctreeElement>>>>,
    pub hash_table: RefCell<OctreeHash>,
    pub root: OptLink<OctreeNode>,
}

impl OctreeManager {
    const MAX_EXPONENT: i32 = 40;

    pub fn rc(&self) -> Rc<OctreeManager> {
        self.this.upgrade().unwrap()
    }

    pub fn root(&self) -> Rc<OctreeNode> {
        self.root.require("The octree is empty.")
    }

    pub fn power2(&self, exponent: i32) -> f32 {
        self.powers_of_two[(exponent + Self::MAX_EXPONENT) as usize]
    }

    pub fn floor_to_int(value: f32) -> i32 {
        FloatConversion::float_to_int(value.floor())
    }

    pub fn ceil_to_int(value: f32) -> i32 {
        FloatConversion::float_to_int(value.ceil())
    }

    pub fn new() -> Rc<OctreeManager> {
        let mut powers_of_two = [0.0f32; (2 * Self::MAX_EXPONENT + 1) as usize];

        let mut power = 1.0f32;
        let mut inverse_power = 1.0f32;

        for exponent in 0..=Self::MAX_EXPONENT {
            powers_of_two[(Self::MAX_EXPONENT + exponent) as usize] = power;
            powers_of_two[(Self::MAX_EXPONENT - exponent) as usize] = inverse_power;
            power *= 2.0f32;
            inverse_power *= 0.5f32;
        }

        Rc::new_cyclic(|this| OctreeManager {
            this: this.clone(),
            powers_of_two,
            search_node: OctreeNode::new(),
            collision_partners: RefCell::new(None),
            hash_table: RefCell::new(OctreeHash::new(256)),
            root: OptLink::none(),
        })
    }

    pub fn log_base2(&self, value: f32) -> i32 {
        FloatMath::get_exponent(value)
    }

    pub fn box_contains_box(
        &self,
        master_data: &OctreeNodeData,
        sub_node: &Rc<OctreeNode>,
        raster_level_difference: i32,
    ) -> bool {
        let master_x_in_sub_raster = master_data.x.wrapping_shl(raster_level_difference as u32);
        let master_y_in_sub_raster = master_data.y.wrapping_shl(raster_level_difference as u32);
        let master_z_in_sub_raster = master_data.z.wrapping_shl(raster_level_difference as u32);
        let offset = 2i32
            .wrapping_shl(raster_level_difference as u32)
            .wrapping_sub(2);
        let sub_data = sub_node.data.get();

        if sub_data.x < master_x_in_sub_raster {
            return false;
        }
        if sub_data.y < master_y_in_sub_raster {
            return false;
        }
        if sub_data.z < master_z_in_sub_raster {
            return false;
        }

        if sub_data.x > master_x_in_sub_raster.wrapping_add(offset) {
            return false;
        }
        if sub_data.y > master_y_in_sub_raster.wrapping_add(offset) {
            return false;
        }
        if sub_data.z > master_z_in_sub_raster.wrapping_add(offset) {
            return false;
        }

        true
    }

    pub fn calculate_optimal_box(
        &self,
        element: &Rc<OctreeElement>,
        min_radius: f32,
        max_radius: f32,
    ) -> f32 {
        let raster_size = 2.0f32 * min_radius;
        let mut size_level = self.log_base2(raster_size) + 1;
        let mut node_raster_level: i32;

        if size_level < -Self::MAX_EXPONENT {
            size_level = -Self::MAX_EXPONENT;
        }

        let mut x_min: i32;
        let mut x_max: i32;
        let mut y_min: i32;
        let mut y_max: i32;
        let mut z_min: i32;
        let mut z_max: i32;

        let center = element.center.get();

        loop {
            node_raster_level = size_level - 1;
            let inverse_raster_distance = self.power2(-node_raster_level);
            x_min =
                Self::floor_to_int((center.coordinates[0] - min_radius) * inverse_raster_distance);
            x_max =
                Self::ceil_to_int((center.coordinates[0] + min_radius) * inverse_raster_distance);

            if x_max > x_min.wrapping_add(2) {
                size_level += 1;
                continue;
            }

            y_min =
                Self::floor_to_int((center.coordinates[1] - min_radius) * inverse_raster_distance);
            y_max =
                Self::ceil_to_int((center.coordinates[1] + min_radius) * inverse_raster_distance);

            if y_max > y_min.wrapping_add(2) {
                size_level += 1;
                continue;
            }

            z_min =
                Self::floor_to_int((center.coordinates[2] - min_radius) * inverse_raster_distance);
            z_max =
                Self::ceil_to_int((center.coordinates[2] + min_radius) * inverse_raster_distance);

            if z_max > z_min.wrapping_add(2) {
                size_level += 1;
                continue;
            }

            break;
        }

        let mut search_data = self.search_node.data.get();
        search_data.x = x_min;
        search_data.y = y_min;
        search_data.z = z_min;
        search_data.raster_level = node_raster_level;
        search_data.size_level = size_level;
        self.search_node.data.set(search_data);

        if min_radius >= max_radius {
            return min_radius;
        }

        size_level += 1;
        node_raster_level = size_level - 1;
        let inverse_upper_raster_distance = self.power2(-node_raster_level);

        x_min = Self::floor_to_int(
            (center.coordinates[0] - max_radius) * inverse_upper_raster_distance,
        );
        x_max =
            Self::ceil_to_int((center.coordinates[0] + max_radius) * inverse_upper_raster_distance);

        if x_max > x_min.wrapping_add(2) {
            return min_radius;
        }

        y_min = Self::floor_to_int(
            (center.coordinates[1] - max_radius) * inverse_upper_raster_distance,
        );
        y_max =
            Self::ceil_to_int((center.coordinates[1] + max_radius) * inverse_upper_raster_distance);

        if y_max > y_min.wrapping_add(2) {
            return min_radius;
        }

        z_min = Self::floor_to_int(
            (center.coordinates[2] - max_radius) * inverse_upper_raster_distance,
        );
        z_max =
            Self::ceil_to_int((center.coordinates[2] + max_radius) * inverse_upper_raster_distance);

        if z_max > z_min.wrapping_add(2) {
            return min_radius;
        }

        let mut search_data = self.search_node.data.get();
        search_data.x = x_min;
        search_data.y = y_min;
        search_data.z = z_min;
        search_data.raster_level = node_raster_level;
        search_data.size_level = size_level;
        self.search_node.data.set(search_data);

        max_radius
    }

    pub fn box_overlaps_with_box(
        &self,
        large_node: &Rc<OctreeNode>,
        small_node: &Rc<OctreeNode>,
        raster_level_difference: i32,
    ) -> bool {
        let large_data = large_node.data.get();
        let small_data = small_node.data.get();
        let shift = raster_level_difference as u32;

        if small_data.x.wrapping_add(2) <= large_data.x.wrapping_shl(shift) {
            return false;
        }
        if small_data.y.wrapping_add(2) <= large_data.y.wrapping_shl(shift) {
            return false;
        }
        if small_data.z.wrapping_add(2) <= large_data.z.wrapping_shl(shift) {
            return false;
        }

        if small_data.x >= large_data.x.wrapping_add(2).wrapping_shl(shift) {
            return false;
        }
        if small_data.y >= large_data.y.wrapping_add(2).wrapping_shl(shift) {
            return false;
        }
        if small_data.z >= large_data.z.wrapping_add(2).wrapping_shl(shift) {
            return false;
        }

        true
    }

    pub fn find_smallest_box(
        &self,
        master_node: &Rc<OctreeNode>,
        sub_node: &Rc<OctreeNode>,
    ) -> Rc<OctreeNode> {
        let raster_level_difference =
            (master_node.data.get().raster_level - 1) - sub_node.data.get().raster_level;
        let mut child_index = 0;
        while child_index < master_node.children.borrow().len() {
            let child = master_node.children.borrow()[child_index].clone();
            if self.box_contains_box(&child.data.get(), sub_node, raster_level_difference) {
                return self.find_smallest_box(&child, sub_node);
            }
            child_index += 1;
        }

        master_node.clone()
    }

    pub fn connect_boxes(&self, node: &Rc<OctreeNode>, new_node: &Rc<OctreeNode>) {
        let node_data = node.data.get();
        let new_data = new_node.data.get();
        let raster_level_difference = node_data.size_level - new_data.size_level;

        if raster_level_difference == 1 {
            new_node.parent.set(Some(node.clone()));
            node.children.borrow_mut().push(new_node.clone());
            let child_count = node.children.borrow().len();
            if child_count > 27 {
                Log::error(&format!(
                    "*** ERROR *** Excessive amount of children: {child_count}"
                ));
            }

            return;
        }

        let new_sub_node = OctreeNode::new();
        let mut sub_data = new_sub_node.data.get();
        let shift = raster_level_difference as u32;
        let lower_shift = (raster_level_difference - 1) as u32;

        if new_data.x >= (node_data.x + 1).wrapping_shl(shift) {
            sub_data.x = (node_data.x + 1) * 2;
        } else if new_data.x >= ((node_data.x << 1) + 1).wrapping_shl(lower_shift) {
            sub_data.x = (node_data.x * 2) + 1;
        } else {
            sub_data.x = node_data.x * 2;
        }

        if new_data.y >= (node_data.y + 1).wrapping_shl(shift) {
            sub_data.y = (node_data.y + 1) * 2;
        } else if new_data.y >= ((node_data.y << 1) + 1).wrapping_shl(lower_shift) {
            sub_data.y = (node_data.y * 2) + 1;
        } else {
            sub_data.y = node_data.y * 2;
        }

        if new_data.z >= (node_data.z + 1).wrapping_shl(shift) {
            sub_data.z = (node_data.z + 1) * 2;
        } else if new_data.z >= ((node_data.z << 1) + 1).wrapping_shl(lower_shift) {
            sub_data.z = (node_data.z * 2) + 1;
        } else {
            sub_data.z = node_data.z * 2;
        }

        sub_data.raster_level = node_data.raster_level - 1;
        sub_data.size_level = node_data.size_level - 1;
        new_sub_node.data.set(sub_data);
        new_sub_node.parent.set(Some(node.clone()));

        node.children.borrow_mut().push(new_sub_node.clone());
        self.hash_table.borrow_mut().add_node(&new_sub_node);

        let child_count = node.children.borrow().len();
        if child_count > 27 {
            Log::error(&format!(
                "*** ERROR *** Excessive amount of children: {child_count}"
            ));
        }

        self.connect_boxes(&new_sub_node, new_node);
    }

    pub fn expand_tree(&self, new_node: &Rc<OctreeNode>) {
        debug_assert!(self.root.is_some());
        let root = self.root();
        let root_size_level = root.data.get().size_level;
        if root_size_level > Self::MAX_EXPONENT {
            Log::error(&format!(
                "*** ERROR *** Excessive sizelevel ({root_size_level}) for element"
            ));
        }

        let old_root = root;

        let new_root = OctreeNode::new();

        let old_data = old_root.data.get();
        let new_data = new_node.data.get();
        let mut root_data = new_root.data.get();

        let remainder_x = old_data.x % 2;
        let remainder_y = old_data.y % 2;
        let remainder_z = old_data.z % 2;
        root_data.x = old_data.x / 2;
        root_data.y = old_data.y / 2;
        root_data.z = old_data.z / 2;
        root_data.raster_level = old_data.raster_level + 1;
        root_data.size_level = old_data.size_level + 1;

        let root_raster_distance = self.power2(root_data.raster_level);
        let new_node_raster_distance = self.power2(new_data.raster_level);

        if remainder_x == -1
            || (remainder_x == 0
                && (new_data.x as f32 * new_node_raster_distance)
                    < (root_raster_distance * root_data.x as f32))
        {
            root_data.x -= 1;
        }
        if remainder_y == -1
            || (remainder_y == 0
                && (new_data.y as f32 * new_node_raster_distance)
                    < (root_raster_distance * root_data.y as f32))
        {
            root_data.y -= 1;
        }
        if remainder_z == -1
            || (remainder_z == 0
                && (new_data.z as f32 * new_node_raster_distance)
                    < (root_raster_distance * root_data.z as f32))
        {
            root_data.z -= 1;
        }
        new_root.data.set(root_data);

        new_root.children.borrow_mut().push(old_root.clone());
        old_root.parent.set(Some(new_root.clone()));
        self.hash_table.borrow_mut().add_node(&new_root);

        self.root.set(Some(new_root));
    }

    pub fn collect_sub_box_collision_partners(
        &self,
        element: &Rc<OctreeElement>,
        node: &Rc<OctreeNode>,
    ) {
        let mut element_index = node.elements.borrow().len() as i32 - 1;
        while element_index >= 0 {
            let other_element = node.elements.borrow()[element_index as usize].clone();
            element_index -= 1;
            let squared_distance = other_element
                .center
                .get()
                .squared_distance_to(&element.center.get());

            let minimal_distance = element.radius.get() + other_element.radius.get();
            if squared_distance > minimal_distance * minimal_distance {
                continue;
            }
            debug_assert!(self.collision_partners.borrow().is_some());
            self.collision_partners
                .borrow_mut()
                .as_mut()
                .unwrap()
                .push(other_element);
        }
        let mut child_index = node.children.borrow().len() as i32 - 1;
        while child_index >= 0 {
            let child = node.children.borrow()[child_index as usize].clone();
            self.collect_sub_box_collision_partners(element, &child);
            child_index -= 1;
        }
    }

    pub fn collect_collision_partners(
        &self,
        element: &Rc<OctreeElement>,
        master_node: &Rc<OctreeNode>,
        new_node: &Rc<OctreeNode>,
    ) {
        let mut element_index = master_node.elements.borrow().len() as i32 - 1;
        while element_index >= 0 {
            let other_element = master_node.elements.borrow()[element_index as usize].clone();
            element_index -= 1;
            let squared_distance = other_element
                .center
                .get()
                .squared_distance_to(&element.center.get());

            let minimal_distance = element.radius.get() + other_element.radius.get();
            if squared_distance > minimal_distance * minimal_distance {
                continue;
            }
            debug_assert!(self.collision_partners.borrow().is_some());
            self.collision_partners
                .borrow_mut()
                .as_mut()
                .unwrap()
                .push(other_element);
        }
        let master_data = master_node.data.get();
        let new_data = new_node.data.get();
        if (master_data.size_level - 1) > new_data.size_level {
            let raster_level_difference = (master_data.raster_level - 1) - new_data.raster_level;
            let mut child_index = 0;
            while child_index < master_node.children.borrow().len() {
                let child = master_node.children.borrow()[child_index].clone();
                if Rc::ptr_eq(&child, new_node) {
                    self.collect_sub_box_collision_partners(element, &child);
                } else if self.box_overlaps_with_box(&child, new_node, raster_level_difference) {
                    self.collect_collision_partners(element, &child, new_node);
                }
                child_index += 1;
            }
        } else {
            let raster_level_difference = new_data.raster_level - (master_data.raster_level - 1);
            let mut child_index = 0;
            while child_index < master_node.children.borrow().len() {
                let child = master_node.children.borrow()[child_index].clone();
                if Rc::ptr_eq(&child, new_node) {
                    self.collect_sub_box_collision_partners(element, &child);
                } else if self.box_overlaps_with_box(new_node, &child, raster_level_difference) {
                    self.collect_collision_partners(element, &child, new_node);
                }
                child_index += 1;
            }
        }
    }

    pub fn insert_octree_element(
        &self,
        element: Option<&Rc<OctreeElement>>,
        min_radius: f32,
        max_radius: f32,
        colliding_balls: &mut Vec<Rc<OctreeElement>>,
    ) -> f32 {
        let Some(element) = element else {
            return 0.0f32;
        };

        let used_radius: f32 = self.calculate_optimal_box(element, min_radius, max_radius);
        element.radius.set(used_radius);

        let found_node = self.hash_table.borrow_mut().find_node(&self.search_node);

        let new_node = if let Some(found_node) = found_node {
            found_node.elements.borrow_mut().push(element.clone());
            element.node.set(Some(found_node.clone()));
            found_node
        } else {
            let new_node = OctreeNode::new();
            let search_data = self.search_node.data.get();
            let mut new_data = new_node.data.get();
            new_data.x = search_data.x;
            new_data.y = search_data.y;
            new_data.z = search_data.z;
            new_data.raster_level = search_data.raster_level;
            new_data.size_level = search_data.size_level;
            new_node.data.set(new_data);

            new_node.elements.borrow_mut().push(element.clone());
            element.node.set(Some(new_node.clone()));

            if self.root.is_none() {
                self.root.set(Some(new_node.clone()));
                self.hash_table.borrow_mut().add_node(&new_node);
                return used_radius;
            }

            loop {
                let root_data = self.root().data.get();
                let new_data = new_node.data.get();
                if root_data.raster_level >= new_data.raster_level {
                    if !self.box_contains_box(
                        &root_data,
                        &new_node,
                        root_data.raster_level - new_data.raster_level,
                    ) {
                        self.expand_tree(&new_node);
                        continue;
                    }
                } else {
                    self.expand_tree(&new_node);
                    continue;
                }
                break;
            }

            let root = self.root();
            if root.data.get().raster_level == new_node.data.get().raster_level {
                root.elements.borrow_mut().push(element.clone());
                element.node.set(Some(root.clone()));

                new_node.delete();
                root
            } else {
                self.hash_table.borrow_mut().add_node(&new_node);

                let smallest_node = self.find_smallest_box(&root, &new_node);

                self.connect_boxes(&smallest_node, &new_node);
                new_node
            }
        };

        *self.collision_partners.borrow_mut() = Some(std::mem::take(colliding_balls));
        debug_assert!(self.root.is_some());
        let root = self.root();
        self.collect_collision_partners(element, &root, &new_node);
        *colliding_balls = self.collision_partners.borrow_mut().take().unwrap();

        used_radius
    }

    pub fn cleanup_node(&self, node: &Rc<OctreeNode>) -> Option<Rc<OctreeNode>> {
        if !node.elements.borrow().is_empty() {
            return None;
        }
        if !node.children.borrow().is_empty() {
            return None;
        }

        if node.parent.is_none() {
            self.root.set(None);
        }

        self.hash_table.borrow_mut().remove_node(node);

        let parent = node.parent.get();
        node.delete();

        parent
    }

    pub fn remove_octree_element(&self, element: &Rc<OctreeElement>) {
        let Some(mut node) = element.node.get() else {
            return;
        };

        element.node.set(None);
        node.elements.borrow_mut().remove_last(element);

        while let Some(parent) = self.cleanup_node(&node) {
            node = parent;
        }
    }

    pub fn get_left_upper_front_corner_world_space(
        &self,
        node: &Rc<OctreeNode>,
        corner: &mut FloatPoint,
        cube_size: &mut f32,
    ) {
        let data = node.data.get();
        corner.coordinates[0] = self.power2(data.raster_level) * data.x as f32;
        corner.coordinates[1] = self.power2(data.raster_level) * data.y as f32;
        corner.coordinates[2] = self.power2(data.raster_level) * data.z as f32;
        *cube_size = self.power2(data.size_level);
    }
}
