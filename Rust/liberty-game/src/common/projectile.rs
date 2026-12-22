use crate::common::ArchetypeProjectile;
use crate::common::GameObject;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::ObjectId;
use crate::common::SimpleObject;
use crate::common::SimpleObjectBase;
use crate::common::SimpleObjectCreateParameters;
use crate::common::SimpleObjectCreateParametersBase;
use crate::common::UpdateLevel;
use crate::common::game_object_update;
use crate::common::projectile_archetype_of_any;
use crate::common::simple_object_initialize;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ProjectileBase {
    pub base: SimpleObjectBase,
    pub owner: Cell<ObjectId>,
    pub lifetime: Cell<f32>,
    pub owner_safe_time: Cell<f32>,
}

impl ProjectileBase {
    pub fn new(object_class: GameObjectClass) -> Self {
        Self {
            base: SimpleObjectBase::new(object_class),
            owner: Cell::new(ObjectId::default()),
            lifetime: Cell::new(0.0),
            owner_safe_time: Cell::new(0.0),
        }
    }
    pub fn cast_game_object(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn Projectile>> {
        object.and_then(|object| object.as_projectile())
    }
    pub fn cast_i_common_object_link(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<dyn Projectile>> {
        match base {
            Some(base) => Self::cast_game_object(base.common_object().as_ref()),
            None => None,
        }
    }
}

pub trait Projectile: SimpleObject {
    fn projectile_base(&self) -> &ProjectileBase;
    fn projectile_rc(&self) -> Rc<dyn Projectile>;
    fn is_alive(&self) -> bool {
        self.projectile_base().lifetime.get() >= 0.0
    }
    fn expire_safe_time(&self);
    fn get_owner(&self) -> ObjectId {
        self.projectile_base().owner.get()
    }
    fn projectile_archetype(&self) -> Rc<dyn ArchetypeProjectile> {
        let any: Rc<dyn Any> = self.get_archetype();
        projectile_archetype_of_any(any).expect("The archetype is not a projectile.")
    }
    fn initialize_create_parameters(&self, parameters: &Rc<dyn ProjectileCreateParameters>) {
        projectile_initialize_create_parameters(self, parameters)
    }
    fn is_owner_safe(&self) -> bool {
        let owner_safe_time = self.projectile_base().owner_safe_time.get();
        owner_safe_time != 0.0
    }
}

pub fn projectile_initialize_create_parameters<This: Projectile + ?Sized>(
    this: &This,
    parameters: &Rc<dyn ProjectileCreateParameters>,
) {
    let base = this.projectile_base();
    base.owner
        .set(parameters.projectile_create_parameters_base().owner.get());
    let simple: Rc<dyn SimpleObjectCreateParameters> = parameters.clone();
    simple_object_initialize(this, &simple);
    base.lifetime.set(
        this.projectile_archetype()
            .archetype_projectile_base()
            .life_time
            .get(),
    );
    base.owner_safe_time.set(
        this.projectile_archetype()
            .archetype_projectile_base()
            .owner_safe_time
            .get(),
    );
}

pub fn projectile_update<This: Projectile + ?Sized>(
    this: &This,
    delta: f32,
    level: UpdateLevel,
) -> i32 {
    game_object_update(this, delta, level);
    let base = this.projectile_base();
    base.lifetime.set(base.lifetime.get() - delta);
    if base.owner_safe_time.get() > 0.0 {
        base.owner_safe_time.set(base.owner_safe_time.get() - delta);
        if base.owner_safe_time.get() <= 0.0 {
            base.owner_safe_time.set(0.0);
            this.expire_safe_time();
        }
    }
    0
}

#[derive(Default)]
pub struct ProjectileCreateParametersBase {
    pub this: Weak<Self>,
    pub base: SimpleObjectCreateParametersBase,
    pub owner: Cell<ObjectId>,
}

impl ProjectileCreateParametersBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: SimpleObjectCreateParametersBase::new(),
            owner: Cell::new(ObjectId::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait ProjectileCreateParameters: SimpleObjectCreateParameters {
    fn projectile_create_parameters_base(&self) -> &ProjectileCreateParametersBase;
    fn projectile_create_parameters_rc(&self) -> Rc<dyn ProjectileCreateParameters>;
}

impl SimpleObjectCreateParameters for ProjectileCreateParametersBase {
    fn simple_object_create_parameters_base(&self) -> &SimpleObjectCreateParametersBase {
        &self.base
    }
    fn simple_object_create_parameters_rc(&self) -> Rc<dyn SimpleObjectCreateParameters> {
        self.rc()
    }
}

impl ProjectileCreateParameters for ProjectileCreateParametersBase {
    fn projectile_create_parameters_base(&self) -> &ProjectileCreateParametersBase {
        self
    }
    fn projectile_create_parameters_rc(&self) -> Rc<dyn ProjectileCreateParameters> {
        self.rc()
    }
}
