use std::collections::HashMap;
use std::rc::Rc;

use crate::collisions::{CompactLedge, CompactLedgeTreeNode};
use crate::surface_managers::CompactSurface;
use crate::utility::{FloatPoint, FloatTriple};

pub struct CompactSurfaceReader {
    image: Vec<u8>,
    node_ledges: Vec<(Rc<CompactLedgeTreeNode>, i32)>,
    nodes: HashMap<i32, Rc<CompactLedgeTreeNode>>,
    ledges: HashMap<i32, Rc<CompactLedge>>,
}

impl CompactSurfaceReader {
    const NODE_SIZE: i32 = 28;
    const LEDGE_SIZE: i32 = 16;
    const TRIANGLE_SIZE: i32 = 16;
    const EDGE_SIZE: i32 = 4;
    const POINT_SIZE: i32 = 16;

    fn new(image: Vec<u8>) -> CompactSurfaceReader {
        CompactSurfaceReader {
            image,
            node_ledges: Vec::new(),
            nodes: HashMap::new(),
            ledges: HashMap::new(),
        }
    }

    pub fn read(image: &[u8]) -> Rc<CompactSurface> {
        CompactSurfaceReader::new(image.to_vec()).read_surface()
    }

    fn bytes<const N: usize>(&self, offset: i32) -> [u8; N] {
        let start = offset as usize;
        self.image[start..start + N].try_into().unwrap()
    }

    fn read_int(&self, offset: i32) -> i32 {
        i32::from_le_bytes(self.bytes(offset))
    }

    fn read_uint(&self, offset: i32) -> u32 {
        u32::from_le_bytes(self.bytes(offset))
    }

    fn read_float(&self, offset: i32) -> f32 {
        f32::from_le_bytes(self.bytes(offset))
    }

    fn read_point3(&self, offset: i32) -> FloatTriple {
        let mut point = FloatTriple::default();
        point.coordinates[0] = self.read_float(offset);
        point.coordinates[1] = self.read_float(offset + 4);
        point.coordinates[2] = self.read_float(offset + 8);
        point
    }

    fn read_surface(mut self) -> Rc<CompactSurface> {
        let root_offset = self.read_int(32);
        let mut surface = CompactSurface::new(self.read_node(root_offset));
        surface.mass_center = self.read_point3(0);
        surface.rotation_inertia = self.read_point3(12);
        surface.upper_limit_radius = self.read_float(24);
        surface.max_factor_surface_deviation = self.read_uint(28) & 0xff;

        let (points, first_point_offset) = self.read_points();
        let node_ledges = self.node_ledges.clone();
        for (node, ledge_offset) in node_ledges {
            node.set_compact_hull(Some(self.read_ledge(
                ledge_offset,
                &points,
                first_point_offset,
            )));
        }
        Rc::new(surface)
    }

    fn read_node(&mut self, offset: i32) -> Rc<CompactLedgeTreeNode> {
        if self.nodes.contains_key(&offset) {
            panic!("An item with the same key has already been added. Key: {offset}");
        }
        let offset_right_node = self.read_int(offset);
        let offset_compact_ledge = self.read_int(offset + 4);
        let center = self.read_point3(offset + 8);
        let radius = self.read_float(offset + 20);
        let mut box_sizes = [0u8; 3];
        for direction in 0..CompactLedge::BOUNDING_BOX_DIRECTION_COUNT {
            box_sizes[direction as usize] = self.image[(offset + 24 + direction) as usize];
        }
        let node = CompactLedgeTreeNode::new(center, radius, box_sizes);
        self.nodes.insert(offset, node.clone());
        if offset_compact_ledge != 0 {
            self.node_ledges
                .push((node.clone(), offset.wrapping_add(offset_compact_ledge)));
        }
        if offset_right_node != 0 {
            let left_son = self.read_node(offset + Self::NODE_SIZE);
            let right_son = self.read_node(offset.wrapping_add(offset_right_node));
            node.set_sons(left_son, Some(right_son));
        }
        node
    }

    fn read_points(&self) -> (Rc<[FloatPoint]>, i32) {
        let mut start = i32::MAX;
        let mut end = i32::MIN;
        for &(_, ledge_offset) in &self.node_ledges {
            let point_count = self.count_points(ledge_offset);
            if point_count == 0 {
                continue;
            }
            let ledge_points_offset = ledge_offset.wrapping_add(self.read_int(ledge_offset));
            start = start.min(ledge_points_offset);
            end = end
                .max(ledge_points_offset.wrapping_add(point_count.wrapping_mul(Self::POINT_SIZE)));
        }
        let first_point_offset = start;
        if start > end {
            return (Rc::from(Vec::new()), first_point_offset);
        }

        let mut points =
            vec![FloatPoint::default(); (end.wrapping_sub(start) / Self::POINT_SIZE) as usize];
        for &(_, ledge_offset) in &self.node_ledges {
            let point_count = self.count_points(ledge_offset);
            let ledge_points_offset = ledge_offset.wrapping_add(self.read_int(ledge_offset));
            if point_count != 0 && ledge_points_offset.wrapping_sub(start) % Self::POINT_SIZE != 0 {
                panic!("compact surface: misaligned ledge points");
            }
            for point_index in 0..point_count {
                let offset = ledge_points_offset.wrapping_add(point_index * Self::POINT_SIZE);
                let point = &mut points[(offset.wrapping_sub(start) / Self::POINT_SIZE) as usize];
                point.coordinates[0] = self.read_float(offset);
                point.coordinates[1] = self.read_float(offset + 4);
                point.coordinates[2] = self.read_float(offset + 8);
                point.hesse_value = self.read_float(offset + 12);
            }
        }
        (Rc::from(points), first_point_offset)
    }

    fn count_points(&self, ledge_offset: i32) -> i32 {
        let triangle_count = self.read_triangle_count(ledge_offset);
        let mut point_count = 0;
        for triangle_index in 0..triangle_count {
            for edge_index in 0..3 {
                let edge_bits =
                    self.read_uint(Self::edge_offset(ledge_offset, triangle_index, edge_index));
                point_count = point_count.max((edge_bits & 0xffff) as i32 + 1);
            }
        }
        point_count
    }

    fn read_triangle_count(&self, ledge_offset: i32) -> i32 {
        i16::from_le_bytes(self.bytes(ledge_offset + 12)) as i32
    }

    fn edge_offset(ledge_offset: i32, triangle: i32, edge: i32) -> i32 {
        ledge_offset
            + Self::LEDGE_SIZE
            + triangle * Self::TRIANGLE_SIZE
            + (edge + 1) * Self::EDGE_SIZE
    }

    fn read_ledge(
        &mut self,
        offset: i32,
        points: &Rc<[FloatPoint]>,
        first_point_offset: i32,
    ) -> Rc<CompactLedge> {
        if let Some(known_ledge) = self.ledges.get(&offset) {
            return known_ledge.clone();
        }

        let triangle_count = self.read_triangle_count(offset);
        let first_point_index = if triangle_count == 0 {
            0
        } else {
            offset
                .wrapping_add(self.read_int(offset))
                .wrapping_sub(first_point_offset)
                / Self::POINT_SIZE
        };
        let ledge = CompactLedge::new(triangle_count, points.clone(), first_point_index);
        self.ledges.insert(offset, ledge.clone());

        let client_data = self.read_int(offset + 4);
        ledge
            .has_children
            .set((self.read_uint(offset + 8) & 0x3) != 0);
        if ledge.has_children.get() {
            let node_offset = offset.wrapping_add(client_data);
            let node = self.nodes.get(&node_offset).unwrap_or_else(|| {
                panic!("The given key '{node_offset}' was not present in the dictionary.")
            });
            ledge.set_ledge_tree_node(node, client_data);
        } else {
            ledge.set_client_data(client_data);
        }

        for triangle_index in 0..triangle_count {
            let triangle = ledge.get_triangle(triangle_index);
            let triangle_bits =
                self.read_uint(offset + Self::LEDGE_SIZE + triangle_index * Self::TRIANGLE_SIZE);
            if (triangle_bits & 0xfff) as i32 != triangle_index {
                panic!("compact surface: a triangle's index is not its position");
            }
            triangle.set_pierce_index(((triangle_bits >> 12) & 0xfff) as i32);
            triangle.set_material_index(((triangle_bits >> 24) & 0x7f) as i32);
            triangle.set_is_virtual((triangle_bits >> 31) != 0);
            for edge_index in 0..3 {
                let edge = triangle.get_edge(edge_index);
                let edge_bits =
                    self.read_uint(Self::edge_offset(offset, triangle_index, edge_index));
                edge.set_start_point_index((edge_bits & 0xffff) as i32);
                edge.set_is_virtual((edge_bits >> 31) != 0);

                let edge_slot =
                    triangle_index * 4 + 1 + edge_index + (((edge_bits << 1) as i32) >> 17);
                let opposite_triangle = edge_slot >> 2;
                let opposite_edge = (edge_slot & 3) - 1;
                if edge_slot >= 0 && opposite_edge >= 0 && opposite_triangle < triangle_count {
                    edge.set_opposite(
                        &ledge
                            .get_triangle(opposite_triangle)
                            .get_edge(opposite_edge),
                    );
                }
            }
        }
        ledge
    }
}
