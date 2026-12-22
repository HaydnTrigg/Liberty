use crate::flight::ClientGameObject;
use crate::flight::CollisionContact;
use crate::flight::CurrentSystem;
use crate::flight::DockAssist;
use crate::flight::ICollisionObserver;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use liberty_game::common::Beam;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObjectBase;
use liberty_game::common::GameObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::Projectile;
use liberty_game::common::ShieldEquip;
use liberty_game::common::SubObjectIds;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static COLLISION_PASS_OBSERVER: RefCell<Option<Rc<dyn ICollisionObserver>>> = RefCell::new(Default::default());
}

pub struct CollisionPass;

impl CollisionPass {
    pub fn with_observer<R>(
        f: impl FnOnce(&RefCell<Option<Rc<dyn ICollisionObserver>>>) -> R,
    ) -> R {
        COLLISION_PASS_OBSERVER.with(f)
    }
    pub fn update() {
        let mut next = ObjectDatabase::first(ObjectKind::Beam);
        while let Some(beam) = next {
            let common = beam
                .required_common_object()
                .downcast::<Beam>()
                .expect("Specified cast is not valid.");
            if common.is_alive() && !beam.is_vanished() {
                PhysicsSystem::generate_collisions(&common);
            }
            next = beam.client_game_object_base().next.borrow().clone();
        }

        let events = PhysicsSystem::get_collisions(CurrentSystem::get_id());

        let observer = Self::with_observer(|observer| observer.borrow().clone());
        if let Some(observer) = &observer {
            observer.begin();
        }
        for event in events {
            if let Some(observer) = &observer {
                observer.observe(&event);
            }
            let object_a = event.object_a.borrow().clone();
            let mut first = None;
            let mut first_sub_object = 0;
            Self::find_object(
                object_a.as_ref(),
                event.part_a.get(),
                &mut first,
                &mut first_sub_object,
            );
            let Some(first) = first else {
                continue;
            };

            let object_b = event.object_b.borrow().clone();
            let mut second = None;
            let mut second_sub_object = 0;
            Self::find_object(
                object_b.as_ref(),
                event.part_b.get(),
                &mut second,
                &mut second_sub_object,
            );
            let Some(second) = second else {
                continue;
            };

            let collision = CollisionContact::new();
            collision.position.set(event.position.get());
            collision.normal.set(-event.normal.get());
            collision.impulse.set(-event.impulse.get());
            DockAssist::note_collision(&first, &second);
            first.collide(&collision, &second, second_sub_object);
            collision.normal.set(event.normal.get());
            collision.impulse.set(event.impulse.get());
            second.collide(&collision, &first, first_sub_object);
        }

        PhysicsSystem::clear_collisions(CurrentSystem::get_id());
    }
    pub fn find_object(
        partner: Option<&Rc<dyn GameObject>>,
        part: u32,
        game_object: &mut Option<Rc<dyn ClientGameObject>>,
        sub_object: &mut u16,
    ) {
        *sub_object = SubObjectIds::NONE;
        let hit = partner.expect("The collision has no partner object.");
        *game_object = ObjectDatabase::find(Hierarchy::get_root(hit).as_ref());
        let Some(game_object) = game_object else {
            return;
        };

        let Some(common_object) = EquippedObjectBase::cast_game_object(
            game_object
                .linked_space_object_base()
                .link
                .common_object()
                .as_ref(),
        ) else {
            *sub_object = SubObjectIds::ROOT;
            return;
        };

        let mut instance = hit.part_to_instance(part);
        if instance.is_none() {
            instance = hit.engine_object_base().instance.borrow().clone();
        }
        *sub_object = common_object.instance_to_sub_object_id(instance.as_ref());
        if !SubObjectIds::is_shield_id(*sub_object)
            && let Some(shield) = ShieldEquip::cast_equip_2(
                common_object
                    .equipped_object_base()
                    .equip_manager
                    .find_first(EquipType::Shield)
                    .as_ref(),
            )
            && shield.is_functioning()
        {
            *sub_object = shield.get_id();
        }
    }
}
