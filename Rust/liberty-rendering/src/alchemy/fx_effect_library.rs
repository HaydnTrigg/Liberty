use std::cell::{Ref, RefCell};
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_files::utf::UtfEntry;
use liberty_platform::Log;

use super::{
    AlchemyRenderer, EndOfDataException, FxAssociation, FxEffect, FxEffectArchetype, FxEffectRef,
    FxFileReader, FxNodeRef, FxNodeReference,
};

const SECTION: &str = "ALEffectLib";

pub struct FxEffectLibrary {
    renderer: Weak<AlchemyRenderer>,
    archetypes: RefCell<IndexMap<u32, Rc<FxEffectArchetype>>>,
}

impl FxEffectLibrary {
    pub(crate) fn new(renderer: Weak<AlchemyRenderer>) -> FxEffectLibrary {
        FxEffectLibrary {
            renderer,
            archetypes: RefCell::new(IndexMap::new()),
        }
    }

    fn renderer(&self) -> Rc<AlchemyRenderer> {
        self.renderer
            .upgrade()
            .unwrap_or_else(|| panic!("The renderer of the effect library is gone."))
    }

    pub fn archetypes(&self) -> Ref<'_, IndexMap<u32, Rc<FxEffectArchetype>>> {
        self.archetypes.borrow()
    }

    pub fn add(&self, archetype: Rc<FxEffectArchetype>) {
        let id = self.renderer().nodes().name_hash(Some(archetype.name()));
        let existing = self.archetypes.borrow().get(&id).cloned();
        if let Some(existing) = existing {
            if existing.name() != archetype.name() {
                Log::error("Different name generates same Hash value!!\n");
            }
            return;
        }
        self.archetypes.borrow_mut().insert(id, archetype);
    }

    pub fn get(&self, id: u32) -> Option<Rc<FxEffectArchetype>> {
        self.archetypes.borrow().get(&id).cloned()
    }

    pub fn shutdown(&self) {
        self.archetypes.borrow_mut().clear();
    }

    pub fn create(&self, attachment: Option<&FxNodeRef>, id: u32) -> Option<FxEffectRef> {
        let (created, effect) = self.create_effect(attachment, id);
        if created {
            return effect;
        }
        if let Some(effect) = effect {
            effect.dispose();
        }
        None
    }

    pub fn create_effect(
        &self,
        attachment: Option<&FxNodeRef>,
        id: u32,
    ) -> (bool, Option<FxEffectRef>) {
        let Some(archetype) = self.get(id) else {
            return (false, None);
        };
        let effect = Rc::new(FxEffect::new(self.renderer.clone(), archetype));
        let created = effect.initialize(attachment);
        (created, Some(effect))
    }

    pub fn read(&self, directory: Option<&UtfEntry>) {
        let Some(mut file) = directory.and_then(|found| FxFileReader::open(found, SECTION)) else {
            return;
        };
        let _ = self.read_effects(&mut file);
    }

    fn read_effects(&self, file: &mut FxFileReader) -> Result<(), EndOfDataException> {
        let version = file.read_single()?;
        let count = file.read_int32()?;
        for _ in 0..count {
            let Some(name) = file.read_string()? else {
                return Ok(());
            };
            let mut archetype = FxEffectArchetype::new();
            archetype.set_name(&name);
            if version >= 1.1 {
                file.read_single()?;
                file.read_single()?;
                file.read_single()?;
                file.read_single()?;
            }
            let entries = file.read_int32()?;
            for _ in 0..entries {
                let plain_node = file.read_uint32()?;
                let name_hash = file.read_uint32()?;
                let parent_id = file.read_uint32()?;
                let id = file.read_uint32()?;
                let reference = FxNodeReference {
                    plain_node,
                    name_hash,
                    parent_id,
                    id,
                };
                archetype.add_node(reference, reference.id);
            }
            let entries = file.read_int32()?;
            for _ in 0..entries {
                let source_id = file.read_uint32()?;
                let target_id = file.read_uint32()?;
                archetype.add_association(FxAssociation {
                    source_id,
                    target_id,
                });
            }
            self.add(Rc::new(archetype));
        }
        Ok(())
    }
}
