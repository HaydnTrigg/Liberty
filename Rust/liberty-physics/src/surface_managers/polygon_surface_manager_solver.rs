use std::rc::Rc;

use crate::collisions::{CompactLedge, CompactLedgeSolver, CompactLedgeTreeNode};
use crate::utility::FloatPoint;

#[derive(Clone, Copy, Debug, Default)]
pub struct PolygonSurfaceManagerSolver;

impl PolygonSurfaceManagerSolver {
    pub fn traverse_cluster(
        &mut self,
        node: &Rc<CompactLedgeTreeNode>,
        visitor_position_object_space: &FloatPoint,
        radius: f32,
        resulting_ledges: &mut Vec<Rc<CompactLedge>>,
    ) {
        const BOX_STEP_SIZE: f32 = CompactLedge::BOUNDING_BOX_STEP_SIZE;

        let mut center_offset = FloatPoint::default();
        let mut center = FloatPoint::default();
        center.set_slice(&node.center.coordinates);

        center_offset.subtract(&center, visitor_position_object_space);
        let check_distance = radius + node.radius;

        if center_offset.squared_length() > check_distance * check_distance {
            return;
        }

        let box_scale = BOX_STEP_SIZE * node.radius;

        if center_offset.coordinates[0].abs() >= (node.box_sizes[0] as f32 * box_scale + radius) {
            return;
        }
        if center_offset.coordinates[1].abs() >= (node.box_sizes[1] as f32 * box_scale + radius) {
            return;
        }
        if center_offset.coordinates[2].abs() >= (node.box_sizes[2] as f32 * box_scale + radius) {
            return;
        }

        if let Some(hull) = node.compact_hull() {
            resulting_ledges.push(hull);
            return;
        }

        if node.is_terminal() {
            let ledge = node.compact_ledge();
            if ledge.triangle_count() == 2 {
                let triangle = ledge.first_triangle();
                let squared_distance = CompactLedgeSolver::calculate_point_face_squared_distance(
                    &ledge,
                    &triangle,
                    visitor_position_object_space,
                );
                if squared_distance > radius * radius {
                    return;
                }
            }
            resulting_ledges.push(ledge);
            return;
        }
        self.traverse_cluster(
            &node.left_son(),
            visitor_position_object_space,
            radius,
            resulting_ledges,
        );
        self.traverse_cluster(
            &node.right_son(),
            visitor_position_object_space,
            radius,
            resulting_ledges,
        );
    }
}
