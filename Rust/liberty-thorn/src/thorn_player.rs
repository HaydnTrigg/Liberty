use std::cell::{Cell, RefCell};
use std::cmp::Ordering;
use std::collections::BTreeMap;
use std::rc::Rc;

use indexmap::IndexSet;
use liberty_engine::mathematics::{Matrix3, Transform, Vector};
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::Numbers;
use liberty_platform::{Log, LogSeverity};

use crate::thorn_scene::ThornScene;
use crate::{
    ThnScript, ThnTable, ThornControl, ThornEntityRef, ThornEntityType, ThornEventRef,
    ThornEventType, ThornReader, ThornSceneEntity, ThornSetCameraEvent, ThornState,
};

const SORT_MAX: i32 = 16;

pub struct ThornPlayer {
    scene: Rc<ThornScene>,
    entities: RefCell<Vec<ThornEntityRef>>,
    events: RefCell<Vec<ThornEventRef>>,
    pending_events: RefCell<Vec<ThornEventRef>>,
    running_events: RefCell<Vec<ThornEventRef>>,
    end_times: RefCell<Vec<f32>>,
    updated_entities: RefCell<Vec<ThornEntityRef>>,
    scene_inverse: Cell<Transform>,
    update_time: Cell<u32>,
    loop_time: Cell<u32>,
    duration: Cell<u32>,
    current_time: Cell<u32>,
    looping: Cell<bool>,
    state: Cell<ThornState>,
}

struct EventGroup {
    events: Vec<ThornEventRef>,
    visited: bool,
}

impl ThornPlayer {
    pub fn new() -> ThornPlayer {
        ThornPlayer {
            scene: Rc::new(ThornScene::new()),
            entities: RefCell::new(Vec::new()),
            events: RefCell::new(Vec::new()),
            pending_events: RefCell::new(Vec::new()),
            running_events: RefCell::new(Vec::new()),
            end_times: RefCell::new(Vec::new()),
            updated_entities: RefCell::new(Vec::new()),
            scene_inverse: Cell::new(Transform::identity()),
            update_time: Cell::new(0),
            loop_time: Cell::new(0),
            duration: Cell::new(0),
            current_time: Cell::new(0),
            looping: Cell::new(false),
            state: Cell::new(ThornState::Invalid),
        }
    }

    pub fn duration(&self) -> u32 {
        self.duration.get()
    }

    pub fn set_duration(&self, duration: u32) {
        self.duration.set(duration);
    }

    pub fn current_time(&self) -> u32 {
        self.current_time.get()
    }

    pub fn looping(&self) -> bool {
        self.looping.get()
    }

    pub fn set_looping(&self, looping: bool) {
        self.looping.set(looping);
    }

    pub fn state(&self) -> ThornState {
        self.state.get()
    }

    pub fn entities(&self) -> Vec<ThornEntityRef> {
        self.entities.borrow().clone()
    }

    pub fn entity_count(&self) -> i32 {
        self.entities.borrow().len() as i32
    }

    pub fn entity(&self, index: i32) -> ThornEntityRef {
        self.entities.borrow()[index as usize].clone()
    }

    pub fn events(&self) -> Vec<ThornEventRef> {
        self.events.borrow().clone()
    }

    pub fn read(&self, bytes: Option<&[u8]>, name: &str) -> bool {
        if self.state.get() != ThornState::Invalid {
            self.reset();
        }
        let Some(bytes) = bytes else {
            return true;
        };
        if bytes.is_empty() {
            Log::error("THORN: unable to read a script file");
            return false;
        }
        let globals = match ThnScript::load(bytes) {
            Ok(globals) => globals,
            Err(message) => {
                Log::once(
                    LogSeverity::Error,
                    &format!("ThornPlayer.Read {name}"),
                    &format!("THORN: unable to read the script {name}: {message}"),
                );
                return false;
            }
        };
        self.read_script(&globals)
    }

    pub fn load_script(&self, path: &str) -> bool {
        let bytes = match FileSystem::read_all_bytes(path) {
            Ok(bytes) => bytes,
            Err(_) => return false,
        };
        self.read(Some(&bytes), path)
    }

    pub(crate) fn add_entity(&self, entity: ThornEntityRef) {
        entity.initialize();
        let r#type = entity.base().entity_type.get();
        if matches!(
            r#type,
            ThornEntityType::Compound
                | ThornEntityType::Deformable
                | ThornEntityType::SubScene
                | ThornEntityType::ParticleSystem
        ) {
            self.updated_entities.borrow_mut().push(entity.clone());
        } else if let Some(scene) = entity.downcast_ref::<ThornSceneEntity>()
            && r#type == ThornEntityType::Scene
        {
            self.scene.front_axis.set(scene.properties.get().front_axis);
            self.scene.up_axis.set(scene.properties.get().up_axis);
        }

        entity.base().set_scene(Some(self.scene.clone()));
        entity.base().set_index(self.entities.borrow().len() as i32);
        self.entities.borrow_mut().push(entity);

        if self.state.get() == ThornState::Invalid {
            self.state.set(ThornState::Ready);
        }
    }

    pub(crate) fn add_event(&self, script_event: ThornEventRef) {
        let base = script_event.base();
        if base.target().is_none()
            && matches!(
                base.event_type(),
                ThornEventType::SetCamera
                    | ThornEventType::StartPathAnimation
                    | ThornEventType::AttachEntity
                    | ThornEventType::ConnectHardpoints
                    | ThornEventType::StartIK
            )
        {
            return;
        }

        base.set_scene(Some(self.scene.clone()));
        base.set_end_time_value(
            base.event_time
                .get()
                .wrapping_add(base.duration.get() as u32) as i32,
        );
        let mut events = self.events.borrow_mut();
        let mut place = 0;
        while place < events.len()
            && !(events[place].base().event_time.get() > base.event_time.get())
        {
            place += 1;
        }
        events.insert(place, script_event.clone());
    }

    pub fn start(&self, start_time: u32) {
        match self.state.get() {
            ThornState::Ready | ThornState::Stopped | ThornState::Complete => {
                self.current_time.set(0);
                self.reset_pending();
            }
            ThornState::Looping => {
                self.reset_pending();
            }
            _ => {}
        }

        if self.looping.get() {
            self.state.set(ThornState::Looping);
            self.update(start_time.wrapping_sub(self.loop_time.get()) as i32);
        } else {
            self.state.set(ThornState::Playing);
            self.update(start_time as i32);
        }
    }

    pub fn stop(&self) {
        self.current_time.set(0);
        self.reset_pending();
        if self.state.get() == ThornState::Looping {
            self.loop_time.set(0);
        }
        self.stop_events();
        self.state.set(ThornState::Stopped);
    }

    pub fn update(&self, delta_time: i32) {
        let mut time = self.current_time.get().wrapping_add(delta_time as u32) as i32;

        if delta_time < 0 {
            if time < 0 {
                time = 0;
            }
            self.stop_events();
            self.current_time.set(0);
            self.reset_pending();
        }

        self.update_time.set(time as u32);

        let state = self.state.get();
        if time as u32 >= self.current_time.get()
            && state >= ThornState::Playing
            && state <= ThornState::Looping
        {
            self.start_events(self.current_time.get(), time as u32);
            loop {
                let first = self.end_times.borrow().first().copied();
                let Some(first) = first else {
                    break;
                };
                if first.partial_cmp(&(time as f32)) != Some(Ordering::Less) {
                    break;
                }
                self.update_events(Numbers::truncate_to_int(first as f64) as u32);
                self.end_times.borrow_mut().remove(0);
            }

            self.update_events(time as u32);

            if self.current_time.get() > 0 {
                self.update_entities(self.current_time.get());
            }

            if time as u32 > self.duration.get() {
                if self.looping.get() {
                    self.stop();
                    self.loop_time.set(self.current_time.get());
                    self.start(self.loop_time.get());
                    return;
                }
                self.stop_events();
                self.state.set(ThornState::Complete);
            }
        }
    }

    fn reset(&self) {
        self.stop_events();
        self.updated_entities.borrow_mut().clear();
        self.pending_events.borrow_mut().clear();
        self.events.borrow_mut().clear();
        self.entities.borrow_mut().clear();
        self.duration.set(0);
        self.state.set(ThornState::Invalid);
    }

    fn read_script(&self, globals: &Rc<ThnTable>) -> bool {
        let Some(duration) = ThornReader::read(globals, self) else {
            return false;
        };
        self.state.set(ThornState::Ready);
        self.duration.set(duration);
        sort_events(&mut self.events.borrow_mut(), |left, right| {
            left.base().event_time.get() < right.base().event_time.get()
        });
        let entities = self.entities();
        let monitors: Vec<&ThornEntityRef> = entities
            .iter()
            .filter(|entity| entity.base().entity_type.get() == ThornEntityType::Monitor)
            .collect();
        let cameras: Vec<&ThornEntityRef> = entities
            .iter()
            .filter(|entity| entity.base().entity_type.get() == ThornEntityType::Camera)
            .collect();
        if monitors.len() == 1
            && cameras.len() == 1
            && !self
                .events
                .borrow()
                .iter()
                .any(|script_event| script_event.base().event_type() == ThornEventType::SetCamera)
        {
            self.add_event(Rc::new(ThornSetCameraEvent::new(
                monitors[0].clone(),
                Some(cameras[0].clone()),
            )));
        }
        true
    }

    fn reset_pending(&self) {
        let events = self.events.borrow().clone();
        let mut pending = self.pending_events.borrow_mut();
        pending.clear();
        pending.extend(events);
    }

    fn start_events(&self, start_time: u32, end_time: u32) {
        let pending = self.pending_events.borrow().clone();
        let mut first = 0;
        while first < pending.len() && pending[first].base().event_time.get() < start_time {
            first += 1;
        }
        if first < pending.len() && pending[first].base().event_time.get() <= end_time {
            let mut last = first;
            while last < pending.len() && pending[last].base().event_time.get() <= end_time {
                last += 1;
            }
            self.start_event_range(first, last);
            self.pending_events.borrow_mut().drain(first..last);
        }
    }

    fn start_event_range(&self, first: usize, last: usize) {
        let mut updated: IndexSet<u32> = IndexSet::new();
        for index in first..last {
            let script_event = self.pending_events.borrow()[index].clone();
            let event_time = script_event.base().event_time.get();

            loop {
                let first_end = self.end_times.borrow().first().copied();
                let Some(first_end) = first_end else {
                    break;
                };
                if (first_end as f64).partial_cmp(&(event_time as f64)) != Some(Ordering::Less) {
                    break;
                }
                let time = Numbers::truncate_to_int(first_end as f64) as u32;
                self.update_events(time);
                updated.insert(time);
                self.end_times.borrow_mut().remove(0);
            }

            if updated.insert(event_time) {
                self.update_events(event_time);
            }

            let event_type = script_event.base().event_type();
            if event_type > ThornEventType::Undefined && event_type < ThornEventType::Last {
                if script_event.clone().start(self.update_time.get()) {
                    self.running_events.borrow_mut().push(script_event.clone());
                    if script_event.base().end_time() >= 0 {
                        let end = script_event.base().end_time() as f32;
                        let mut end_times = self.end_times.borrow_mut();
                        end_times.retain(|&time| time != end);
                        end_times.push(end);
                        end_times.sort_by(|left, right| left.total_cmp(right));
                    }
                }
            } else {
                Log::warning(&format!(
                    "Start attempted on event with unknown event type {}.",
                    event_type.0
                ));
            }

            self.order_running_events();
        }
    }

    fn order_running_events(&self) {
        let mut groups: BTreeMap<i32, RefCell<EventGroup>> = BTreeMap::new();
        for script_event in self.running_events.borrow().iter() {
            groups
                .entry(script_event.base().entity_index())
                .or_insert_with(|| {
                    RefCell::new(EventGroup {
                        events: Vec::new(),
                        visited: false,
                    })
                })
                .borrow_mut()
                .events
                .push(script_event.clone());
        }

        let mut list: Vec<ThornEventRef> = Vec::new();
        for group in groups.values() {
            add_group(&groups, group, &mut list);
        }
        *self.running_events.borrow_mut() = list;
    }

    fn update_entities(&self, time: u32) {
        let updated_entities = self.updated_entities.borrow().clone();
        for entity in updated_entities {
            let control = entity.base().control();
            match entity.base().entity_type.get() {
                ThornEntityType::Compound | ThornEntityType::Deformable => {
                    if let Some(control) = control {
                        control.update(time.wrapping_sub(self.current_time.get()));
                    }
                }
                ThornEntityType::SubScene => {
                    if let Some(control) = control {
                        control.update_script(time.wrapping_sub(self.current_time.get()) as i32);
                    }
                }
                ThornEntityType::ParticleSystem => {
                    if let Some(control) = control {
                        control.update_particle_system(time.wrapping_sub(self.current_time.get()));
                    }
                }
                _ => {}
            }
        }
        self.current_time.set(time);
    }

    fn update_events(&self, time: u32) {
        self.update_entities(time);

        let mut index = 0;
        loop {
            let script_event = self.running_events.borrow().get(index).cloned();
            let Some(script_event) = script_event else {
                break;
            };
            if !script_event.clone().update(time) {
                script_event.stop();
                self.running_events.borrow_mut().remove(index);
            } else {
                index += 1;
            }
        }
    }

    fn stop_events(&self) {
        self.end_times.borrow_mut().clear();
        loop {
            let script_event = self.running_events.borrow().first().cloned();
            let Some(script_event) = script_event else {
                break;
            };
            script_event.stop();
            self.running_events.borrow_mut().remove(0);
        }
    }
}

impl Default for ThornPlayer {
    fn default() -> ThornPlayer {
        ThornPlayer::new()
    }
}

impl ThornControl for ThornPlayer {
    fn set_position(&self, position: Vector) {
        let old_inverse = self.scene_inverse.get();
        let mut transform = self.scene.transform.get();
        transform.translation = position;
        self.scene.transform.set(transform);
        self.scene_inverse.set(self.scene.transform.get().inverse());

        for entity in self.entities() {
            if let Some(control) = entity.base().control() {
                entity.set_position(old_inverse * control.get_position(Vector::default()));
            }
        }
    }

    fn set_orientation(&self, orientation: Matrix3) {
        let old_inverse = self.scene_inverse.get();
        let mut transform = self.scene.transform.get();
        transform.orientation = orientation;
        self.scene.transform.set(transform);
        self.scene_inverse.set(self.scene.transform.get().inverse());

        for entity in self.entities() {
            if let Some(control) = entity.base().control() {
                let entity_position = control.get_position(Vector::default());
                let entity_orientation = control.get_orientation(Matrix3::identity());
                entity.set_position(old_inverse * entity_position);
                entity.set_orientation(old_inverse.orientation * entity_orientation);
            }
        }
    }

    fn get_position(&self, _position: Vector) -> Vector {
        self.scene.transform.get().translation
    }

    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.scene.transform.get().orientation
    }

    fn start_script(&self, start_time: u32) -> bool {
        self.start(start_time);
        true
    }

    fn update_script(&self, delta_time: i32) {
        self.update(delta_time);
    }

    fn stop_script(&self) {
        self.stop();
    }
}

fn add_group(
    groups: &BTreeMap<i32, RefCell<EventGroup>>,
    group: &RefCell<EventGroup>,
    list: &mut Vec<ThornEventRef>,
) {
    let events = {
        let mut group = group.borrow_mut();
        if group.visited {
            return;
        }
        group.visited = true;

        sort_events(&mut group.events, |left, right| {
            left.base().event_type() < right.base().event_type()
        });
        group.events.clone()
    };
    for script_event in events {
        if let Some(target) = script_event.base().target()
            && let Some(target_group) = groups.get(&target.base().index())
        {
            add_group(groups, target_group, list);
        }
        list.push(script_event);
    }
}

fn sort_events(list: &mut [ThornEventRef], less: fn(&ThornEventRef, &ThornEventRef) -> bool) {
    if list.is_empty() {
        return;
    }

    let first: i32 = 0;
    let last = list.len() as i32;
    if SORT_MAX < last - first {
        quick_sort(list, first, last, less);
    }

    let mut next = first + 1;
    while next != last {
        let value = list[next as usize].clone();
        let mut hole = next;
        while hole != first && less(&value, &list[(hole - 1) as usize]) {
            list[hole as usize] = list[(hole - 1) as usize].clone();
            hole -= 1;
        }
        list[hole as usize] = value;
        next += 1;
    }
}

fn quick_sort(
    list: &mut [ThornEventRef],
    mut first: i32,
    mut last: i32,
    less: fn(&ThornEventRef, &ThornEventRef) -> bool,
) {
    while SORT_MAX < last - first {
        let pivot = median(
            &list[first as usize],
            &list[(first + (last - first) / 2) as usize],
            &list[(last - 1) as usize],
            less,
        )
        .clone();
        let middle = partition(list, first, last, &pivot, less);
        if last - middle <= middle - first {
            quick_sort(list, middle, last, less);
            last = middle;
        } else {
            quick_sort(list, first, middle, less);
            first = middle;
        }
    }
}

fn median<'a>(
    first: &'a ThornEventRef,
    middle: &'a ThornEventRef,
    last: &'a ThornEventRef,
    less: fn(&ThornEventRef, &ThornEventRef) -> bool,
) -> &'a ThornEventRef {
    if less(first, middle) {
        return if less(middle, last) {
            middle
        } else if less(first, last) {
            last
        } else {
            first
        };
    }
    if less(first, last) {
        first
    } else if less(middle, last) {
        last
    } else {
        middle
    }
}

fn partition(
    list: &mut [ThornEventRef],
    mut first: i32,
    mut last: i32,
    pivot: &ThornEventRef,
    less: fn(&ThornEventRef, &ThornEventRef) -> bool,
) -> i32 {
    loop {
        while less(&list[first as usize], pivot) {
            first += 1;
        }
        loop {
            last -= 1;
            if !less(pivot, &list[last as usize]) {
                break;
            }
        }

        if last <= first {
            return first;
        }
        list.swap(first as usize, last as usize);
        first += 1;
    }
}
