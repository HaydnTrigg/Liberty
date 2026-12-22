use crate::common::GeometryFrustum;
use crate::common::GeometryPlane;
use crate::common::GeometryPlaneBase;
use crate::common::GeometrySphere;
use indexmap::IndexMap;
use liberty_engine::mathematics::Vector;
use liberty_platform::eq_ignore_case;
use std::any::Any;
use std::any::TypeId;
use std::cell::Cell;
use std::cell::RefCell;
use std::marker::PhantomData;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SPATIAL_PARTITION_BSP_PARTITION_BSP_NODES: RefCell<IndexMap<TypeId, Box<dyn Any>>> = RefCell::new(IndexMap::new());
}

fn same_object<T: ?Sized>(left: Option<&Rc<T>>, right: Option<&Rc<T>>) -> bool {
    match (left, right) {
        (Some(left), Some(right)) => Rc::ptr_eq(left, right),
        (None, None) => true,
        _ => false,
    }
}

#[derive(Default)]
pub struct SpatialPartitionBase<T: ?Sized> {
    pub phantom_t: PhantomData<Rc<T>>,
}

impl<T: ?Sized + 'static> SpatialPartitionBase<T> {
    pub fn new() -> Self {
        Self {
            phantom_t: Default::default(),
        }
    }
    pub fn create(r#type: Option<&str>) -> Option<Rc<dyn SpatialPartition<T>>> {
        if r#type.is_some_and(|r#type| eq_ignore_case(r#type, "BSP")) {
            return Some(SpatialPartitionBspPartition::<T>::new());
        }
        if r#type.is_some_and(|r#type| eq_ignore_case(r#type, "Linear")) {
            return Some(SpatialPartitionLinearPartition::<T>::new());
        }
        None
    }
    pub fn create_tree() -> Rc<dyn SpatialPartition<T>> {
        SpatialPartitionBspPartition::<T>::new()
    }
    pub fn free(partition: Option<&Rc<dyn SpatialPartition<T>>>) {
        if let Some(partition) = partition {
            partition.delete();
        }
    }
}

pub trait SpatialPartition<T: ?Sized + 'static>: Any {
    fn spatial_partition_base(&self) -> &SpatialPartitionBase<T>;
    fn spatial_partition_rc(&self) -> Rc<dyn SpatialPartition<T>>;
    fn clear(&self);
    fn remove(&self, object: Option<&Rc<T>>);
    fn add(&self, entry: &Rc<SpatialPartitionEntry<T>>);
    fn add_object_position_radius(&self, object: Option<&Rc<T>>, position: Vector, radius: f32) {
        self.add(&SpatialPartitionEntry::new_entry_object_position_radius(
            object.cloned(),
            position,
            radius,
        ));
    }
    fn build(&self, entries: &[Rc<SpatialPartitionEntry<T>>], count: u32);
    fn query(&self, sphere: GeometrySphere, result: &Rc<SpatialPartitionQueryResult<T>>) -> u32;
    fn query_frustum(
        &self,
        frustum: &Rc<GeometryFrustum>,
        result: &Rc<SpatialPartitionQueryResult<T>>,
    );
    fn destruct(&self) {
        spatial_partition_destruct(self)
    }
    fn delete(&self) {
        self.destruct();
    }
}

pub fn spatial_partition_destruct<This: SpatialPartition<T> + ?Sized, T: ?Sized + 'static>(
    _this: &This,
) {
}

#[derive(Default)]
pub struct SpatialPartitionEntry<T: ?Sized> {
    pub this: Weak<Self>,
    pub object: RefCell<Option<Rc<T>>>,
    pub sphere: Cell<GeometrySphere>,
}

impl<T: ?Sized + 'static> SpatialPartitionEntry<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Default::default()),
            sphere: Cell::new(Default::default()),
        })
    }
    pub fn new_entry_object_position_radius(
        entry_object: Option<Rc<T>>,
        position: Vector,
        radius: f32,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(entry_object),
            sphere: Cell::new(GeometrySphere::new_sphere_center_sphere_radius(
                position, radius,
            )),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<SpatialPartitionEntry<T>> {
        let copy = SpatialPartitionEntry::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<SpatialPartitionEntry<T>>) {
        let object = other.object.borrow().clone();
        *self.object.borrow_mut() = object;
        let mut sphere = self.sphere.get();
        sphere.center = other.sphere.get().center;
        sphere.radius = other.sphere.get().radius;
        self.sphere.set(sphere);
    }
    pub fn zero(&self) {
        *self.object.borrow_mut() = None;
        let mut sphere = self.sphere.get();
        sphere.center = Vector::default();
        sphere.radius = 0.0;
        self.sphere.set(sphere);
    }
}

#[derive(Default)]
pub struct SpatialPartitionQueryResult<T: ?Sized> {
    pub this: Weak<Self>,
    pub capacity: u32,
    pub count: Cell<u32>,
    pub objects: RefCell<Vec<Option<Rc<T>>>>,
}

impl<T: ?Sized + 'static> SpatialPartitionQueryResult<T> {
    pub const MAX_COUNT: i32 = 2048;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            capacity: Self::MAX_COUNT as u32,
            count: Cell::new(0),
            objects: RefCell::new(vec![None; 16]),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(&self, index: u32) -> Option<Rc<T>> {
        if index < self.count.get() {
            self.objects.borrow()[index as usize].clone()
        } else {
            None
        }
    }
    pub fn require(&self, index: u32) -> Rc<T> {
        self.get(index)
            .unwrap_or_else(|| panic!("The query found no object at the index."))
    }
    pub fn add(&self, object: Option<&Rc<T>>) {
        if let Some(object) = object
            && self.count.get() < self.capacity
        {
            let mut objects = self.objects.borrow_mut();
            if self.count.get() as usize == objects.len() {
                let size = (objects.len() * 2).min(Self::MAX_COUNT as usize);
                objects.resize(size, None);
            }
            objects[self.count.get() as usize] = Some(object.clone());
            self.count.set(self.count.get() + 1);
        }
    }
    pub fn size(&self) -> u32 {
        self.count.get()
    }
    pub fn clear(&self) {
        let count = self.count.get() as usize;
        for object in self.objects.borrow_mut()[..count].iter_mut() {
            *object = None;
        }
        self.count.set(0);
    }
}

#[derive(Default)]
pub struct SpatialPartitionLinearPartition<T: ?Sized> {
    pub this: Weak<Self>,
    pub base: SpatialPartitionBase<T>,
    pub entries: RefCell<Vec<Rc<SpatialPartitionEntry<T>>>>,
}

impl<T: ?Sized + 'static> SpatialPartitionLinearPartition<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SpatialPartitionBase::new(),
            entries: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl<T: ?Sized + 'static> SpatialPartition<T> for SpatialPartitionLinearPartition<T> {
    fn spatial_partition_base(&self) -> &SpatialPartitionBase<T> {
        &self.base
    }
    fn spatial_partition_rc(&self) -> Rc<dyn SpatialPartition<T>> {
        self.rc()
    }
    fn clear(&self) {
        self.entries.borrow_mut().clear();
    }
    fn remove(&self, object: Option<&Rc<T>>) {
        self.entries
            .borrow_mut()
            .retain(|entry| !same_object(entry.object.borrow().as_ref(), object));
    }
    fn add(&self, entry: &Rc<SpatialPartitionEntry<T>>) {
        let copy = SpatialPartitionEntry::duplicate(entry);
        self.entries.borrow_mut().push(copy);
    }
    fn build(&self, entries: &[Rc<SpatialPartitionEntry<T>>], count: u32) {
        for entry_index in 0..count {
            self.add(&entries[entry_index as usize]);
        }
    }
    fn query(&self, sphere: GeometrySphere, result: &Rc<SpatialPartitionQueryResult<T>>) -> u32 {
        for entry in self.entries.borrow().iter() {
            let entry_sphere = entry.sphere.get();
            let offset = entry_sphere.center - sphere.center;
            let reach = entry_sphere.radius + sphere.radius;
            if offset.magnitude_squared() < reach * reach {
                result.add(entry.object.borrow().as_ref());
            }
        }
        result.count.get()
    }
    fn query_frustum(
        &self,
        _frustum: &Rc<GeometryFrustum>,
        _result: &Rc<SpatialPartitionQueryResult<T>>,
    ) {
    }
    fn destruct(&self) {
        self.clear();
        spatial_partition_destruct(self);
    }
}

#[derive(Default)]
pub struct SpatialPartitionBspPartition<T: ?Sized> {
    pub this: Weak<Self>,
    pub base: SpatialPartitionBase<T>,
    pub root: RefCell<Option<Rc<SpatialPartitionBspPartitionBspNode<T>>>>,
}

impl<T: ?Sized + 'static> SpatialPartitionBspPartition<T> {
    pub const LEAF_CAPACITY: i32 = 8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SpatialPartitionBase::new(),
            root: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn with_bsp_nodes<R>(
        f: impl FnOnce(&mut Vec<Rc<SpatialPartitionBspPartitionBspNode<T>>>) -> R,
    ) -> R {
        SPATIAL_PARTITION_BSP_PARTITION_BSP_NODES.with(|cell| {
            let mut lists = cell.borrow_mut();
            let list = lists.entry(TypeId::of::<T>()).or_insert_with(|| {
                Box::new(Vec::<Rc<SpatialPartitionBspPartitionBspNode<T>>>::new())
            });
            f(list
                .downcast_mut::<Vec<Rc<SpatialPartitionBspPartitionBspNode<T>>>>()
                .expect("The node list has another type."))
        })
    }
    pub fn bsp_node_count() -> usize {
        Self::with_bsp_nodes(|nodes| nodes.len())
    }
    pub fn free_node(&self, node: Option<&Rc<SpatialPartitionBspPartitionBspNode<T>>>) {
        if let Some(node) = node {
            if node.is_split() {
                let children = node.children.borrow().clone();
                for child in children.iter() {
                    self.free_node(child.as_ref());
                }
            }
            Self::release_node(node);
        }
    }
    pub fn add_below(
        &self,
        node: &Rc<SpatialPartitionBspPartitionBspNode<T>>,
        entry: &Rc<SpatialPartitionEntry<T>>,
    ) {
        let side = node.plane.classify_entry(entry.sphere.get()) as u32 as usize;
        let occupant = node.children.borrow()[side].clone();
        if let Some(occupant) = occupant {
            self.insert(&occupant, entry);
        } else {
            let child = Self::new_node();
            node.children.borrow_mut()[side] = Some(child.clone());
            child.add(entry);
        }
    }
    pub fn insert(
        &self,
        node: &Rc<SpatialPartitionBspPartitionBspNode<T>>,
        entry: &Rc<SpatialPartitionEntry<T>>,
    ) {
        if node.is_split() {
            self.add_below(node, entry);
            return;
        }

        if !node.full() {
            node.add(entry);
            return;
        }

        node.plane.choose(&node.entries, Self::LEAF_CAPACITY);
        for old_entry in node.entries.iter() {
            self.add_below(node, old_entry);
            *old_entry.object.borrow_mut() = None;
        }
        self.add_below(node, entry);
    }
    pub fn split(
        &self,
        entries: &mut [Rc<SpatialPartitionEntry<T>>],
        touching: &mut Vec<Rc<SpatialPartitionEntry<T>>>,
        front: &mut Vec<Rc<SpatialPartitionEntry<T>>>,
        back: &mut Vec<Rc<SpatialPartitionEntry<T>>>,
    ) -> Rc<SpatialPartitionSplitPlane<T>> {
        let count = entries.len() as i32;
        let mut sum = Vector::new(0.0, 0.0, 0.0);
        for entry in entries.iter() {
            sum += entry.sphere.get().center;
        }
        let center = sum / count as f32;

        let mut best = 9999;
        let plane = SpatialPartitionSplitPlane::new();
        for entry in entries.iter() {
            let direction = entry.sphere.get().center - center;
            if (direction.magnitude_squared() as f64) < 0.05 {
                continue;
            }

            let candidate = SpatialPartitionSplitPlane::new();
            candidate.set(center, direction);
            let test = SpatialPartitionBspPartitionSplitTest::new();
            test.count_entries_count(&candidate, entries, entries.len() as i32);
            let score = test.score() as i32;
            if score < best {
                best = score;
                plane.copy_from(&candidate);
                if score == 0 {
                    break;
                }
            }
        }

        for entry in entries.iter() {
            match plane.classify_entry(entry.sphere.get()) {
                SpatialPartitionSplitPlane::<T>::FRONT => {
                    front.push(SpatialPartitionEntry::duplicate(entry))
                }
                SpatialPartitionSplitPlane::<T>::BEHIND => {
                    back.push(SpatialPartitionEntry::duplicate(entry))
                }
                _ => touching.push(SpatialPartitionEntry::duplicate(entry)),
            }
        }
        plane
    }
    pub fn build_node(
        &self,
        node: &Rc<SpatialPartitionBspPartitionBspNode<T>>,
        entries: &mut [Rc<SpatialPartitionEntry<T>>],
    ) {
        if entries.len() as i32 <= Self::LEAF_CAPACITY {
            for entry in entries.iter() {
                node.add(entry);
            }
            return;
        }

        let mut touching = Vec::new();
        let mut front = Vec::new();
        let mut back = Vec::new();
        node.plane
            .copy_from(&self.split(entries, &mut touching, &mut front, &mut back));
        for entry in touching.iter() {
            self.add_below(node, entry);
        }
        if !front.is_empty() {
            let child = Self::new_node();
            node.children.borrow_mut()[SpatialPartitionSplitPlane::<T>::FRONT as usize] =
                Some(child.clone());
            self.build_node(&child, &mut front);
        }
        if !back.is_empty() {
            let child = Self::new_node();
            node.children.borrow_mut()[SpatialPartitionSplitPlane::<T>::BEHIND as usize] =
                Some(child.clone());
            self.build_node(&child, &mut back);
        }
    }
    pub fn query_bsp_node_sphere_query_result(
        &self,
        node: Option<&Rc<SpatialPartitionBspPartitionBspNode<T>>>,
        sphere: GeometrySphere,
        result: &Rc<SpatialPartitionQueryResult<T>>,
    ) {
        let Some(node) = node else {
            return;
        };
        let mut node = node.clone();

        while node.is_split() {
            let side = node.plane.classify(sphere.center, sphere.radius) as i32;
            let children = node.children.borrow().clone();
            if side == SpatialPartitionSplitPlane::<T>::TOUCHING {
                self.query_bsp_node_sphere_query_result(
                    children[SpatialPartitionSplitPlane::<T>::FRONT as usize].as_ref(),
                    sphere,
                    result,
                );
                self.query_bsp_node_sphere_query_result(
                    children[SpatialPartitionSplitPlane::<T>::BEHIND as usize].as_ref(),
                    sphere,
                    result,
                );
            } else {
                self.query_bsp_node_sphere_query_result(
                    children[side as usize].as_ref(),
                    sphere,
                    result,
                );
            }

            match children[SpatialPartitionSplitPlane::<T>::TOUCHING as usize].clone() {
                Some(next) => node = next,
                None => return,
            }
        }

        for entry in node.entries.iter() {
            let object = entry.object.borrow().clone();
            if object.is_none() {
                break;
            }

            let entry_sphere = entry.sphere.get();
            let offset = entry_sphere.center - sphere.center;
            let reach = entry_sphere.radius + sphere.radius;
            if offset.magnitude_squared() < reach * reach {
                result.add(object.as_ref());
            }
        }
    }
    pub fn new_node() -> Rc<SpatialPartitionBspPartitionBspNode<T>> {
        let node = SpatialPartitionBspPartitionBspNode::new();
        Self::with_bsp_nodes(|nodes| nodes.push(node.clone()));
        node
    }
    pub fn release_node(node: &Rc<SpatialPartitionBspPartitionBspNode<T>>) {
        Self::with_bsp_nodes(|nodes| {
            if let Some(index) = nodes.iter().position(|other| Rc::ptr_eq(other, node)) {
                nodes.remove(index);
            }
        });
    }
    fn max(x: f32, y: f32) -> f32 {
        if x != y {
            if !x.is_nan() {
                return if x < y { y } else { x };
            }
            return x;
        }
        if y.is_sign_negative() { x } else { y }
    }
    pub fn bounding_sphere(frustum: &Rc<GeometryFrustum>) -> GeometrySphere {
        let range = frustum.far_distance;
        let angle = Self::max(frustum.horizontal_fov, frustum.vertical_fov);
        let half = ((angle as f64 * 0.5).tan() * frustum.far_distance as f64) as f32;
        let mut sphere = GeometrySphere::new();

        let distance = if range >= half {
            sphere.radius = (half * half + range * range) / (range + range);
            sphere.radius
        } else {
            sphere.radius = half;
            frustum.far_distance
        };

        sphere.center =
            frustum.transform.translation - frustum.transform.orientation.get_k() * distance;
        sphere
    }
}

impl<T: ?Sized + 'static> SpatialPartition<T> for SpatialPartitionBspPartition<T> {
    fn spatial_partition_base(&self) -> &SpatialPartitionBase<T> {
        &self.base
    }
    fn spatial_partition_rc(&self) -> Rc<dyn SpatialPartition<T>> {
        self.rc()
    }
    fn clear(&self) {
        let root = self.root.borrow().clone();
        if let Some(root) = root {
            self.free_node(Some(&root));
            *self.root.borrow_mut() = None;
        }
    }
    fn remove(&self, object: Option<&Rc<T>>) {
        let root = self.root.borrow().clone();
        let Some(root) = root else {
            return;
        };
        if let Some(node) = root.find(object) {
            node.remove(object);
        }
    }
    fn add(&self, entry: &Rc<SpatialPartitionEntry<T>>) {
        if self.root.borrow().is_none() {
            let root = Self::new_node();
            root.plane
                .set(Vector::new(0.0, 0.0, 0.0), Vector::new(1.0, 0.0, 0.0));
            *self.root.borrow_mut() = Some(root);
        }
        let root = self
            .root
            .borrow()
            .clone()
            .expect("The partition has no root.");
        self.insert(&root, entry);
    }
    fn build(&self, entries: &[Rc<SpatialPartitionEntry<T>>], count: u32) {
        let mut list = Vec::new();
        for entry_index in 0..count as i32 {
            list.push(SpatialPartitionEntry::duplicate(
                &entries[entry_index as usize],
            ));
        }
        if self.root.borrow().is_none() {
            let root = Self::new_node();
            *self.root.borrow_mut() = Some(root.clone());
            self.build_node(&root, &mut list);
        }
    }
    fn query(&self, sphere: GeometrySphere, result: &Rc<SpatialPartitionQueryResult<T>>) -> u32 {
        let root = self.root.borrow().clone();
        self.query_bsp_node_sphere_query_result(root.as_ref(), sphere, result);
        result.size()
    }
    fn query_frustum(
        &self,
        frustum: &Rc<GeometryFrustum>,
        result: &Rc<SpatialPartitionQueryResult<T>>,
    ) {
        self.query(Self::bounding_sphere(frustum), result);
    }
    fn destruct(&self) {
        self.clear();
        spatial_partition_destruct(self);
    }
}

pub struct SpatialPartitionBspPartitionSplitTest<T: ?Sized> {
    pub this: Weak<Self>,
    pub counts: RefCell<Vec<u32>>,
    pub plane: Rc<SpatialPartitionSplitPlane<T>>,
}

impl<T: ?Sized + 'static> SpatialPartitionBspPartitionSplitTest<T> {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            counts: RefCell::new(vec![0; 3]),
            plane: SpatialPartitionSplitPlane::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn valid(&self) -> bool {
        let counts = self.counts.borrow();
        let total = counts[0].wrapping_add(counts[1]).wrapping_add(counts[2]);
        counts[0] < total && counts[1] < total && counts[2] < total
    }
    pub fn score(&self) -> u32 {
        if !self.valid() {
            return 9999;
        }
        let counts = self.counts.borrow();
        let difference = counts[SpatialPartitionSplitPlane::<T>::BEHIND as usize]
            .wrapping_sub(counts[SpatialPartitionSplitPlane::<T>::FRONT as usize])
            as i32;
        difference.unsigned_abs().wrapping_add(
            2u32.wrapping_mul(counts[SpatialPartitionSplitPlane::<T>::TOUCHING as usize]),
        )
    }
    pub fn count_entries_count(
        &self,
        plane: &Rc<SpatialPartitionSplitPlane<T>>,
        entries: &[Rc<SpatialPartitionEntry<T>>],
        count: i32,
    ) {
        self.plane.copy_from(plane);
        let mut counts = self.counts.borrow_mut();
        counts[2] = 0;
        counts[1] = 0;
        counts[0] = 0;
        for entry_index in 0..count {
            let side = self
                .plane
                .classify_entry(entries[entry_index as usize].sphere.get())
                as usize;
            counts[side] = counts[side].wrapping_add(1);
        }
    }
    pub fn count(
        &self,
        plane: &Rc<SpatialPartitionSplitPlane<T>>,
        entries: &mut [Rc<SpatialPartitionEntry<T>>],
    ) {
        self.count_entries_count(plane, entries, entries.len() as i32);
    }
    pub fn copy_from(&self, other: &Rc<SpatialPartitionBspPartitionSplitTest<T>>) {
        {
            let other_counts = other.counts.borrow();
            let mut counts = self.counts.borrow_mut();
            counts[0] = other_counts[0];
            counts[1] = other_counts[1];
            counts[2] = other_counts[2];
        }
        self.plane.copy_from(&other.plane);
    }
}

pub struct SpatialPartitionBspPartitionBspNode<T: ?Sized> {
    pub this: Weak<Self>,
    pub plane: Rc<SpatialPartitionSplitPlane<T>>,
    pub children: RefCell<Vec<Option<Rc<SpatialPartitionBspPartitionBspNode<T>>>>>,
    pub entries: Vec<Rc<SpatialPartitionEntry<T>>>,
}

impl<T: ?Sized + 'static> SpatialPartitionBspPartitionBspNode<T> {
    pub fn new() -> Rc<Self> {
        let node = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            plane: SpatialPartitionSplitPlane::new(),
            children: RefCell::new(vec![None, None, None]),
            entries: (0..SpatialPartitionBspPartition::<T>::LEAF_CAPACITY)
                .map(|_| SpatialPartitionEntry::new())
                .collect(),
        });
        node.plane.base.normal.set(Vector::new(0.0, 0.0, 0.0));
        node.plane.base.offset.set(0.0);
        for entry in node.entries.iter() {
            entry.zero();
        }
        node
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_split(&self) -> bool {
        (1.0 - self.plane.base.normal.get().magnitude_squared() as f64).abs() < 0.05
    }
    pub fn full(&self) -> bool {
        self.entries[(SpatialPartitionBspPartition::<T>::LEAF_CAPACITY - 1) as usize]
            .object
            .borrow()
            .is_some()
    }
    pub fn count(&self) -> u32 {
        let mut count = 0u32;
        while count < SpatialPartitionBspPartition::<T>::LEAF_CAPACITY as u32
            && self.entries[count as usize].object.borrow().is_some()
        {
            count += 1;
        }
        count
    }
    pub fn index_of(&self, object: Option<&Rc<T>>) -> i32 {
        let count = self.count();
        for entry_index in 0..count {
            if same_object(
                self.entries[entry_index as usize].object.borrow().as_ref(),
                object,
            ) {
                return entry_index as i32;
            }
        }
        -1
    }
    pub fn add(&self, entry: &Rc<SpatialPartitionEntry<T>>) {
        for slot in self.entries.iter() {
            if slot.object.borrow().is_none() {
                slot.copy_from(entry);
                return;
            }
        }
    }
    pub fn remove(&self, object: Option<&Rc<T>>) {
        let count = self.count();
        for entry_index in 0..count {
            if same_object(
                self.entries[entry_index as usize].object.borrow().as_ref(),
                object,
            ) {
                let last = (count - 1) as usize;
                self.entries[entry_index as usize].copy_from(&self.entries[last]);
                *self.entries[last].object.borrow_mut() = None;
                break;
            }
        }
    }
    pub fn find(
        &self,
        object: Option<&Rc<T>>,
    ) -> Option<Rc<SpatialPartitionBspPartitionBspNode<T>>> {
        if self.index_of(object) != -1 {
            return Some(self.rc());
        }
        let children = self.children.borrow().clone();
        for node in children.iter().flatten() {
            let found = node.find(object);
            if found.is_some() {
                return found;
            }
        }
        None
    }
}

#[derive(Default)]
pub struct SpatialPartitionSplitPlane<T: ?Sized> {
    pub this: Weak<Self>,
    pub base: GeometryPlaneBase,
    pub phantom_t: PhantomData<Rc<T>>,
}

impl<T: ?Sized + 'static> SpatialPartitionSplitPlane<T> {
    pub const TOUCHING: i32 = 0;
    pub const FRONT: i32 = 1;
    pub const BEHIND: i32 = 2;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GeometryPlaneBase::new(),
            phantom_t: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn classify_entry(&self, sphere: GeometrySphere) -> i32 {
        self.classify(sphere.center, sphere.radius) as i32
    }
    pub fn copy_from(&self, other: &Rc<SpatialPartitionSplitPlane<T>>) {
        self.base.normal.set(other.base.normal.get());
        self.base.offset.set(other.base.offset.get());
    }
    pub fn between(&self, near_sphere: GeometrySphere, far_sphere: GeometrySphere) -> bool {
        let direction = far_sphere.center - near_sphere.center;
        if direction.magnitude_squared() as f64 > 0.001 {
            self.set(
                near_sphere.center + self.base.normal.get() * (near_sphere.radius + 0.1),
                direction,
            );
            return true;
        }
        false
    }
    pub fn fit(&self, entries: &[Rc<SpatialPartitionEntry<T>>], count: i32) {
        let mut center = Vector::new(0.0, 0.0, 0.0);
        for entry_index in 0..count {
            center += entries[entry_index as usize].sphere.get().center;
        }
        center *= 1.0 / count as f32;

        let mut direction;
        if count == 2 {
            direction = entries[0].sphere.get().center - center;
            direction.normalize();
        } else {
            direction = Vector::new(0.0, 0.0, 0.0);
            for entry_index in 0..count {
                let offset = entries[entry_index as usize].sphere.get().center - center;
                let length = offset.magnitude();
                if length as f64 > 0.01 {
                    direction += offset * (1.0 / length);
                }
            }

            let direction_length = direction.magnitude();
            if direction_length as f64 > 0.25 {
                direction *= 1.0 / direction_length;
            } else {
                direction = entries[0].sphere.get().center - center;
                direction.normalize();
            }
        }
        self.set(center, direction);
    }
    pub fn choose(&self, entries: &[Rc<SpatialPartitionEntry<T>>], count: i32) {
        self.fit(entries, count);

        let this = self.rc();
        let best = SpatialPartitionBspPartitionSplitTest::new();
        best.count_entries_count(&this, entries, count);
        let mut best_score = best.score();
        if best_score == 0 {
            return;
        }

        for first_index in 0..count {
            for second_index in first_index + 1..count {
                if self.between(
                    entries[first_index as usize].sphere.get(),
                    entries[second_index as usize].sphere.get(),
                ) {
                    let test = SpatialPartitionBspPartitionSplitTest::new();
                    test.count_entries_count(&this, entries, count);
                    let score = test.score();
                    if score < best_score {
                        best.copy_from(&test);
                        best_score = score;
                        if score == 0 {
                            break;
                        }
                    }
                }
            }
        }

        self.copy_from(&best.plane);
    }
}

impl<T: ?Sized + 'static> GeometryPlane for SpatialPartitionSplitPlane<T> {
    fn geometry_plane_base(&self) -> &GeometryPlaneBase {
        &self.base
    }
    fn geometry_plane_rc(&self) -> Rc<dyn GeometryPlane> {
        self.rc()
    }
}
