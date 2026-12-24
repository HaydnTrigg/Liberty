use std::cell::{Cell, Ref, RefCell, RefMut};
use std::hash::{Hash, Hasher};
use std::rc::{Rc, Weak};

use liberty_platform::Log;

use super::component_slot::SlotValues;
use super::{
    ArchetypePart, BoundingSphere, ComponentSlot, EngineArchetypeRef, IInstanceHandler,
    InstanceJoint, JointInfo, PartName, SceneEngine,
};
use glam::{Affine3, Mat3, Vec3};

const DIRTY_RADIUS: f32 = -1.0;

pub type EngineInstanceRef = Rc<EngineInstance>;

pub type DestroyedHandler = Rc<dyn Fn(&EngineInstanceRef)>;

pub struct EngineInstance {
    joint_transform: Cell<Affine3>,
    bounding_sphere_radius: Cell<f32>,
    bounding_sphere_center: Cell<Vec3>,
    slots: RefCell<SlotValues>,
    engine: Weak<SceneEngine>,
    handler: RefCell<Rc<dyn IInstanceHandler>>,
    id: i32,
    archetype: EngineArchetypeRef,
    root_archetype: RefCell<Option<EngineArchetypeRef>>,
    part: RefCell<Option<Rc<ArchetypePart>>>,
    parent: RefCell<Weak<EngineInstance>>,
    next: RefCell<Option<EngineInstanceRef>>,
    previous: RefCell<Weak<EngineInstance>>,
    first_child: RefCell<Option<EngineInstanceRef>>,
    last_child: RefCell<Weak<EngineInstance>>,
    joint: RefCell<InstanceJoint>,
    is_destroyed: Cell<bool>,
    destroyed: RefCell<Vec<DestroyedHandler>>,
}

impl EngineInstance {
    pub(crate) fn new(
        engine: Weak<SceneEngine>,
        id: i32,
        archetype: EngineArchetypeRef,
        handler: Rc<dyn IInstanceHandler>,
    ) -> EngineInstance {
        EngineInstance {
            joint_transform: Cell::new(Affine3::IDENTITY),
            bounding_sphere_radius: Cell::new(DIRTY_RADIUS),
            bounding_sphere_center: Cell::new(Vec3::default()),
            slots: RefCell::new(Vec::new()),
            engine,
            handler: RefCell::new(handler),
            id,
            archetype,
            root_archetype: RefCell::new(None),
            part: RefCell::new(None),
            parent: RefCell::new(Weak::new()),
            next: RefCell::new(None),
            previous: RefCell::new(Weak::new()),
            first_child: RefCell::new(None),
            last_child: RefCell::new(Weak::new()),
            joint: RefCell::new(InstanceJoint::new()),
            is_destroyed: Cell::new(false),
            destroyed: RefCell::new(Vec::new()),
        }
    }

    pub fn id(&self) -> i32 {
        self.id
    }

    pub fn handler(&self) -> Rc<dyn IInstanceHandler> {
        self.handler.borrow().clone()
    }

    pub fn set_handler(self: &Rc<Self>, value: Rc<dyn IInstanceHandler>) {
        let handler = self.handler();
        if self.is_destroyed() || std::ptr::addr_eq(Rc::as_ptr(&value), Rc::as_ptr(&handler)) {
            return;
        }
        value.initialize_instance(self);
        value.set_transform(handler.get_transform());
        value.set_bounds(handler.bounds());
        handler.destroy_instance();
        *self.handler.borrow_mut() = value;
    }

    pub fn archetype(&self) -> &EngineArchetypeRef {
        &self.archetype
    }

    pub fn root_archetype(&self) -> Option<EngineArchetypeRef> {
        self.root_archetype.borrow().clone()
    }

    pub(crate) fn set_root_archetype(&self, value: Option<EngineArchetypeRef>) {
        *self.root_archetype.borrow_mut() = value;
    }

    pub fn part(&self) -> Option<Rc<ArchetypePart>> {
        self.part.borrow().clone()
    }

    pub(crate) fn set_part(&self, value: Option<Rc<ArchetypePart>>) {
        *self.part.borrow_mut() = value;
    }

    pub fn parent(&self) -> Option<EngineInstanceRef> {
        self.parent.borrow().upgrade()
    }

    pub fn next(&self) -> Option<EngineInstanceRef> {
        self.next.borrow().clone()
    }

    pub fn previous(&self) -> Option<EngineInstanceRef> {
        self.previous.borrow().upgrade()
    }

    pub fn first_child(&self) -> Option<EngineInstanceRef> {
        self.first_child.borrow().clone()
    }

    pub fn last_child(&self) -> Option<EngineInstanceRef> {
        self.last_child.borrow().upgrade()
    }

    pub fn joint(&self) -> Ref<'_, InstanceJoint> {
        self.joint.borrow()
    }

    pub fn joint_mut(&self) -> RefMut<'_, InstanceJoint> {
        self.joint.borrow_mut()
    }

    pub fn is_destroyed(&self) -> bool {
        self.is_destroyed.get()
    }

    pub fn add_destroyed(&self, handler: DestroyedHandler) {
        self.destroyed.borrow_mut().push(handler);
    }

    pub fn remove_destroyed(&self, handler: &DestroyedHandler) {
        let mut destroyed = self.destroyed.borrow_mut();
        if let Some(index) = destroyed
            .iter()
            .rposition(|existing| Rc::ptr_eq(existing, handler))
        {
            destroyed.remove(index);
        }
    }

    pub fn position(&self) -> Vec3 {
        self.handler().get_position()
    }

    pub fn set_position(&self, value: Vec3) {
        self.handler().set_position(value);
    }

    pub fn orientation(&self) -> Mat3 {
        self.handler().get_orientation()
    }

    pub fn set_orientation(&self, value: Mat3) {
        self.handler().set_orientation(value);
    }

    pub fn transform(&self) -> Affine3 {
        self.handler().get_transform()
    }

    pub fn set_transform(&self, value: Affine3) {
        self.handler().set_transform(value);
    }

    pub fn root(self: &Rc<Self>) -> EngineInstanceRef {
        let mut root = self.clone();
        while let Some(parent) = root.parent() {
            root = parent;
        }
        root
    }

    pub fn part_name(&self) -> PartName {
        let part = self.part();
        match part {
            Some(part) if self.root_archetype.borrow().is_some() => {
                PartName::new(Some(part.name().to_string()), part.crc())
            }
            _ => PartName::new(None, 0),
        }
    }

    pub fn joint_info(&self) -> Option<JointInfo> {
        if self.parent().is_none() {
            None
        } else {
            Some(self.joint.borrow().info)
        }
    }

    pub fn children(self: &Rc<Self>) -> ChildWalk {
        ChildWalk::new(self.clone(), false)
    }

    pub fn descendants(self: &Rc<Self>) -> ChildWalk {
        ChildWalk::new(self.clone(), true)
    }

    pub fn try_get<T: Clone + 'static>(&self, slot: &ComponentSlot<T>) -> Option<T> {
        slot.try_get(&self.slots.borrow())
    }

    pub fn set<T: Clone + 'static>(&self, slot: &ComponentSlot<T>, value: T) {
        slot.set(&mut self.slots.borrow_mut(), value);
    }

    pub fn clear<T>(&self, slot: &ComponentSlot<T>) {
        slot.clear(&mut self.slots.borrow_mut());
    }

    pub fn live(instance: Option<&EngineInstanceRef>) -> Option<EngineInstanceRef> {
        instance
            .filter(|instance| !instance.is_destroyed())
            .cloned()
    }

    pub fn destroy(self: &Rc<Self>) {
        if let Some(engine) = self.engine.upgrade() {
            engine.destroy(self);
        }
    }

    pub fn attach(self: &Rc<Self>, child: Option<&EngineInstanceRef>, info: &JointInfo) -> bool {
        if self.is_destroyed() {
            return false;
        }
        let Some(child) = child.filter(|child| !child.is_destroyed()) else {
            Log::warning(&format!(
                "EngineInstance.Attach: Failing to connect {} <- {}, invalid instances.",
                self.id,
                child.map_or(-1, |child| child.id)
            ));
            return false;
        };
        if child.parent().is_some() {
            Log::warning(&format!(
                "EngineInstance.Attach: Failing to connect {} <- {}, child already has a parent.",
                self.id, child.id
            ));
            return false;
        }
        self.add_child(child, info);
        child.update_joints();
        true
    }

    pub fn detach(self: &Rc<Self>) -> bool {
        let parent = self.parent();
        let Some(parent) = parent.filter(|_| !self.is_destroyed()) else {
            Log::warning(&format!(
                "EngineInstance.Detach: Failing to disconnect {}, {}.",
                self.id,
                if self.is_destroyed() {
                    "destroyed"
                } else {
                    "not connected"
                }
            ));
            return false;
        };
        parent.remove_child(self);
        true
    }

    pub fn get_joint_state(&self, state: &mut [f32]) -> bool {
        if self.parent().is_none() {
            return false;
        }
        self.joint.borrow().get_state_vector(state);
        true
    }

    pub fn set_joint_state(&self, state: &[f32]) -> bool {
        if self.parent().is_none() {
            return false;
        }
        self.joint.borrow_mut().set_state_vector(state);
        true
    }

    pub fn set_bounding_sphere(&self, radius: f32, center: Vec3, recurse: bool) {
        self.apply_bounding_sphere(radius, center, !recurse);
    }

    pub fn get_bounding_sphere(&self, recurse: bool) -> (f32, Vec3) {
        self.compute_bounding_sphere(recurse)
    }

    pub(crate) fn mark_destroyed(self: &Rc<Self>) {
        self.is_destroyed.set(true);
        let destroyed = std::mem::take(&mut *self.destroyed.borrow_mut());
        for handler in &destroyed {
            handler(self);
        }
    }

    pub(crate) fn add_child(self: &Rc<Self>, child: &EngineInstanceRef, info: &JointInfo) -> bool {
        child.joint.borrow_mut().set_info(info);

        *child.previous.borrow_mut() = self.last_child.borrow().clone();
        *child.next.borrow_mut() = None;
        match self.last_child() {
            None => *self.first_child.borrow_mut() = Some(child.clone()),
            Some(last_child) => *last_child.next.borrow_mut() = Some(child.clone()),
        }
        *self.last_child.borrow_mut() = Rc::downgrade(child);

        *child.parent.borrow_mut() = Rc::downgrade(self);

        self.set_dirty_bounding_sphere(true);

        true
    }

    pub(crate) fn remove_child(&self, child: &EngineInstanceRef) {
        let child_previous = child.previous();
        let child_next = child.next();
        match &child_previous {
            None => *self.first_child.borrow_mut() = child_next.clone(),
            Some(previous) => *previous.next.borrow_mut() = child_next.clone(),
        }
        match &child_next {
            None => {
                *self.last_child.borrow_mut() = child_previous
                    .as_ref()
                    .map(Rc::downgrade)
                    .unwrap_or_default()
            }
            Some(next) => {
                *next.previous.borrow_mut() = child_previous
                    .as_ref()
                    .map(Rc::downgrade)
                    .unwrap_or_default()
            }
        }

        *child.parent.borrow_mut() = Weak::new();
        *child.next.borrow_mut() = None;
        *child.previous.borrow_mut() = Weak::new();
    }

    pub(crate) fn apply_bounding_sphere(&self, radius: f32, center: Vec3, dont_recurse: bool) {
        if dont_recurse {
            self.handler()
                .set_bounds(BoundingSphere::new(radius, center));
        } else {
            self.bounding_sphere_radius.set(radius);
            self.bounding_sphere_center.set(center);
        }

        self.set_dirty_bounding_sphere(dont_recurse);
    }

    pub(crate) fn set_dirty_bounding_sphere(&self, dirty_self_also: bool) {
        if dirty_self_also {
            if self.bounding_sphere_radius.get() == DIRTY_RADIUS {
                return;
            }
            self.bounding_sphere_radius.set(DIRTY_RADIUS);
        }

        let mut instance = self.parent();
        while let Some(current) = instance {
            if current.bounding_sphere_radius.get() == DIRTY_RADIUS {
                break;
            }
            current.bounding_sphere_radius.set(DIRTY_RADIUS);
            instance = current.parent();
        }
    }

    pub(crate) fn compute_bounding_sphere(&self, recursive: bool) -> (f32, Vec3) {
        if !recursive {
            let bounds = self.handler().bounds();
            return (bounds.radius, bounds.center);
        }

        if self.bounding_sphere_radius.get() > 0.0 {
            return (
                self.bounding_sphere_radius.get(),
                self.bounding_sphere_center.get(),
            );
        }

        let handler = self.handler();
        let root_transform = handler.get_transform();

        let bounds = handler.bounds();
        let root_radius = bounds.radius;
        let mut root_center = bounds.center;

        root_center = root_transform.transform_point3(root_center);

        let mut min_x = root_center.x - root_radius;
        let mut max_x = root_center.x + root_radius;
        let mut min_y = root_center.y - root_radius;
        let mut max_y = root_center.y + root_radius;
        let mut min_z = root_center.z - root_radius;
        let mut max_z = root_center.z + root_radius;

        let mut child = self.first_child();
        while let Some(current) = child {
            let child_transform = current.handler().get_transform();

            let (child_radius, mut child_center) = current.compute_bounding_sphere(true);

            child_center = child_transform.transform_point3(child_center);

            min_x = min(min_x, child_center.x - child_radius);
            max_x = max(max_x, child_center.x + child_radius);

            min_y = min(min_y, child_center.y - child_radius);
            max_y = max(max_y, child_center.y + child_radius);

            min_z = min(min_z, child_center.z - child_radius);
            max_z = max(max_z, child_center.z + child_radius);

            child = current.next();
        }

        let mut compound_center = 0.5 * Vec3::new(max_x + min_x, max_y + min_y, max_z + min_z);
        let mut compound_radius = 0.5 * max(max(max_x - min_x, max_y - min_y), max_z - min_z);

        let root_reach = (compound_center - root_center).length() + root_radius;
        if root_reach > compound_radius {
            compound_radius = root_reach;
        }

        let mut child = self.first_child();
        while let Some(current) = child {
            let child_transform = current.handler().get_transform();

            let (mut child_radius, child_center) = current.compute_bounding_sphere(true);

            child_radius +=
                (child_transform.transform_point3(child_center) - compound_center).length();

            if child_radius > compound_radius {
                compound_radius = child_radius;
            }

            child = current.next();
        }

        compound_center = root_transform.inverse().transform_point3(compound_center);

        self.bounding_sphere_radius.set(compound_radius);
        self.bounding_sphere_center.set(compound_center);
        (compound_radius, compound_center)
    }

    pub fn update_joints(&self) {
        if !self.is_destroyed() {
            self.update_joints_above();
            self.update_joints_below();
        }
    }

    pub fn update_branch(&self) {
        if !self.is_destroyed() {
            self.update_joint();
            self.update_joints_below();
        }
    }

    pub(crate) fn update_joints_above(&self) {
        if let Some(parent) = self.parent() {
            parent.update_joints_above();
            self.update_joint();
        }
    }

    fn update_joints_below(&self) {
        let mut child = self.first_child();
        while let Some(current) = child {
            current.update_joint();
            current.update_joints_below();
            child = current.next();
        }
    }

    pub(crate) fn update_joint(&self) {
        if let Some(parent) = self.parent() {
            let mut joint_transform = self.joint_transform.get();
            let changed = self
                .joint
                .borrow_mut()
                .get_transform(&mut joint_transform, false);
            self.joint_transform.set(joint_transform);

            let parent_transform = parent.handler().get_transform();

            let handler = self.handler();
            handler.set_transform(parent_transform * joint_transform);

            if changed {
                self.set_dirty_bounding_sphere(true);

                if handler.joint_changed() {
                    Self::joints_changed_below(self);
                }
            }
        }
    }

    fn joints_changed_below(instance: &EngineInstance) {
        let mut child = instance.first_child();
        while let Some(current) = child {
            if current.handler().joint_changed() {
                Self::joints_changed_below(&current);
            }
            child = current.next();
        }
    }
}

fn min(left: f32, right: f32) -> f32 {
    if right < left { right } else { left }
}

fn max(left: f32, right: f32) -> f32 {
    if left < right { right } else { left }
}

pub struct ChildWalk {
    parent: EngineInstanceRef,
    recurse: bool,
    current: Option<EngineInstanceRef>,
    started: bool,
}

impl ChildWalk {
    fn new(parent: EngineInstanceRef, recurse: bool) -> ChildWalk {
        ChildWalk {
            parent,
            recurse,
            current: None,
            started: false,
        }
    }

    fn move_next(&mut self) -> bool {
        if !self.started {
            self.started = true;
            self.current = self.parent.first_child();
            return self.current.is_some();
        }
        let Some(current) = self.current.clone() else {
            return false;
        };
        if !self.recurse {
            self.current = current.next();
            return self.current.is_some();
        }
        if let Some(first_child) = current.first_child() {
            self.current = Some(first_child);
            return true;
        }
        let mut step = Some(current);
        loop {
            let Some(at) = step else {
                break;
            };
            if let Some(next) = at.next() {
                self.current = Some(next);
                return true;
            }
            step = at.parent();
            if step
                .as_ref()
                .is_some_and(|step| Rc::ptr_eq(step, &self.parent))
            {
                break;
            }
        }
        self.current = None;
        false
    }
}

impl Iterator for ChildWalk {
    type Item = EngineInstanceRef;

    fn next(&mut self) -> Option<EngineInstanceRef> {
        if self.move_next() {
            self.current.clone()
        } else {
            None
        }
    }
}

#[derive(Clone)]
pub(crate) struct InstanceKey(pub EngineInstanceRef);

impl PartialEq for InstanceKey {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for InstanceKey {}

impl Hash for InstanceKey {
    fn hash<H: Hasher>(&self, state: &mut H) {
        std::ptr::hash(Rc::as_ptr(&self.0), state);
    }
}
