use std::any::Any;
use std::rc::Rc;
use std::sync::atomic::{AtomicBool, Ordering};

use crate::collisions::{CompactLedgeTreeNode, OctreeManager, OctreeNode};
use crate::simulation::{ObjectType, PhysicsEnvironment, RealObject};
use crate::surface_managers::PolygonSurfaceManager;
use crate::utility::FloatPoint;

pub static FOUND_VALID_SPHERE_NODE: AtomicBool = AtomicBool::new(false);

pub struct SphereSolver {
    pub intruding_objects: Vec<Rc<RealObject>>,
    pub center: FloatPoint,
    pub radius: f32,
    pub max_traversal_depth: i32,
}

impl SphereSolver {
    pub fn new() -> SphereSolver {
        SphereSolver {
            intruding_objects: Vec::with_capacity(128),
            center: FloatPoint::default(),
            radius: 0.0,
            max_traversal_depth: 0,
        }
    }

    pub fn aabb_overlaps_aabb(
        first_half_extents: &mut FloatPoint,
        first_center: &mut FloatPoint,
        second_half_extents: &mut FloatPoint,
        second_center: &mut FloatPoint,
    ) -> bool {
        if (first_center.coordinates[0] - second_center.coordinates[0]).abs()
            > (first_half_extents.coordinates[0] + second_half_extents.coordinates[0])
        {
            return false;
        }

        if (first_center.coordinates[1] - second_center.coordinates[1]).abs()
            > (first_half_extents.coordinates[1] + second_half_extents.coordinates[1])
        {
            return false;
        }

        if (first_center.coordinates[2] - second_center.coordinates[2]).abs()
            > (first_half_extents.coordinates[2] + second_half_extents.coordinates[2])
        {
            return false;
        }

        true
    }

    pub fn sphere_overlaps_sphere(
        first_center: &mut FloatPoint,
        first_radius: f32,
        second_center: &FloatPoint,
        second_radius: f32,
    ) -> bool {
        let center_offset = *first_center - *second_center;

        let squared_center_distance = center_offset.squared_length();

        squared_center_distance
            .partial_cmp(&((first_radius + second_radius) * (first_radius + second_radius)))
            != Some(std::cmp::Ordering::Greater)
    }

    pub fn sphere_against_ledge_tree_node(
        node: &Rc<CompactLedgeTreeNode>,
        query_center: &mut FloatPoint,
        query_radius: f32,
        current_depth: i32,
        max_depth: i32,
    ) {
        let node_center = FloatPoint::new(
            node.center.coordinates[0],
            node.center.coordinates[1],
            node.center.coordinates[2],
        );
        let node_radius = node.radius;

        if Self::sphere_overlaps_sphere(query_center, query_radius, &node_center, node_radius) {
            if current_depth < max_depth && !node.is_terminal() {
                Self::sphere_against_ledge_tree_node(
                    &node.left_son(),
                    query_center,
                    query_radius,
                    current_depth + 1,
                    max_depth,
                );
                Self::sphere_against_ledge_tree_node(
                    &node.right_son(),
                    query_center,
                    query_radius,
                    current_depth + 1,
                    max_depth,
                );
            } else {
                FOUND_VALID_SPHERE_NODE.store(true, Ordering::Relaxed);
            }
        }
    }

    pub fn sphere_against_object(
        real_object: &Rc<RealObject>,
        query_center: &mut FloatPoint,
        query_radius: f32,
        max_depth: i32,
    ) -> bool {
        FOUND_VALID_SPHERE_NODE.store(false, Ordering::Relaxed);

        if real_object.object_type.get() == ObjectType::Polygon {
            let surface_manager: &dyn Any = &*real_object.surface_manager;
            let surface = surface_manager
                .downcast_ref::<PolygonSurfaceManager>()
                .expect("Unable to cast object to type 'PolygonSurfaceManager'.")
                .surface
                .clone();
            let root_node = surface.ledge_tree_root.clone();

            Self::sphere_against_ledge_tree_node(
                &root_node,
                query_center,
                query_radius,
                0,
                max_depth,
            );

            return FOUND_VALID_SPHERE_NODE.load(Ordering::Relaxed);
        } else if real_object.object_type.get() == ObjectType::Ball {
            let physical_core = real_object.physical_core.get();
            return Self::sphere_overlaps_sphere(
                query_center,
                query_radius,
                &physical_core.world_from_core_last_psi.get().translation,
                physical_core.upper_limit_radius.get(),
            );
        }

        false
    }

    pub fn check_sphere_against_environment(
        &mut self,
        center: &FloatPoint,
        radius: f32,
        max_traversal_depth: i32,
        environment: &Rc<PhysicsEnvironment>,
    ) {
        self.center.set(center);
        self.radius = radius;
        self.max_traversal_depth = max_traversal_depth;

        let tree_manager = environment.octree_manager.clone();

        let mut sphere_half_extents = FloatPoint::default();
        let mut sphere_box_center = FloatPoint::default();

        sphere_half_extents.set_xyz(self.radius, self.radius, self.radius);
        sphere_box_center.set_xyz(
            self.center.coordinates[0],
            self.center.coordinates[1],
            self.center.coordinates[2],
        );

        let root = tree_manager.root();
        self.recursively_collect_intruding_objects(
            &tree_manager,
            &root,
            &mut sphere_half_extents,
            &mut sphere_box_center,
        );
    }

    fn recursively_collect_intruding_objects(
        &mut self,
        tree_manager: &Rc<OctreeManager>,
        node: &Rc<OctreeNode>,
        query_half_extents: &mut FloatPoint,
        query_box_center: &mut FloatPoint,
    ) {
        let mut node_corner = FloatPoint::default();
        let mut node_half_extents = FloatPoint::default();
        let mut node_center = FloatPoint::default();
        let mut node_size = 0.0f32;

        tree_manager.get_left_upper_front_corner_world_space(
            node,
            &mut node_corner,
            &mut node_size,
        );
        node_half_extents.set_xyz(node_size / 2.0f32, node_size / 2.0f32, node_size / 2.0f32);
        node_center.set_xyz(
            node_corner.coordinates[0] + (node_size / 2.0f32),
            node_corner.coordinates[1] + (node_size / 2.0f32),
            node_corner.coordinates[2] + (node_size / 2.0f32),
        );

        if Self::aabb_overlaps_aabb(
            &mut node_half_extents,
            &mut node_center,
            query_half_extents,
            query_box_center,
        ) {
            let mut element_index = 0;
            while element_index < node.elements.borrow().len() {
                let query_object = node.elements.borrow()[element_index].real_object.get();

                let physical_core = query_object.physical_core.get();
                let object_center = physical_core.world_from_core_last_psi.get().translation;
                let object_radius = physical_core.upper_limit_radius.get();

                if Self::sphere_overlaps_sphere(
                    &mut self.center,
                    self.radius,
                    &object_center,
                    object_radius,
                ) {
                    let mut query_center_object_space = FloatPoint::default();

                    let object_cache = query_object.get_cache_object();
                    object_cache.transform_position_to_object_coords(
                        &self.center,
                        &mut query_center_object_space,
                    );

                    if Self::sphere_against_object(
                        &query_object,
                        &mut query_center_object_space,
                        self.radius,
                        self.max_traversal_depth,
                    ) {
                        self.intruding_objects.push(query_object.clone());
                    }

                    object_cache.remove_reference();
                }
                element_index += 1;
            }

            let mut child_index = 0;
            while child_index < node.children.borrow().len() {
                let child = node.children.borrow()[child_index].clone();
                self.recursively_collect_intruding_objects(
                    tree_manager,
                    &child,
                    query_half_extents,
                    query_box_center,
                );
                child_index += 1;
            }
        }
    }
}

impl Default for SphereSolver {
    fn default() -> SphereSolver {
        SphereSolver::new()
    }
}
