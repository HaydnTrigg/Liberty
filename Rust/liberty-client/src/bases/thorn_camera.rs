use crate::bases::BaseCamera;
use crate::bases::RoomCamera;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScript;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Csys;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static THORN_CAMERA_TABLE: RefCell<Option<Rc<ThornCameraCameraTable>>> = RefCell::new(Default::default());
}

pub struct ThornCamera {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub table_index: Cell<i32>,
}

impl ThornCamera {
    pub const MAX_CAMERAS: i32 = 256;
    pub const LOWEST_PRIORITY: i32 = -256;
    pub fn with_static_table<R>(
        f: impl FnOnce(&RefCell<Option<Rc<ThornCameraCameraTable>>>) -> R,
    ) -> R {
        THORN_CAMERA_TABLE.with(f)
    }
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            table_index: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create(&self, camera: Option<&Rc<BaseCamera>>, priority: i32, may_be_active: bool) {
        self.table_index
            .set(ThornCamera::table().add(priority, camera.cloned(), may_be_active));
    }
    pub fn table() -> Rc<ThornCameraCameraTable> {
        THORN_CAMERA_TABLE.with(|table| {
            table
                .borrow_mut()
                .get_or_insert_with(ThornCameraCameraTable::new)
                .clone()
        })
    }
}

impl ThornComponent for ThornCamera {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        let table_index = self.table_index.get();
        if table_index != -1 {
            ThornCamera::table().remove(table_index);
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        None
    }
}

impl ThornControl for ThornCamera {
    fn set_position(&self, position: Vector) {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return;
        }
        ThornCamera::table().set_position(
            table_index,
            self.base.scene_frame.transform_from_frame(position),
        );
    }
    fn set_orientation(&self, orientation: Matrix3) {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return;
        }
        ThornCamera::table().set_orientation(
            table_index,
            self.base
                .scene_frame
                .transform_from_frame_orientation(orientation),
        );
    }
    fn get_position(&self, position: Vector) -> Vector {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return position;
        }
        self.base.scene_frame.transform_to_frame(
            ThornCamera::table().entries[table_index as usize]
                .position
                .get(),
        )
    }
    fn get_orientation(&self, orientation: Matrix3) -> Matrix3 {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return orientation;
        }
        self.base.scene_frame.transform_to_frame_orientation(
            ThornCamera::table().entries[table_index as usize]
                .orientation
                .get(),
        )
    }
    fn set_horizontal_fov(&self, fov: f32) {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return;
        }
        ThornCamera::table().set_fov(table_index, fov);
    }
    fn set_near_plane_distance(&self, distance: f32) {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return;
        }
        ThornCamera::table().set_near_plane(table_index, distance);
    }
    fn set_far_plane_distance(&self, distance: f32) {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return;
        }
        ThornCamera::table().set_far_plane(table_index, distance);
    }
    fn get_horizontal_fov(&self, fov: f32) -> f32 {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return fov;
        }
        ThornCamera::table().entries[table_index as usize].fov.get()
    }
    fn get_near_plane_distance(&self, distance: f32) -> f32 {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return distance;
        }
        ThornCamera::table().entries[table_index as usize]
            .near_plane
            .get()
    }
    fn get_far_plane_distance(&self, distance: f32) -> f32 {
        let table_index = self.table_index.get();
        if table_index == -1 {
            return distance;
        }
        ThornCamera::table().entries[table_index as usize]
            .far_plane
            .get()
    }
}

pub struct ThornCameraCameraTableEntry {
    pub this: Weak<Self>,
    pub camera: RefCell<Option<Rc<BaseCamera>>>,
    pub position: Cell<Vector>,
    pub orientation: Cell<Matrix3>,
    pub fov: Cell<f32>,
    pub near_plane: Cell<f32>,
    pub far_plane: Cell<f32>,
}

impl ThornCameraCameraTableEntry {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            camera: RefCell::new(None),
            position: Cell::new(Vector::default()),
            orientation: Cell::new(Matrix3::default()),
            fov: Cell::new(0.0),
            near_plane: Cell::new(0.0),
            far_plane: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn reset(&self) {
        *self.camera.borrow_mut() = None;
        self.position.set(Vector::new(0.0, 0.0, 0.0));
        self.orientation.set(Matrix3::identity());
        self.fov.set(35.0);
        self.near_plane.set(0.25);
        self.far_plane.set(1000000.0);
    }
    pub fn camera(&self) -> Rc<BaseCamera> {
        self.camera
            .borrow()
            .clone()
            .expect("The script camera has no room camera.")
    }
    pub fn set_camera(&self, value: Option<Rc<BaseCamera>>) {
        *self.camera.borrow_mut() = value;
    }
}

#[derive(Default)]
pub struct ThornCameraCameraTable {
    pub this: Weak<Self>,
    pub entries: Vec<Rc<ThornCameraCameraTableEntry>>,
    pub priority: RefCell<Vec<i32>>,
    pub may_be_active: RefCell<Vec<bool>>,
    pub used: RefCell<Vec<bool>>,
    pub active_index: Cell<i32>,
}

impl ThornCameraCameraTable {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let entries: Vec<Rc<ThornCameraCameraTableEntry>> = (0..ThornCamera::MAX_CAMERAS)
                .map(|_| ThornCameraCameraTableEntry::new())
                .collect();
            for entry in &entries {
                entry.reset();
            }
            Self {
                this: this.clone(),
                entries,
                priority: RefCell::new(vec![-1; ThornCamera::MAX_CAMERAS as usize]),
                may_be_active: RefCell::new(vec![false; ThornCamera::MAX_CAMERAS as usize]),
                used: RefCell::new(vec![false; ThornCamera::MAX_CAMERAS as usize]),
                active_index: Cell::new(-1),
            }
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add(
        &self,
        camera_priority: i32,
        base_camera: Option<Rc<BaseCamera>>,
        may_be_active: bool,
    ) -> i32 {
        let mut entry_index = 0;
        while entry_index < ThornCamera::MAX_CAMERAS && self.used.borrow()[entry_index as usize] {
            entry_index += 1;
        }
        if entry_index == ThornCamera::MAX_CAMERAS {
            return -1;
        }

        let index = entry_index as usize;
        self.entries[index].reset();
        self.entries[index].set_camera(base_camera);
        self.priority.borrow_mut()[index] = camera_priority;
        self.may_be_active.borrow_mut()[index] = may_be_active;
        self.used.borrow_mut()[index] = true;

        let active_index = self.active_index.get();
        let highest = if active_index != -1 {
            self.priority.borrow()[active_index as usize]
        } else {
            ThornCamera::LOWEST_PRIORITY
        };
        if may_be_active && camera_priority > highest {
            self.active_index.set(entry_index);
        }
        entry_index
    }
    pub fn remove(&self, index: i32) {
        let was_active = index == self.active_index.get();

        self.entries[index as usize].reset();
        self.priority.borrow_mut()[index as usize] = -1;
        self.may_be_active.borrow_mut()[index as usize] = false;
        self.used.borrow_mut()[index as usize] = false;

        if !was_active {
            return;
        }

        let mut highest = ThornCamera::LOWEST_PRIORITY;
        let mut next = -1;
        for entry_index in 0..ThornCamera::MAX_CAMERAS as usize {
            let priority = self.priority.borrow()[entry_index];
            if self.used.borrow()[entry_index]
                && self.may_be_active.borrow()[entry_index]
                && priority > highest
            {
                highest = priority;
                next = entry_index as i32;
            }
        }

        self.active_index.set(next);
        if next != -1 {
            let entry = &self.entries[next as usize];
            RoomCamera::set_position(&entry.camera(), entry.position.get());
            RoomCamera::set_orientation(&entry.camera(), entry.orientation.get());
            RoomCamera::set_fov(&entry.camera(), entry.fov.get());
            RoomCamera::set_z_near(&entry.camera(), entry.near_plane.get());
            RoomCamera::set_z_far(&entry.camera(), entry.far_plane.get());
        }
    }
    pub fn set_position(&self, index: i32, position: Vector) {
        let entry = &self.entries[index as usize];
        entry.position.set(position);
        if index == self.active_index.get() {
            RoomCamera::set_position(&entry.camera(), position);
        }
    }
    pub fn set_orientation(&self, index: i32, orientation: Matrix3) {
        let entry = &self.entries[index as usize];
        entry.orientation.set(orientation);
        if index == self.active_index.get() {
            RoomCamera::set_orientation(&entry.camera(), orientation);
        }
    }
    pub fn set_fov(&self, index: i32, fov: f32) {
        let entry = &self.entries[index as usize];
        entry.fov.set(fov);
        if index == self.active_index.get() {
            RoomCamera::set_fov(&entry.camera(), fov);
        }
    }
    pub fn set_near_plane(&self, index: i32, near_plane: f32) {
        let entry = &self.entries[index as usize];
        entry.near_plane.set(near_plane);
        if index == self.active_index.get() {
            RoomCamera::set_z_near(&entry.camera(), near_plane);
        }
    }
    pub fn set_far_plane(&self, index: i32, far_plane: f32) {
        let entry = &self.entries[index as usize];
        entry.far_plane.set(far_plane);
        if index == self.active_index.get() {
            RoomCamera::set_z_far(&entry.camera(), far_plane);
        }
    }
}
