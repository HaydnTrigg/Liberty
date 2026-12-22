use crate::ClientMain;
use crate::flight::ClientGameObject;
use crate::flight::ClientProjectile;
use crate::flight::ClientProjectileBase;
use crate::flight::CollisionContact;
use crate::flight::ObjectKind;
use crate::screens::Player;
use liberty_game::common::Projectile;
use liberty_game::server::MunitionCollisionInfo;
use std::cell::RefCell;
use std::rc::Rc;

pub type MunitionCollidedHandler =
    Rc<dyn Fn(&Rc<dyn ClientMunition>, &Rc<dyn ClientGameObject>, u16)>;

thread_local! {
    static CLIENT_MUNITION_COLLIDED: RefCell<Vec<MunitionCollidedHandler>> = RefCell::new(Vec::new());
}

pub struct ClientMunitionBase {
    pub base: ClientProjectileBase,
}

impl ClientMunitionBase {
    pub fn add_collided(handler: MunitionCollidedHandler) {
        CLIENT_MUNITION_COLLIDED.with(|list| list.borrow_mut().push(handler));
    }
    pub fn remove_collided(handler: &MunitionCollidedHandler) {
        CLIENT_MUNITION_COLLIDED.with(|list| {
            let mut list = list.borrow_mut();
            if let Some(index) = list.iter().rposition(|item| Rc::ptr_eq(item, handler)) {
                list.remove(index);
            }
        });
    }
    pub fn collided_handlers() -> Vec<MunitionCollidedHandler> {
        CLIENT_MUNITION_COLLIDED.with(|list| list.borrow().clone())
    }
    pub fn new(kind: ObjectKind) -> Self {
        Self {
            base: ClientProjectileBase::new(kind),
        }
    }
    pub fn report_hit(
        projectile: &Rc<dyn Projectile>,
        other: &Rc<dyn ClientGameObject>,
        other_sub_object: u16,
    ) {
        let hit = MunitionCollisionInfo::new();
        hit.attacker.set(projectile.projectile_base().owner.get());
        hit.munition.set(projectile.get_archetype().get_id());
        hit.target.set(other.get_id());
        hit.target_sub_object.set(other_sub_object);
        ClientMain::server().munition_collision(&hit, Player::client_id());
    }
}

pub trait ClientMunition: ClientProjectile {
    fn client_munition_base(&self) -> &ClientMunitionBase;
    fn client_munition_rc(&self) -> Rc<dyn ClientMunition>;
    fn raise_collided(&self, other: &Rc<dyn ClientGameObject>, other_sub_object: u16) {
        for handler in ClientMunitionBase::collided_handlers() {
            handler(&self.client_munition_rc(), other, other_sub_object);
        }
    }
}

pub fn client_munition_collide<This: ClientMunition + ?Sized>(
    this: &This,
    contact: &Rc<CollisionContact>,
    other: &Rc<dyn ClientGameObject>,
    other_sub_object: u16,
) {
    this.raise_collided(other, other_sub_object);
    other.hit_by_munition(contact, other_sub_object, &this.client_game_object_rc());
    this.hit_object(other, other_sub_object);
}
