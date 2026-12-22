use std::cell::Cell;
use std::rc::Rc;

use liberty_engine::scene::{EngineInstanceRef, IInstanceHandler, SceneEngine};

use super::{BoneInstance, DeformableComponent, SkeletonArchetype};

pub struct SkeletonInstance {
    archetype: Rc<SkeletonArchetype>,
    bones: Vec<Rc<BoneInstance>>,
    next_bone: Cell<i32>,
}

impl SkeletonInstance {
    pub(crate) fn new(
        engine: &Rc<SceneEngine>,
        component: &Rc<DeformableComponent>,
        archetype: Rc<SkeletonArchetype>,
    ) -> Rc<SkeletonInstance> {
        let bone_count = archetype.bones().len();
        let bones = (0..if bone_count > 0 { bone_count } else { 1 })
            .map(|_| Rc::new(BoneInstance::new()))
            .collect();
        let skeleton = Rc::new(SkeletonInstance {
            archetype,
            bones,
            next_bone: Cell::new(0),
        });

        let weak = Rc::downgrade(&skeleton);
        component.set_create_instance_callback(Some(Rc::new(
            move |instance: &EngineInstanceRef| {
                weak.upgrade()
                    .is_some_and(|skeleton| skeleton.on_create_instance(instance))
            },
        )));
        let root = skeleton.archetype.root();
        let instance = engine.create_instance(root.as_ref(), None);
        component.set_create_instance_callback(None);

        if instance.is_some() {
            for bone_index in 0..bone_count {
                if skeleton.bones[bone_index].instance().is_none() {
                    let bone_archetype = skeleton.archetype.bones()[bone_index].archetype();
                    if let Some(bone_instance) =
                        engine.create_instance(bone_archetype.as_ref(), None)
                    {
                        skeleton
                            .attach(bone_index as i32, &bone_instance)
                            .set_tracked(true);
                    }
                }
            }
        }
        skeleton
    }

    pub fn archetype(&self) -> &Rc<SkeletonArchetype> {
        &self.archetype
    }

    pub fn bones(&self) -> &[Rc<BoneInstance>] {
        &self.bones
    }

    pub fn next_bone(&self) -> i32 {
        self.next_bone.get()
    }

    pub fn root(&self) -> Option<EngineInstanceRef> {
        self.bones[0].instance()
    }

    pub fn get_loose_instances(&self, loose: &mut Vec<EngineInstanceRef>) {
        for bone in &self.bones {
            if let Some(instance) = bone.instance()
                && instance.parent().is_none()
            {
                loose.push(instance);
            }
        }
    }

    fn on_create_instance(&self, instance: &EngineInstanceRef) -> bool {
        let mut result = false;
        let bone_count = self.archetype.bones().len() as i32;
        let mut bone_index = self.next_bone.get();
        while bone_index < bone_count {
            let bone_archetype = self.archetype.bones()[bone_index as usize].archetype();
            result = bone_archetype
                .is_some_and(|archetype| Rc::ptr_eq(&archetype, instance.archetype()));
            if result {
                self.next_bone.set(bone_index);
                self.attach(self.next_bone.get(), instance);
                self.next_bone.set(self.next_bone.get() + 1);
                break;
            }
            bone_index += 1;
        }
        result
    }

    fn attach(&self, bone_index: i32, instance: &EngineInstanceRef) -> Rc<BoneInstance> {
        let handler = self.bones[bone_index as usize].clone();
        handler.set_tracked(bone_index == 0);
        handler.set_archetype(Some(self.archetype.bones()[bone_index as usize].clone()));
        instance.set_handler(handler.clone() as Rc<dyn IInstanceHandler>);
        handler
    }

    pub fn release(&self) {
        self.archetype.release();
        for bone in &self.bones {
            bone.set_instance(None);
        }
    }
}
