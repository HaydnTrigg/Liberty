use crate::common::ArchetypeMunition;
use crate::common::GameObject;
use crate::common::GameObjectClass;
use crate::common::ICommonObjectLink;
use crate::common::Projectile;
use crate::common::ProjectileBase;
use std::any::Any;
use std::rc::Rc;

pub struct MunitionBase {
    pub base: ProjectileBase,
}

impl MunitionBase {
    pub fn new(object_class: GameObjectClass) -> Self {
        Self {
            base: ProjectileBase::new(object_class),
        }
    }
    pub fn cast_game_object_2(object: Option<&Rc<dyn GameObject>>) -> Option<Rc<dyn Munition>> {
        object.and_then(|object| object.as_munition())
    }
    pub fn cast_i_common_object_link_2(
        base: Option<&Rc<dyn ICommonObjectLink>>,
    ) -> Option<Rc<dyn Munition>> {
        match base {
            Some(base) => Self::cast_game_object_2(base.common_object().as_ref()),
            None => None,
        }
    }
}

pub trait Munition: Projectile {
    fn munition_base(&self) -> &MunitionBase;
    fn munition_rc(&self) -> Rc<dyn Munition>;
    fn munition_archetype(&self) -> Rc<ArchetypeMunition> {
        let any: Rc<dyn Any> = self.get_archetype();
        any.downcast::<ArchetypeMunition>()
            .expect("The archetype is not a munition.")
    }
}
