use crate::common::EffectArchetype;
use crate::common::EngineCameraBase;
use crate::common::VisualEffectArchetype;
use crate::flight::ClientGameObject;
use crate::flight::EffectLink;
use crate::flight::EffectSystem;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::DestroyedHandler;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::BaseWatcher;
use liberty_game::common::GameObjectSlotTrait;
use liberty_game::common::SpaceObject;
use liberty_game::common::Watcher;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct EffectBase {
    pub look: RefCell<Option<Rc<VisualEffectArchetype>>>,
    pub shown_this_frame: Cell<bool>,
    pub stopped: Cell<bool>,
    pub priority: Cell<f32>,
    pub transform: Cell<Transform>,
    pub attached_instance: RefCell<Option<Rc<EngineInstance>>>,
    pub owner: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub velocity: Cell<Vector>,
    pub reference_count: Cell<i32>,
    pub kind: Cell<EffectType>,
    pub link: Rc<EffectLink>,
    attached_instance_destroyed: RefCell<Option<DestroyedHandler>>,
}

impl EffectBase {
    pub fn new(kind: EffectType) -> Self {
        Self {
            look: RefCell::new(None),
            shown_this_frame: Cell::new(false),
            stopped: Cell::new(false),
            priority: Cell::new(1.0),
            transform: Cell::new(Transform::identity()),
            attached_instance: RefCell::new(None),
            owner: Watcher::new(None),
            velocity: Cell::new(Vector::default()),
            reference_count: Cell::new(1),
            kind: Cell::new(kind),
            link: EffectLink::new(),
            attached_instance_destroyed: RefCell::new(None),
        }
    }
}

pub trait Effect: Any {
    fn effect_base(&self) -> &EffectBase;
    fn effect_rc(&self) -> Rc<dyn Effect>;
    fn get_sphere(&self, center: &mut Vector) -> f32;
    fn is_active(&self) -> bool;
    fn update_visibility(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool;
    fn update(&self, seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool;
    fn draw(&self, camera: &Rc<dyn IRenderCamera>);
    fn show(&self) {
        self.effect_base().shown_this_frame.set(true);
        self.add_to_kind_list();
    }
    fn set_transform(&self, transform: Transform) {
        self.effect_base().transform.set(transform);
    }
    fn set_velocity(&self, velocity: Vector) {
        self.effect_base().velocity.set(velocity);
    }
    fn attached_instance(&self) -> Option<Rc<EngineInstance>> {
        self.effect_base().attached_instance.borrow().clone()
    }
    fn set_attached_instance(&self, value: Option<Rc<EngineInstance>>) {
        *self.effect_base().attached_instance.borrow_mut() = value;
    }
    fn delete(&self) {
        effect_delete(self)
    }
    fn add_reference(&self) {
        let base = self.effect_base();
        base.reference_count.set(base.reference_count.get() + 1);
    }
    fn release(&self) {
        let base = self.effect_base();
        let left = base.reference_count.get() - 1;
        base.reference_count.set(left);
        if left <= 0 {
            self.delete();
        }
    }
    fn start_effect(&self, archetype: Option<&Rc<EffectArchetype>>) -> bool {
        effect_start_effect(self, archetype)
    }
    fn add_to_kind_list(&self) {
        let base = self.effect_base();
        if base.link.effect.borrow().is_none() && !base.stopped.get() {
            *base.link.effect.borrow_mut() = Some(self.effect_rc());
            EffectSystem::list(base.kind.get()).append(Some(base.link.clone()));
            self.add_reference();
        }
    }
    fn visible(&self, camera: &Rc<dyn IRenderCamera>) -> bool {
        let mut center = Vector::default();
        let radius = self.get_sphere(&mut center);
        let view = camera.inverse_transform().rotate_translate(center);
        camera.object_visibility(view, radius) >= Visibility::PartiallyVisible
    }
    fn stop(&self) {
        effect_stop(self)
    }
    fn stop_own(&self) {
        self.add_to_kind_list();
        self.detach();
        self.effect_base().stopped.set(true);
    }
    fn set_strength(&self, strength: f32) {
        effect_set_strength(self, strength)
    }
    fn attach(
        &self,
        object: Option<&Rc<dyn SpaceObject>>,
        engine_instance: Option<&Rc<EngineInstance>>,
        transform: Transform,
    ) {
        let base = self.effect_base();
        base.owner.copy_from(object);
        self.set_attached_instance_engine_instance(engine_instance);
        base.transform.set(transform);
        base.velocity.set(Vector::new(0.0, 0.0, 0.0));
    }
    fn set_owner(&self, object: Option<&Rc<dyn ClientGameObject>>) {
        let object = object.map(|object| object.clone() as Rc<dyn SpaceObject>);
        self.effect_base().owner.set_t(object.as_ref());
    }
    fn detach(&self) {
        let base = self.effect_base();
        let Some(attached_instance) = self.attached_instance() else {
            return;
        };
        if base.owner.get().is_none() {
            self.set_attached_instance_engine_instance(None);
            self.stop_own();
            return;
        }

        match attached_instance.owner() {
            Some(object) => base.velocity.set(object.get_velocity()),
            None => base.velocity.set(Vector::new(0.0, 0.0, 0.0)),
        }
        let world = self.get_world_transform();
        self.set_attached_instance_engine_instance(None);
        base.transform.set(world);
    }
    fn get_world_transform_world(&self, world: &mut Transform) {
        *world = self.get_world_transform();
    }
    fn get_world_transform(&self) -> Transform {
        let base = self.effect_base();
        if base.owner.get().is_some()
            && let Some(attached_instance) = self.attached_instance()
        {
            return attached_instance.transform() * base.transform.get();
        }
        base.transform.get()
    }
    fn set_attached_instance_engine_instance(&self, instance: Option<&Rc<EngineInstance>>) {
        if let Some(attached_instance) = self.attached_instance() {
            attached_instance.remove_destroyed(&self.attached_instance_destroyed_handler());
        }
        self.set_attached_instance(EngineInstance::live(instance));
        if let Some(attached_instance) = self.attached_instance() {
            attached_instance.add_destroyed(self.attached_instance_destroyed_handler());
        }
    }
    fn attached_instance_destroyed_handler(&self) -> DestroyedHandler {
        let base = self.effect_base();
        if let Some(handler) = base.attached_instance_destroyed.borrow().as_ref() {
            return handler.clone();
        }
        let effect = Rc::downgrade(&self.effect_rc());
        let handler: DestroyedHandler = Rc::new(move |instance: &Rc<EngineInstance>| {
            if let Some(effect) = effect.upgrade() {
                effect.attached_instance_destroyed(instance);
            }
        });
        *base.attached_instance_destroyed.borrow_mut() = Some(handler.clone());
        handler
    }
    fn attached_instance_destroyed(&self, _instance: &Rc<EngineInstance>) {
        let base = self.effect_base();
        if base.owner.get().is_none() {
            base.stopped.set(true);
        }
        base.transform.set(self.get_world_transform());
        base.velocity.set(Vector::new(0.0, 0.0, 0.0));
        self.set_attached_instance(None);
    }
}

pub(crate) fn effect_in_view(camera: &Rc<dyn IRenderCamera>, view: Vector, radius: f32) -> bool {
    let engine_camera = EngineCameraBase::from_render_camera(camera);
    let base = engine_camera.engine_camera_base();
    let right = base.right.get();
    let top = base.top.get();
    radius >= view.x.abs() * right.x + view.z * right.z
        && radius >= view.y.abs() * top.y + view.z * top.z
}

pub fn effect_delete<This: Effect + ?Sized>(this: &This) {
    this.effect_base().owner.delete();
    this.set_attached_instance_engine_instance(None);
}

pub fn effect_start_effect<This: Effect + ?Sized>(
    this: &This,
    archetype: Option<&Rc<EffectArchetype>>,
) -> bool {
    if let Some(archetype) = archetype {
        let base = this.effect_base();
        if base.kind.get() == EffectType::None {
            base.kind.set(archetype.effect_type.get());
        }
        if let Some(effect_type) = EffectTypes::get(base.kind.get()) {
            base.priority.set(effect_type.priority.get());
        }
    }
    true
}

pub fn effect_stop<This: Effect + ?Sized>(this: &This) {
    this.stop_own();
}

pub fn effect_set_strength<This: Effect + ?Sized>(_this: &This, _strength: f32) {}
