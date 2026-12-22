use crate::flight::CurrentSystem;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemRayHit;
use liberty_game::common::Ship;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PickResult {
    pub this: Weak<Self>,
    pub object: RefCell<Option<Rc<dyn GameObject>>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub distance: Cell<f32>,
}

impl PickResult {
    pub const PICK_RANGE: f32 = 10000000.0;
    pub const MAX_HITS: i32 = 8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            object: RefCell::new(Default::default()),
            instance: RefCell::new(Default::default()),
            distance: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn pick_screen(
        camera: Option<&Rc<dyn IRenderCamera>>,
        x: f32,
        y: f32,
        ignore: Option<&Rc<dyn GameObject>>,
        skip_cloaked: bool,
    ) -> Rc<PickResult> {
        let camera = camera.expect("Value cannot be null. (Parameter 'camera')");
        let mut direction = Vector::default();
        camera.screen_to_point(&mut direction, x, y);
        direction *= Self::PICK_RANGE / direction.magnitude();
        Self::pick_ray(camera, direction + camera.position(), ignore, skip_cloaked)
    }
    pub fn pick_ray(
        camera: &Rc<dyn IRenderCamera>,
        end: Vector,
        ignore: Option<&Rc<dyn GameObject>>,
        skip_cloaked: bool,
    ) -> Rc<PickResult> {
        let result = Self::new();
        let ignored = |object: Option<&Rc<dyn GameObject>>| match (object, ignore) {
            (Some(object), Some(ignore)) => Rc::ptr_eq(object, ignore),
            (None, None) => true,
            _ => false,
        };
        let hits: Vec<Rc<PhysicsSystemRayHit>> = (0..Self::MAX_HITS)
            .map(|_| PhysicsSystemRayHit::new())
            .collect();
        let count = PhysicsSystem::find_ray_collisions(
            CurrentSystem::get_id(),
            camera.position(),
            end,
            &hits,
        );
        for hit in hits.iter().take(count as usize) {
            if ignored(hit.object.borrow().as_ref()) {
                continue;
            }
            let hit_object = hit.required_object();
            let root = Hierarchy::get_root(&hit_object);
            if ignored(root.as_ref()) {
                continue;
            }
            if hit_object.is_shield_part(hit.part.get()) {
                continue;
            }
            if skip_cloaked {
                let ship = root.as_ref().and_then(<dyn GameObject>::downcast::<Ship>);
                if ship.is_some_and(|ship| ship.is_cloaked()) {
                    continue;
                }
            }

            let instance = hit_object
                .part_to_instance(hit.part.get())
                .or_else(|| hit_object.engine_object_base().instance.borrow().clone());
            *result.object.borrow_mut() = root;
            *result.instance.borrow_mut() = instance;
            result
                .distance
                .set((hit.position.get() - camera.position()).magnitude());
            break;
        }
        result
    }
}
