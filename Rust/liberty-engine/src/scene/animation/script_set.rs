use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;

use liberty_files::utf::UtfEntry;
use liberty_platform::Log;

use super::{
    AnimationComponent, IAnimationEventHandler, ScriptArchetype, ScriptArchetypeRef,
    ScriptInstance, ScriptInstanceRef,
};
use crate::scene::{EngineInstanceRef, PartName};

pub struct ScriptSet {
    animation: Rc<AnimationComponent>,
    scripts: BTreeMap<u32, ScriptArchetypeRef>,
}

impl ScriptSet {
    pub fn new(animation: Rc<AnimationComponent>) -> ScriptSet {
        ScriptSet {
            animation,
            scripts: BTreeMap::new(),
        }
    }

    pub fn scripts(&self) -> &BTreeMap<u32, ScriptArchetypeRef> {
        &self.scripts
    }

    pub fn scripts_mut(&mut self) -> &mut BTreeMap<u32, ScriptArchetypeRef> {
        &mut self.scripts
    }

    pub fn names(&self) -> Vec<String> {
        self.scripts
            .values()
            .map(|script| script.borrow().name().to_string())
            .collect()
    }

    pub fn duration(&self, name: Option<&str>) -> f32 {
        self.find(name)
            .map_or(-1.0, |script| script.borrow().duration())
    }

    pub fn try_get_start_height(&self, name: Option<&str>) -> Option<f32> {
        let script = self.find(name)?;
        let script = script.borrow();
        if script.start_height_valid() {
            Some(script.start_height())
        } else {
            None
        }
    }

    pub fn create_instance(
        &self,
        root: Option<&EngineInstanceRef>,
        name: Option<&str>,
        handler: Option<Rc<dyn IAnimationEventHandler>>,
    ) -> Option<ScriptInstanceRef> {
        let archetype = self.find(name)?;
        let id = self.animation.next_script_id();
        self.animation.set_next_script_id(id.wrapping_add(1));
        let script = Rc::new(ScriptInstance::new(self.animation.clone(), archetype, id));
        script.connect(root, handler.as_ref(), &self.animation);
        Some(script)
    }

    pub(crate) fn load(&mut self, root: &UtfEntry) -> bool {
        let Some(animation) = root.directory("Animation") else {
            return false;
        };

        if let Some(scripts) = animation.directory("Script") {
            for script in scripts.children() {
                let name = script.name();
                if !name.starts_with('.') && script.is_directory() {
                    self.get_or_add(PartName::from_name(&name).crc)
                        .borrow_mut()
                        .load(&name, &script);
                }
            }
        }
        true
    }

    pub fn load_subset(&mut self, root: &UtfEntry, names: &[Option<&str>]) {
        let Some(scripts) = root
            .directory("Animation")
            .and_then(|animation| animation.directory("Script"))
        else {
            return;
        };

        for name in names {
            let Some(name) = name else {
                Log::warning("Null name in animation sub set. Aborting subset load.\n");
                break;
            };

            let script = scripts.child(name);
            if script.as_ref().is_some_and(|script| !script.is_directory()) {
                Log::warning(&format!(
                    "Unknown or old style animation \"{name}\". Skipping.\n"
                ));
            } else if !self.scripts.contains_key(&PartName::from_name(name).crc) {
                if let Some(directory) = script {
                    self.get_or_add(PartName::from_name(name).crc)
                        .borrow_mut()
                        .load(name, &directory);
                } else {
                    Log::warning(&format!("Failed to open animation \"{name}\". Skipping.\n"));
                }
            }
        }
    }

    pub fn unload_subset(&mut self, names: &[Option<&str>]) {
        for name in names.iter().flatten() {
            if self
                .scripts
                .remove(&PartName::from_name(name).crc)
                .is_none()
            {
                Log::warning(&format!("Failed to remove animation \"{name}\".\n"));
            }
        }
    }

    pub fn enumerate_scripts(mut callback: impl FnMut(&str), root: Option<&UtfEntry>) {
        let Some(scripts) = root
            .and_then(|root| root.directory("Animation"))
            .and_then(|animation| animation.directory("Script"))
        else {
            return;
        };
        for script in scripts.children() {
            let name = script.name();
            if !name.starts_with('.') && script.is_directory() {
                callback(&name);
            }
        }
    }

    fn find(&self, name: Option<&str>) -> Option<ScriptArchetypeRef> {
        self.scripts
            .get(&PartName::from_optional_name(name).crc)
            .cloned()
    }

    fn get_or_add(&mut self, crc: u32) -> ScriptArchetypeRef {
        self.scripts
            .entry(crc)
            .or_insert_with(|| Rc::new(RefCell::new(ScriptArchetype::new())))
            .clone()
    }
}
