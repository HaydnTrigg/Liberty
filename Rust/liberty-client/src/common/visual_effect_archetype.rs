use crate::common::AlchemyLibraries;
use crate::common::BeamArchetype;
use crate::common::EffectLods;
use crate::common::ModelLibraries;
use crate::common::ModelLibraryRegister;
use crate::flight::EffectLodType;
use liberty_files::ini::IniReader;
use liberty_game::common::CacheString;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::UniqueCacheString;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static VISUAL_EFFECT_ARCHETYPE_EFFECTS: RefCell<BTreeMap<String, Rc<VisualEffectArchetype>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct VisualEffectArchetype {
    pub this: Weak<Self>,
    pub nickname: RefCell<CacheString>,
    pub effect_crc: Cell<i32>,
    pub alchemy: RefCell<UniqueCacheString>,
    pub textures: RefCell<Vec<UniqueCacheString>>,
    pub reference_count: Cell<i32>,
    pub alchemy_library_id: Cell<i32>,
    pub texture_libraries: RefCell<Vec<Rc<ModelLibraries>>>,
}

impl VisualEffectArchetype {
    pub fn with_effects<R>(
        f: impl FnOnce(&RefCell<BTreeMap<String, Rc<VisualEffectArchetype>>>) -> R,
    ) -> R {
        VISUAL_EFFECT_ARCHETYPE_EFFECTS.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            alchemy_library_id: Cell::new(-1),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn release_textures(&self) {
        let libraries = self.texture_libraries.take();
        for library in libraries {
            ModelLibraryRegister::release(&mut Some(library));
        }
    }
    pub fn unload(&self) {
        self.release_textures();
        AlchemyLibraries::release(self.alchemy_library_id.get());
        self.alchemy_library_id.set(-1);
    }
    pub fn read_section(ini: &mut IniReader) {
        let mut effect: Option<Rc<VisualEffectArchetype>> = None;

        while ini.read_value() {
            if ini.is_value("nickname") {
                let nickname = CacheString::new_text(Some(&ini.value()));
                let found = Self::with_effects(|effects| {
                    effects
                        .borrow_mut()
                        .entry(nickname.value())
                        .or_insert_with(Self::new)
                        .clone()
                });
                *found.nickname.borrow_mut() = nickname;
                effect = Some(found);
            } else if let Some(effect) = &effect {
                effect.read(ini);
            }
        }
    }
    pub fn find(nickname: &CacheString) -> Option<Rc<VisualEffectArchetype>> {
        Self::with_effects(|effects| effects.borrow().get(&nickname.value).cloned())
    }
    pub fn shutdown() {
        if RenderHost::started() {
            RenderHost::alchemy().nodes().clear_nodes();
            RenderHost::alchemy().runtime().effect_library().shutdown();
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.effect_lod"));
        let screen_sizes = EffectLods::with_screen_sizes(|sizes| sizes.borrow().clone());
        let types = EffectLodType::Trail as usize..=EffectLodType::SmallDistant as usize;
        for (r#type, sizes) in types.clone().zip(&screen_sizes[types]) {
            let _scope = CensusScope::new(census.clone(), &format!("effect_lod[{}]", r#type));
            census.real(Some("max_lod_screen_size"), sizes.max_lod_screen_size.get());
            census.real(Some("min_lod_screen_size"), sizes.min_lod_screen_size.get());
            census.real(Some("min_screen_size"), sizes.min_screen_size.get());
        }

        census.section(Some("client.vis_effect"));
        let effects: Vec<Rc<VisualEffectArchetype>> =
            Self::with_effects(|effects| effects.borrow().values().cloned().collect());
        for effect in &effects {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("vis_effect {}", effect.nickname.borrow().value),
            );
            census.integer(Some("effect_crc"), i64::from(effect.effect_crc.get()));
            census.text(Some("alchemy"), Some(&effect.alchemy.borrow().value));
            let textures = effect.textures.borrow();
            census.integer(Some("textures.count"), textures.len() as i64);
            for (texture_index, texture) in textures.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("textures[{texture_index}]"));
                census.text(Some(""), Some(&texture.value));
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "vis_effect");
            census.integer(Some("count"), effects.len() as i64);
        }

        census.section(Some("client.vis_beam"));
        let beams: Vec<Rc<BeamArchetype>> =
            BeamArchetype::with_beams(|beams| beams.borrow().values().cloned().collect());
        for beam in &beams {
            let _scope = CensusScope::new(
                census.clone(),
                &format!("vis_beam {}", beam.nickname.borrow().value),
            );
            census.integer(Some("type"), beam.r#type.get() as i64);
            census.integer(Some("head_texture"), beam.head_texture.get() as i64);
            census.integer(Some("trail_texture"), beam.trail_texture.get() as i64);
            census.vector(Some("tip_color"), beam.tip_color.get());
            census.vector(Some("tail_color"), beam.tail_color.get());
            census.vector(Some("core_color"), beam.core_color.get());
            census.vector(Some("sec_core_color"), beam.secondary_core_color.get());
            census.vector(Some("outter_color"), beam.outer_color.get());
            census.vector(Some("sec_outter_color"), beam.secondary_outer_color.get());
            census.real(Some("head_brightness"), beam.head_brightness.get());
            census.real(Some("trail_brightness"), beam.trail_brightness.get());
            census.real(Some("tip_length"), beam.tip_length.get());
            census.real(Some("tail_length"), beam.tail_length.get());
            census.real(Some("core_length"), beam.core_length.get());
            census.real(Some("core_width"), beam.core_width.get());
            census.real(Some("sec_core_width"), beam.secondary_core_width.get());
            census.real(Some("head_width"), beam.head_width.get());
            census.real(Some("flash_size"), beam.flash_size.get());
        }
        let _scope = CensusScope::new(census.clone(), "vis_beam");
        census.integer(Some("count"), beams.len() as i64);
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("effect_crc") {
            self.effect_crc.set(ini.get_int(0));
        } else if ini.is_value("alchemy") {
            *self.alchemy.borrow_mut() = UniqueCacheString::new_text(Some(&ini.value()));
        } else if ini.is_value("textures") {
            self.textures
                .borrow_mut()
                .push(UniqueCacheString::new_text(Some(&ini.value())));
        }
    }
    pub fn add_ref(&self) {
        if self.reference_count.get() <= 0 {
            if self.texture_libraries.borrow().len() != self.textures.borrow().len() {
                self.release_textures();
                self.load_textures();
            }

            let alchemy = self.alchemy.borrow().clone();
            if !alchemy.value.is_empty() {
                self.alchemy_library_id
                    .set(AlchemyLibraries::load(&alchemy));
            } else {
                Log::error("[VisEffect]: Missing ale file name!");
            }
        }

        self.reference_count.set(self.reference_count.get() + 1);
    }
    pub fn release(&self) {
        self.reference_count.set(self.reference_count.get() - 1);
        if self.reference_count.get() == 0 {
            self.unload();
        }
    }
    pub fn load_textures(&self) {
        let mut texture_index = 0;
        while texture_index < self.textures.borrow().len() {
            let file = self.textures.borrow()[texture_index].value();
            if let Some(library) = ModelLibraryRegister::load(Some(&file), true, -1) {
                self.texture_libraries.borrow_mut().push(library);
                texture_index += 1;
            } else {
                Log::error(&format!(
                    "[VisEffect] temp: Failed to load texture library: {file}.  Removing from txm list."
                ));
                self.textures.borrow_mut().remove(texture_index);
            }
        }
    }
}
