use crate::bases::RoomObject;
use crate::bases::ThornScene;
use crate::common::ArchetypeClientRoot;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::scene::EngineArchetype;
use liberty_engine::scene::EngineInstance;
use liberty_game::LinkedList;
use liberty_game::common::ThornRenderType;
use liberty_thorn::LightRgb;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub type SupportObjectList = LinkedList<Rc<dyn SupportObject>>;

thread_local! {
    static SUPPORT_OBJECT_OBJECTS: RefCell<Option<Rc<SupportObjectList>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct SupportObjectBase {
    pub skip_update: Cell<bool>,
    pub owner_room: Option<Rc<RoomObject>>,
    pub scene: RefCell<Option<Rc<ThornScene>>>,
    pub ambient_lit: Cell<bool>,
    pub lit: Cell<bool>,
    pub fog: Cell<bool>,
    pub envmap: Cell<bool>,
    pub running_lights: Cell<bool>,
    pub light_group: Cell<u8>,
    pub sort_group: Cell<i8>,
    pub render_type: Cell<ThornRenderType>,
    pub floor_height: Cell<f32>,
    pub materials: RefCell<Vec<Option<Rc<ModelLibraries>>>>,
}

impl SupportObjectBase {
    pub fn with_static_objects<R>(
        f: impl FnOnce(&RefCell<Option<Rc<SupportObjectList>>>) -> R,
    ) -> R {
        SUPPORT_OBJECT_OBJECTS.with(f)
    }
    pub fn new(room: Option<Rc<RoomObject>>) -> Self {
        SupportObjectBase {
            owner_room: room,
            ambient_lit: Cell::new(true),
            lit: Cell::new(true),
            fog: Cell::new(true),
            ..Default::default()
        }
    }
    pub fn register(object: Rc<dyn SupportObject>) {
        Self::objects().add_last(object);
    }
    pub fn clear_all() {
        Self::objects().clear();
    }
    pub fn all() -> Rc<SupportObjectList> {
        Self::objects()
    }
    pub fn apply_lods(root: &Rc<dyn ArchetypeClientRoot>, archetype: Option<&Rc<EngineArchetype>>) {
        if let Some(archetype) = archetype {
            root.apply_lods_to(Some(archetype), None);
        }
    }
    pub fn objects() -> Rc<SupportObjectList> {
        SUPPORT_OBJECT_OBJECTS.with(|objects| {
            objects
                .borrow_mut()
                .get_or_insert_with(|| Rc::new(LinkedList::new()))
                .clone()
        })
    }
}

pub trait SupportObject: Any {
    fn support_object_base(&self) -> &SupportObjectBase;
    fn support_object_rc(&self) -> Rc<dyn SupportObject>;
    fn is_ambient_lit(&self) -> bool {
        support_object_is_ambient_lit(self)
    }
    fn set_floor_height(&self, height: f32) {
        support_object_set_floor_height(self, height)
    }
    fn get_floor_height(&self) -> f32 {
        support_object_get_floor_height(self)
    }
    fn update(&self, elapsed: f64);
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        support_object_get_instance(self)
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        support_object_draw(self, camera)
    }
    fn draw_lights(&self, camera: &Rc<dyn IRenderCamera>) {
        support_object_draw_lights(self, camera)
    }
    fn draw_effects(&self, camera: &Rc<dyn IRenderCamera>) {
        support_object_draw_effects(self, camera)
    }
    fn on_hotspot_enter(&self) {
        support_object_on_hotspot_enter(self)
    }
    fn on_hotspot_leave(&self) {
        support_object_on_hotspot_leave(self)
    }
    fn on_hotspot_click(&self) {
        support_object_on_hotspot_click(self)
    }
    fn required_owner_room(&self) -> Rc<RoomObject> {
        self.support_object_base()
            .owner_room
            .clone()
            .expect("The object belongs to no room.")
    }
    fn delete(&self) {
        support_object_delete(self)
    }
    fn get_ambient_color(&self) -> Option<LightRgb> {
        self.support_object_base()
            .scene
            .borrow()
            .as_ref()
            .map(|scene| scene.ambient)
    }
}

pub fn support_object_is_ambient_lit<This: SupportObject + ?Sized>(this: &This) -> bool {
    this.support_object_base().ambient_lit.get()
}

pub fn support_object_set_floor_height<This: SupportObject + ?Sized>(this: &This, height: f32) {
    this.support_object_base().floor_height.set(height);
}

pub fn support_object_get_floor_height<This: SupportObject + ?Sized>(this: &This) -> f32 {
    this.support_object_base().floor_height.get()
}

pub fn support_object_get_instance<This: SupportObject + ?Sized>(
    _this: &This,
) -> Option<Rc<EngineInstance>> {
    None
}

pub fn support_object_draw<This: SupportObject + ?Sized>(
    _this: &This,
    _camera: &Rc<dyn IRenderCamera>,
) {
}

pub fn support_object_draw_lights<This: SupportObject + ?Sized>(
    _this: &This,
    _camera: &Rc<dyn IRenderCamera>,
) {
}

pub fn support_object_draw_effects<This: SupportObject + ?Sized>(
    _this: &This,
    _camera: &Rc<dyn IRenderCamera>,
) {
}

pub fn support_object_on_hotspot_enter<This: SupportObject + ?Sized>(_this: &This) {}

pub fn support_object_on_hotspot_leave<This: SupportObject + ?Sized>(_this: &This) {}

pub fn support_object_on_hotspot_click<This: SupportObject + ?Sized>(_this: &This) {}

pub fn support_object_delete<This: SupportObject + ?Sized>(this: &This) {
    let base = this.support_object_base();
    let mut materials = std::mem::take(&mut *base.materials.borrow_mut());
    for material in &mut materials {
        ModelLibraryRegister::release(material);
    }
    let object = this.support_object_rc();
    let objects = SupportObjectBase::objects();
    if let Some(node) = objects.find_by(|entry| Rc::ptr_eq(entry, &object)) {
        objects.remove_node(&node);
    }
}
