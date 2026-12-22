use crate::flight::CollisionPass;
use crate::flight::ICollisionObserver;
use crate::flight::Space;
use crate::test::Autopilot;
use crate::test::Surroundings;
use liberty_engine::mathematics::Vector;
use liberty_game::common::GameObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::PhysicsSystemCollisionEvent;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static COLLISION_LOG_CONTACTS: RefCell<Vec<CollisionLogContact>> = const { RefCell::new(Vec::new()) };
}

pub struct CollisionLog;

#[derive(Clone)]
pub struct CollisionLogContact {
    pub first: Rc<dyn GameObject>,
    pub second: Rc<dyn GameObject>,
    pub first_root: Option<Rc<dyn GameObject>>,
    pub second_root: Option<Rc<dyn GameObject>>,
    pub normal: Vector,
    pub other: Option<String>,
}

impl CollisionLog {
    pub fn contacts() -> Vec<CollisionLogContact> {
        COLLISION_LOG_CONTACTS.with(|contacts| contacts.borrow().clone())
    }
    pub fn install() {
        CollisionPass::with_observer(|observer| {
            *observer.borrow_mut() = Some(Rc::new(CollisionLog))
        });
    }
    pub fn same(first: Option<&Rc<dyn GameObject>>, second: &Rc<dyn GameObject>) -> bool {
        first.is_some_and(|first| std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second)))
    }
}

impl ICollisionObserver for CollisionLog {
    fn begin(&self) {
        let contacts =
            COLLISION_LOG_CONTACTS.with(|contacts| std::mem::take(&mut *contacts.borrow_mut()));
        drop(contacts);
    }
    fn observe(&self, collision: &Rc<PhysicsSystemCollisionEvent>) {
        let first = collision
            .object_a
            .borrow()
            .clone()
            .expect("The collision has no object.");
        let second = collision
            .object_b
            .borrow()
            .clone()
            .expect("The collision has no object.");
        let first_root = Hierarchy::get_root(&first);
        let second_root = Hierarchy::get_root(&second);
        let mut other = None;
        let ship: Option<Rc<dyn GameObject>> =
            Autopilot::find_player_ship().map(|ship| ship as Rc<dyn GameObject>);
        if let (Some(player), Some(ship)) = (Space::get_player(), ship)
            && (Self::same(first_root.as_ref(), &ship) || Self::same(second_root.as_ref(), &ship))
        {
            let partner = if Self::same(first_root.as_ref(), &ship) {
                &second
            } else {
                &first
            };
            let partner = Hierarchy::get_root(partner).unwrap_or_else(|| partner.clone());
            other = Some(Surroundings::describe(&partner, player.get_position()));
        }
        let contact = CollisionLogContact {
            first,
            second,
            first_root,
            second_root,
            normal: collision.normal.get(),
            other,
        };
        COLLISION_LOG_CONTACTS.with(|contacts| contacts.borrow_mut().push(contact));
    }
}
