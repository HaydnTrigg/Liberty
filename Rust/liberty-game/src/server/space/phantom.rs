use crate::common::GameObject;
use crate::common::ObjectId;
use crate::common::ObjectTypeSet;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemIPhantomCallback;
use crate::common::PhysicsSystemPhantom;
use crate::common::PhysicsSystemPhantomParameters;
use crate::common::SystemId;
use crate::server::ServerModule;
use crate::server::StarSystem;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct Phantom;

impl Phantom {
    pub fn create(
        system: SystemId,
        radius: f32,
        position: Vector,
        types: ObjectTypeSet,
        phantom: &mut Option<Rc<PhantomListener>>,
    ) {
        let module = ServerModule::current();
        if module.phantoms_updating.get() {
            return;
        }
        if radius <= 0.0 || !system.is_valid() {
            return;
        }

        let listener = PhantomListener::new();
        let parameters = PhysicsSystemPhantomParameters::new();
        parameters.position.set(position);
        parameters.system.set(system);
        parameters.unmovable.set(true);
        *parameters.callback.borrow_mut() = Some(listener.clone());
        listener.types.set(types);
        listener.system.set(system);
        let mut handle = listener.physics_handle.borrow().clone();
        PhysicsSystem::create_phantom(&parameters, radius, &mut handle);
        *listener.physics_handle.borrow_mut() = handle;
        *phantom = Some(listener.clone());
        module.phantoms.borrow_mut().push(listener);
    }
    pub fn destroy(phantom: Option<&Rc<PhantomListener>>) {
        let module = ServerModule::current();
        if module.phantoms_updating.get() {
            return;
        }

        let index = SpaceObjects::find_phantom(phantom);
        if index < 0 {
            return;
        }

        let handle = module.phantoms.borrow()[index as usize]
            .physics_handle
            .borrow()
            .clone();
        PhysicsSystem::destroy_phantom(handle.as_ref());
        module.phantoms.borrow_mut().remove(index as usize);
    }
    pub fn set_active(phantom: Option<&Rc<PhantomListener>>, active: bool) {
        let module = ServerModule::current();
        if module.phantoms_updating.get() {
            return;
        }

        let index = SpaceObjects::find_phantom(phantom);
        if index < 0 {
            return;
        }
        let handle = module.phantoms.borrow()[index as usize]
            .physics_handle
            .borrow()
            .clone();
        PhysicsSystem::set_phantom_collision_state(handle.as_ref(), active);
    }
}

#[derive(Default)]
pub struct PhantomListener {
    pub this: Weak<Self>,
    pub entered: RefCell<Vec<ObjectId>>,
    pub left: RefCell<Vec<ObjectId>>,
    pub types: Cell<ObjectTypeSet>,
    pub physics_handle: RefCell<Option<Rc<PhysicsSystemPhantom>>>,
    pub system: Cell<SystemId>,
}

impl PhantomListener {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            entered: RefCell::new(Default::default()),
            left: RefCell::new(Default::default()),
            types: Cell::new(Default::default()),
            physics_handle: RefCell::new(Default::default()),
            system: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl PhysicsSystemIPhantomCallback for PhantomListener {
    fn enter(&self, object: &Rc<dyn GameObject>) {
        if let Some(simple) = StarSystem::as_simple_object(object)
            && self.types.get().contains(simple.get_object_type())
        {
            self.entered.borrow_mut().push(simple.get_id());
        }
    }
    fn leave(&self, object: &Rc<dyn GameObject>) {
        if let Some(simple) = StarSystem::as_simple_object(object)
            && self.types.get().contains(simple.get_object_type())
        {
            self.left.borrow_mut().push(simple.get_id());
        }
    }
}
