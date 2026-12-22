use crate::flight::ClientGameObject;
use crate::flight::EffectInstance;
use crate::flight::EffectType;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::Hierarchy;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EffectList {
    pub this: Weak<Self>,
    pub instances: RefCell<Vec<Rc<EffectInstance>>>,
}

fn same_part<T: ?Sized>(first: &RefCell<Option<Rc<T>>>, second: &RefCell<Option<Rc<T>>>) -> bool {
    match (first.borrow().as_ref(), second.borrow().as_ref()) {
        (Some(first), Some(second)) => std::ptr::addr_eq(Rc::as_ptr(first), Rc::as_ptr(second)),
        (None, None) => true,
        _ => false,
    }
}

impl EffectList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            instances: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear(EffectType::None);
    }
    pub fn add(&self, instance: &Rc<EffectInstance>) {
        self.instances
            .borrow_mut()
            .push(EffectInstance::duplicate(instance));
    }
    pub fn remove(&self, instance: &Rc<EffectInstance>) -> bool {
        let instances = self.instances.borrow().clone();
        for item in &instances {
            if same_part(&item.effect, &instance.effect)
                && same_part(&item.sound, &instance.sound)
                && same_part(&item.light, &instance.light)
            {
                item.release();
                instance.stop();
                return true;
            }
        }
        false
    }
    pub fn purge(&self) {
        let mut instance_index = 0usize;
        while instance_index < self.instances.borrow().len() {
            let instance = self.instances.borrow()[instance_index].clone();
            if !instance.alive() {
                instance.delete();
                self.instances.borrow_mut().remove(instance_index);
            } else {
                let effect = instance.effect.borrow().clone();
                if let Some(effect) = effect {
                    effect.show();
                }
                instance_index += 1;
            }
        }
    }
    pub fn clear(&self, effect_type: EffectType) {
        let instances = self.instances.borrow().clone();
        for item in &instances {
            if effect_type == EffectType::None
                || item
                    .archetype
                    .borrow()
                    .as_ref()
                    .is_some_and(|archetype| archetype.effect_type.get() == effect_type)
            {
                item.stop();
            }
        }
        for item in &instances {
            item.delete();
        }
        self.instances.borrow_mut().clear();
    }
    pub fn transfer(
        &self,
        root_instance: Option<&Rc<EngineInstance>>,
        target: Option<&Rc<dyn ClientGameObject>>,
    ) {
        let mut instance_index = 0usize;
        while instance_index < self.instances.borrow().len() {
            let instance = self.instances.borrow()[instance_index].clone();

            let mut attached_instance = None;
            let effect = instance.effect.borrow().clone();
            if let Some(effect) = &effect {
                attached_instance = effect.attached_instance();
            } else if let Some(sound) = instance.sound.borrow().as_ref() {
                attached_instance = sound.get_instance();
            } else if let Some(light) = instance.light.borrow().as_ref() {
                attached_instance = light.game_light_base().instance.borrow().clone();
            }

            let below_root = attached_instance.as_ref().is_some_and(|attached| {
                root_instance.is_some_and(|root| Rc::ptr_eq(attached, root))
                    || Hierarchy::is_descendant(root_instance, Some(attached))
            });
            if below_root {
                match target {
                    None => instance.stop(),
                    Some(target) => {
                        if instance.alive() {
                            target.client_game_object_base().effects.add(&instance);
                            if let Some(effect) = &effect {
                                effect.set_owner(Some(target));
                            }
                        } else {
                            instance.stop();
                        }
                    }
                }
                instance.delete();
                self.instances.borrow_mut().remove(instance_index);
            } else {
                instance_index += 1;
            }
        }
    }
}
