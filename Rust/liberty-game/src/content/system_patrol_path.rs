use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ObjectTypeSet;
use crate::content::PatrolPathObject;
use crate::content::SystemPathLabel;
use crate::content::VectorSet;
use crate::content::space::SpawnPlaces;
use crate::content::systems::SystemInfo;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Vector;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub struct SystemPatrolPath {
    pub this: Weak<Self>,
    pub objects: Rc<VectorSet<Rc<PatrolPathObject>>>,
    pub points: Vec<Vector>,
    pub zones: BTreeMap<u32, Vec<u32>>,
    pub r#loop: bool,
    pub is_trade_route: bool,
}

impl SystemPatrolPath {
    const PATH_LOOP_RANGE_SQUARED: f32 = 25000000.0;
    pub fn new(
        labels: &[Rc<SystemPathLabel>],
        first: i32,
        last: i32,
        system: &Rc<SystemInfo>,
    ) -> Rc<Self> {
        let is_trade_route = labels[first as usize].is_trade_route.get();
        let mut points: Vec<Vector> = Vec::new();
        let mut zones: BTreeMap<u32, Vec<u32>> = BTreeMap::new();
        let mut r#loop = false;
        let mut count = 0;
        let mut label_index = first;
        while label_index != last {
            count += labels[label_index as usize].indices.base.borrow().len() as i32;
            label_index += 1;
        }
        let mut path_zones: Vec<Rc<SystemPathLabel>> = Vec::new();
        for path_index in 1..=count {
            let mut label_index = first;
            while label_index != last
                && !labels[label_index as usize]
                    .indices
                    .base
                    .borrow()
                    .contains(&(path_index as u32))
            {
                label_index += 1;
            }
            if label_index == last {
                continue;
            }
            let label = &labels[label_index as usize];
            let system_zone = system.require_zone(label.zone.get());
            let mut start = label.axis_ends.start.get();
            let mut end = label.axis_ends.end.get();
            system_zone.get_ends(&mut start, &mut end);
            label.axis_ends.start.set(start);
            label.axis_ends.end.set(end);
            path_zones.push(label.clone());
        }
        if !path_zones.is_empty() {
            if path_zones.len() > 1 {
                let first_zone = &path_zones[0];
                let second_zone = &path_zones[1];
                let start = first_zone.axis_ends.start.get();
                let end = first_zone.axis_ends.end.get();

                let mut nearest = Vector::default();
                let start_distance = SpawnPlaces::get_segment_distance(
                    start,
                    second_zone.axis_ends.start.get(),
                    second_zone.axis_ends.end.get(),
                    &mut nearest,
                );
                let end_distance = SpawnPlaces::get_segment_distance(
                    end,
                    second_zone.axis_ends.start.get(),
                    second_zone.axis_ends.end.get(),
                    &mut nearest,
                );
                let inner_end = if start_distance < end_distance {
                    start
                } else {
                    end
                };
                let current = if !inner_end.equal(start, 1.0) {
                    points.push(start);
                    end
                } else {
                    points.push(end);
                    start
                };
                let mut current = current;
                for zone in path_zones.iter().skip(1) {
                    let middle;
                    if (current - zone.axis_ends.start.get()).magnitude_squared()
                        < (current - zone.axis_ends.end.get()).magnitude_squared()
                    {
                        middle = (current + zone.axis_ends.start.get()) / 2.0;
                        current = zone.axis_ends.end.get();
                    } else {
                        middle = (current + zone.axis_ends.end.get()) / 2.0;
                        current = zone.axis_ends.start.get();
                    }
                    points.push(middle);
                }
                if (points[0] - current).magnitude_squared() < Self::PATH_LOOP_RANGE_SQUARED {
                    r#loop = true;
                    let middle = (current + points[0]) * 0.5;
                    points.push(middle);
                    points[0] = middle;
                } else {
                    r#loop = false;
                    points.push(current);
                }
            } else {
                r#loop = false;
                let only_zone = &path_zones[0];
                points.push(only_zone.axis_ends.start.get());
                points.push(only_zone.axis_ends.end.get());
            }
            for (index, label) in path_zones.iter().enumerate() {
                zones
                    .entry(label.zone.get())
                    .or_default()
                    .push(index as u32);
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            objects: VectorSet::new(),
            points,
            zones,
            r#loop,
            is_trade_route,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_object(&self, object: ObjectId, position: Vector) {
        for point_index in 0..self.points.len() {
            if (self.points[point_index] - position).magnitude_squared()
                < PatrolPathObject::PATH_OBJECT_RANGE_SQUARED
            {
                let entry = PatrolPathObject::new(object);
                let found = self
                    .objects
                    .base
                    .borrow()
                    .iter()
                    .position(|candidate| candidate.object == entry.object);
                if let Some(index) = found {
                    self.objects.base.borrow()[index]
                        .points
                        .borrow_mut()
                        .push(point_index as i32);
                } else {
                    entry.points.borrow_mut().push(point_index as i32);
                    self.objects.base.borrow_mut().push(entry);
                }
            }
        }
    }
    pub fn collect(
        &self,
        targets: &Rc<VectorSet<Rc<PatrolPathObject>>>,
        first_point: i32,
        last_point: i32,
        types: ObjectTypeSet,
    ) {
        targets.base.borrow_mut().clear();
        let first_point = if first_point == -1 { 0 } else { first_point };
        let last_point = if last_point == -1 {
            self.points.len() as i32 - 1
        } else {
            last_point
        };
        let objects = self.objects.base.borrow().clone();
        for entry in objects {
            let mut object_type = ObjectType::None;
            SpaceObjects::get_type(entry.object, &mut object_type);
            if !types.contains(object_type) {
                continue;
            }
            let entry_points = entry.points.borrow().clone();
            for point in entry_points {
                let inside = if first_point <= last_point {
                    first_point <= point && point <= last_point
                } else {
                    first_point <= point || point <= last_point
                };
                if inside {
                    let mut list = targets.base.borrow_mut();
                    if !list.iter().any(|target| target.object == entry.object) {
                        list.push(entry.clone());
                    }
                    break;
                }
            }
        }
    }
    pub fn get_object_points(&self, object: ObjectId, indices: &mut Vec<i32>) {
        indices.clear();
        let objects = self.objects.base.borrow();
        if let Some(entry) = objects.iter().find(|entry| entry.object == object) {
            indices.extend(entry.points.borrow().iter().copied());
        }
    }
    pub fn get_zone_segments(&self, zone: u32, segments: &mut Vec<(u32, u32)>) {
        segments.clear();
        let Some(indices) = self.zones.get(&zone) else {
            return;
        };
        for &index in indices {
            segments.push((index, index.wrapping_add(1)));
        }
    }
    pub fn get_zones(&self, zones: &mut Vec<u32>) {
        zones.clear();
        zones.extend(self.zones.keys().copied());
    }
}
