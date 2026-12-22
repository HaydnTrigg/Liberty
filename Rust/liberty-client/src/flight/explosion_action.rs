use crate::common::MaterialHookups;
use crate::flight::ClientGameObject;
use crate::flight::CreateEffectFactory;
use crate::flight::CurrentSystem;
use crate::flight::Debris;
use crate::flight::DebrisType;
use crate::flight::HudDamageIndicator;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::flight::SpaceRandom;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_game::GameRandom;
use liberty_game::common::Archetype;
use liberty_game::common::ArchetypeExplosion;
use liberty_game::common::ArchetypeExplosionDebris;
use liberty_game::common::ExplosionProcess;
use liberty_game::common::GameObject;
use liberty_game::common::GameObjectBase;
use liberty_game::common::GameObjectClass;
use liberty_game::common::Hierarchy;
use liberty_game::common::ObjectAction;
use liberty_game::common::ObjectActionBase;
use liberty_game::common::PhysicsSystem;
use liberty_game::common::PhysicsSystemCreateParameters;
use liberty_game::common::PhysicsSystemDetachParameters;
use liberty_game::common::RandomPoints;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ExplosionAction {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    explosion: Rc<ArchetypeExplosion>,
    object: Rc<dyn ClientGameObject>,
    position: Vector,
    time_left: Cell<f32>,
    elapsed: Cell<f32>,
    last_elapsed: Cell<f32>,
}

impl ExplosionAction {
    pub fn new(
        explosion: Rc<ArchetypeExplosion>,
        object: Rc<dyn ClientGameObject>,
        position: Vector,
    ) -> Rc<Self> {
        let time_left =
            SpaceRandom::range(explosion.lifetime_min.get(), explosion.lifetime_max.get());
        let action = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            explosion,
            object,
            position,
            time_left: Cell::new(time_left),
            elapsed: Cell::new(-1.0),
            last_elapsed: Cell::new(-1.0),
        });
        action.go_off();
        action
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn due(&self, time: f32) -> bool {
        let elapsed = self.elapsed.get();
        let last_elapsed = self.last_elapsed.get();
        let time_left = self.time_left.get();
        if time >= 0.0 {
            return last_elapsed < time && elapsed >= time;
        }
        time_left <= 0.0 && (last_elapsed == -1.0 || elapsed - last_elapsed + time_left > 0.0)
    }
    pub fn create(
        explosion: &Rc<ArchetypeExplosion>,
        object: &Rc<dyn ClientGameObject>,
        position: Vector,
    ) -> Rc<dyn ObjectAction> {
        Self::new(explosion.clone(), object.clone(), position)
    }
    pub fn random_below(count: i32) -> i32 {
        GameRandom::next(count)
    }
    pub fn pick_debris_type(types: &[Rc<ArchetypeExplosionDebris>]) -> Option<Rc<DebrisType>> {
        let roll = SpaceRandom::next_fraction() as f32;
        let mut sum = 0.0f32;
        let mut picked = None;
        for r#type in types {
            sum += r#type.count.get();
            if roll < sum {
                picked = Some(r#type);
                break;
            }
        }

        let Some(picked) = picked else {
            return Some(DebrisType::get_default());
        };

        let debris_type = DebrisType::find(picked.r#type.id);
        if debris_type.is_none() {
            Log::warning(&format!(
                "Exploding: Couldn't find debris_type[{}]. using default.",
                picked.r#type.get_string()
            ));
            return Some(DebrisType::get_default());
        }
        debris_type
    }
    fn push_all(&self) {
        if self.explosion.impulse.get() <= 0.0 {
            return;
        }

        if let Some(player) = Space::get_player()
            && player.get_id() != self.object.get_id()
        {
            self.push(&player);
        }

        for kind in [ObjectKind::Object, ObjectKind::DynamicAsteroid] {
            let mut other = ObjectDatabase::first(kind);
            while let Some(current) = other {
                self.push(&current);
                other = current.client_game_object_base().next.borrow().clone();
            }
        }
    }
    fn go_off(&self) {
        self.push_all();

        if (self.explosion.hull_damage.get() > 0.0 || self.explosion.energy_damage.get() > 0.0)
            && let Some(player) =
                Space::get_player().filter(|player| player.get_id() != self.object.get_id())
        {
            let mut radius = 0.0f32;
            let mut center = Vector::default();
            player.get_physical_radius(&mut radius, &mut center);

            let reach = radius + self.explosion.radius.get();
            if (self.position - center).magnitude_squared() < reach * reach {
                let indicator =
                    HudDamageIndicator::with_instance(|instance| instance.borrow().clone());
                if let Some(indicator) = indicator {
                    indicator.add_explosion(self.position);
                }
            }
        }

        self.update(0.0);
    }
    fn push(&self, target: &Rc<dyn ClientGameObject>) {
        let target_object = target.required_common_object();
        let center = target_object.get_center_of_mass();

        if (center - self.position).magnitude_squared()
            < self.explosion.radius.get() * self.explosion.radius.get()
        {
            let mut direction = center - self.position;
            if direction.magnitude_squared() != 0.0 {
                direction.normalize();
            } else {
                direction = RandomPoints::on_unit_sphere();
            }
            direction *= self.explosion.impulse.get();
            target_object.add_impulse_point(direction, self.position);
        }
    }
    fn break_up(&self) {
        let mut parts: Vec<Rc<dyn GameObject>> = Vec::new();
        self.detach_parts(
            self.object.get_instance().as_ref(),
            self.explosion.child_piece_count.get() as u32,
            &mut parts,
        );

        for part in &parts {
            if part.hierarchy_radius() <= 0.0 {
                part.release();
                continue;
            }

            let debris_types = self.explosion.debris_types.borrow().clone();
            let Some(r#type) = Self::pick_debris_type(&debris_types) else {
                continue;
            };

            let physical = part.game_object_base().physical.borrow().is_some();
            if !physical {
                let parameters = PhysicsSystemCreateParameters::new();
                parameters.mass.set(part.hierarchy_radius() * 200.0);
                parameters.system.set(CurrentSystem::get_id());
                parameters
                    .collision_group
                    .set(PhysicsSystem::get_collision_group(
                        &self.object.required_common_object(),
                    ));
                PhysicsSystem::make_physical_ball(
                    part.clone(),
                    (f64::from(part.hierarchy_radius()) * 0.65) as f32,
                    &parameters,
                );
            }
            Debris::create(Some(part), &r#type);

            let center = self.object.get_center_of_mass();
            let velocity = self.object.get_velocity();
            let mut direction = PhysicsSystem::get_center_of_mass(part) - center;
            if f64::from(direction.magnitude()) < 0.0001 {
                direction = RandomPoints::on_unit_sphere();
            }
            let impulse = self.explosion.debris_impulse.get();
            direction *= impulse / direction.magnitude();
            direction += RandomPoints::inside_sphere(impulse * 0.25);
            PhysicsSystem::add_to_velocity(part, velocity);
            part.add_impulse(direction);
            PhysicsSystem::add_to_local_angular_velocity(part, RandomPoints::inside_sphere(2.0));
        }
    }
    fn detach_parts(
        &self,
        index: Option<&Rc<EngineInstance>>,
        max_parts: u32,
        parts: &mut Vec<Rc<dyn GameObject>>,
    ) {
        let Some(index) = index else {
            return;
        };

        let mut child = index.first_child();
        if child.is_some() {
            while let Some(current) = child {
                self.detach_parts(Some(&current), max_parts, parts);
                child = index.first_child();
            }
            return;
        }

        let Some(parent) = index.parent() else {
            return;
        };

        let mut part = Hierarchy::require_object(Some(index));
        let parent_object = Hierarchy::require_object(Some(&parent));

        index.detach();
        if Rc::ptr_eq(&part, &parent_object) {
            if (parts.len() as u32) < max_parts {
                part = GameObjectBase::alloc(GameObjectClass::Object);
                index.set_handler(part.clone());
                part.open(parent_object.get_archetype());
                parts.push(part);
            } else {
                index.destroy();
            }
        } else if (parts.len() as u32) < max_parts {
            if part.game_object_base().anim_technique.get() == GameObjectBase::ANIM_ATTACHED as u32
            {
                let parameters = PhysicsSystemDetachParameters::new();
                parameters.mass.set(part.hierarchy_radius() * 200.0);
                PhysicsSystem::detach(&part, &parameters);
                part.enable_collisions(true);
            } else {
                PhysicsSystem::deactivate_physics(&part);
            }
            parts.push(part);
        } else {
            part.release();
        }
    }
    fn throw_innards(&self) {
        let mut radius = self.object.required_common_object().hierarchy_radius();
        if self.explosion.innards_debris_radius.get() > 0.0 {
            radius = self.explosion.innards_debris_radius.get();
        }

        let count = self.explosion.innards_debris_objects.borrow().len() as i32;
        if count <= 0 {
            Log::error(&format!(
                "[Explosion] {} has innards_debris_num = {}, but has no 'innards_debris_object =' entries",
                self.explosion.id.get().get_string(),
                self.explosion.innards_debris_count.get()
            ));
            return;
        }

        let mut innard_index = 0i32;
        while (innard_index as f32) < self.explosion.innards_debris_count.get() {
            innard_index += 1;
            let name =
                self.explosion.innards_debris_objects.borrow()[Self::random_below(count) as usize];
            let offset = RandomPoints::inside_sphere(radius);
            let position = offset + self.position;
            let archetype = Archetype::get_simple(Archetype::get_simple_id(name));
            let debris_types = self.explosion.debris_types.borrow().clone();
            let r#type = Self::pick_debris_type(&debris_types);
            let (Some(r#type), Some(archetype)) = (r#type, archetype) else {
                continue;
            };

            let debris = Debris::create_archetype_position(&archetype, &r#type, position)
                .required_common_object();
            PhysicsSystem::set_collision_group(
                &debris,
                PhysicsSystem::get_collision_group(&self.object.required_common_object()),
            );
            MaterialHookups::hook_up_instance(
                debris.engine_object_base().instance.borrow().as_ref(),
            );

            let mut velocity = offset;
            velocity.resize(
                (SpaceRandom::next_fraction()
                    * f64::from(self.explosion.debris_impulse.get() * 2.0)) as f32,
            );
            velocity += self.object.get_velocity();
            PhysicsSystem::add_to_velocity(&debris, velocity);
            PhysicsSystem::add_to_local_angular_velocity(&debris, RandomPoints::inside_sphere(5.0));
        }
    }
}

impl ObjectAction for ExplosionAction {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, delta: f32) -> bool {
        if self.object.is_vanished() {
            return false;
        }

        let elapsed = self.elapsed.get();
        self.last_elapsed.set(elapsed);
        if elapsed == -1.0 {
            self.elapsed.set(delta);
        } else {
            self.elapsed.set(elapsed + delta);
        }
        self.time_left.set(self.time_left.get() - delta);

        let effects = self.explosion.effects.borrow().clone();
        for effect in &effects {
            if self.due(effect.time) {
                let transform = Transform::new(self.object.get_orientation(), self.position);
                CreateEffectFactory::basic().create(
                    effect.effect_id,
                    transform,
                    self.object.get_velocity(),
                    None,
                );
            }
        }

        if self.explosion.innards_debris_count.get() > 0.0
            && self.due(self.explosion.innards_debris_start_time.get())
        {
            self.throw_innards();
        }

        if self.due(-1.0) {
            if self.explosion.process.get() != ExplosionProcess::None {
                self.object.set_vanished(true);
            }
            if self.explosion.process.get() == ExplosionProcess::Shatter {
                self.break_up();
            }
        }

        self.time_left.get() > 0.0
    }
}
