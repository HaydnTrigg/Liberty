use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::BeamArchetype;
use crate::common::EffectLods;
use crate::common::Rgba;
use crate::common::VisualEffectArchetype;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use liberty_files::ini::IniReader;
use liberty_game::common::CacheString;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IdString;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static EFFECT_ARCHETYPE_EFFECTS: RefCell<BTreeMap<u32, Rc<EffectArchetype>>> = RefCell::new(Default::default());
}

pub struct EffectArchetype {
    pub this: Weak<Self>,
    pub effect_type: Cell<EffectType>,
    pub nickname: Cell<IdString>,
    pub visual_effect: RefCell<Option<Rc<VisualEffectArchetype>>>,
    pub generic_effect: RefCell<Option<Rc<VisualEffectArchetype>>>,
    pub beam_effect: RefCell<Option<Rc<BeamArchetype>>>,
    pub sound_effect: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub light: Rc<EffectArchetypeEffectLight>,
    pub light_radius: Cell<f32>,
    pub light_color: Cell<Rgba>,
    pub looping: Cell<bool>,
    pub reference_count: Cell<i32>,
}

impl EffectArchetype {
    pub fn with_effects<R>(f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<EffectArchetype>>>) -> R) -> R {
        EFFECT_ARCHETYPE_EFFECTS.with(f)
    }
    pub fn new() -> Rc<Self> {
        let light = EffectArchetypeEffectLight::new();
        light.range_scale.set(1.0);
        light.time_scale.set(1.0);
        let effect = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            effect_type: Cell::new(Default::default()),
            nickname: Cell::new(IdString::new()),
            visual_effect: RefCell::new(None),
            generic_effect: RefCell::new(None),
            beam_effect: RefCell::new(None),
            sound_effect: RefCell::new(None),
            light,
            light_radius: Cell::new(0.0),
            light_color: Cell::new(Rgba::new()),
            looping: Cell::new(false),
            reference_count: Cell::new(0),
        });
        effect.set_light_color_value(0xFFFFFFFF);
        effect
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn light_color_value(&self) -> u32 {
        let color = self.light_color.get();
        u32::from(color.r)
            | (u32::from(color.g) << 8)
            | (u32::from(color.b) << 16)
            | (u32::from(color.a) << 24)
    }
    pub fn set_light_color_value(&self, value: u32) {
        self.light_color.set(Rgba::new_u8_u8_u8_u8(
            value as u8,
            (value >> 8) as u8,
            (value >> 16) as u8,
            (value >> 24) as u8,
        ));
    }
    pub fn load(file: &str, redefine: bool) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }
        while ini.read_header() {
            if ini.is_header("Effect") {
                let effect = Self::new();
                while ini.read_value() {
                    effect.read(&mut ini);
                }

                let nickname = effect.nickname.get();
                match Self::find(nickname.id) {
                    None => {
                        Self::with_effects(|effects| {
                            effects.borrow_mut().insert(nickname.id, effect)
                        });
                    }
                    Some(existing) => {
                        if redefine {
                            existing.redefine(&effect);
                        } else {
                            Log::warning(&format!(
                                "[Effect] nickname = {} value is not unique. Aborted second version.",
                                nickname.get_string()
                            ));
                        }
                        effect.delete();
                    }
                }
            } else if ini.is_header("EffectLOD") {
                EffectLods::read_section(&mut ini);
            } else if ini.is_header("EffectType") {
                EffectTypes::read(&mut ini);
            } else if ini.is_header("VisEffect") {
                VisualEffectArchetype::read_section(&mut ini);
            } else if ini.is_header("BeamSpear") || ini.is_header("BeamBolt") {
                BeamArchetype::read_section(&mut ini);
            }
        }
    }
    pub fn shutdown() {
        let effects: Vec<Rc<EffectArchetype>> =
            Self::with_effects(|effects| effects.borrow().values().cloned().collect());
        for effect in effects {
            effect.delete();
        }
        Self::with_effects(|effects| effects.take());

        VisualEffectArchetype::shutdown();
    }
    pub fn find(id: u32) -> Option<Rc<EffectArchetype>> {
        Self::with_effects(|effects| effects.borrow().get(&id).cloned())
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.effect"));
        let effects: Vec<(u32, Rc<EffectArchetype>)> = Self::with_effects(|effects| {
            effects
                .borrow()
                .iter()
                .map(|(id, effect)| (*id, effect.clone()))
                .collect()
        });
        for (id, effect) in &effects {
            let _scope = CensusScope::new(census.clone(), &format!("effect 0x{id:08x}"));
            let visual_name = |visual: &RefCell<Option<Rc<VisualEffectArchetype>>>| {
                visual
                    .borrow()
                    .as_ref()
                    .map(|visual| visual.nickname.borrow().value())
            };
            census.text(Some("nickname"), Some(&effect.nickname.get().get_string()));
            census.integer(Some("effect_type"), effect.effect_type.get() as i64);
            census.text(
                Some("vis_effect"),
                visual_name(&effect.visual_effect).as_deref(),
            );
            census.text(
                Some("vis_generic"),
                visual_name(&effect.generic_effect).as_deref(),
            );
            census.text(
                Some("vis_beam"),
                effect
                    .beam_effect
                    .borrow()
                    .as_ref()
                    .map(|beam| beam.nickname.borrow().value())
                    .as_deref(),
            );
            census.hex(
                Some("snd_effect"),
                effect.sound_effect.borrow().as_ref().map_or(0, |sound| {
                    sound
                        .archetype_client_sound_archetype_base()
                        .nickname
                        .get()
                        .id
                }),
            );
            census.text(Some("lgt_effect"), Some(&effect.light.name.borrow()));
            census.real(Some("lgt_range_scale"), effect.light.range_scale.get());
            census.real(Some("lgt_time_scale"), effect.light.time_scale.get());
            census.real(Some("lgt_radius"), effect.light_radius.get());
            census.hex(Some("lgt_color"), effect.light_color_value());
            census.hex(Some("flags"), u32::from(effect.looping.get()));
        }
        let _scope = CensusScope::new(census.clone(), "effect");
        census.integer(Some("count"), effects.len() as i64);
    }
    pub fn delete(&self) {
        let count = self.reference_count.get();
        if count > 0 {
            Log::warning(&format!(
                "Destroying effect archetype ({}) with {count} dangling references.",
                self.nickname.get().get_string()
            ));
            for _ in 0..count {
                self.release();
            }
        }
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("nickname") {
            self.nickname.set(IdString::new_name(Some(&ini.value())));
        } else if ini.is_value("effect_type") {
            let effect_type = EffectTypes::from_name(Some(&ini.value()));
            self.effect_type.set(effect_type);
            if effect_type == EffectType::Unknown {
                Log::error("unknown effect type");
            } else if let Some(definition) = EffectTypes::get(effect_type) {
                self.looping.set(definition.run_time.get() < 0.0);
            } else {
                Log::error(&format!(
                    "EffectTypeInfo missing for EffectType ({})",
                    effect_type as i32
                ));
            }
        } else if ini.is_value("vis_effect") {
            let name = CacheString::new_text(Some(&ini.value()));
            *self.visual_effect.borrow_mut() = VisualEffectArchetype::find(&name);
        } else if ini.is_value("vis_generic") {
            let name = CacheString::new_text(Some(&ini.value()));
            *self.generic_effect.borrow_mut() = VisualEffectArchetype::find(&name);
        } else if ini.is_value("vis_beam") {
            let name = CacheString::new_text(Some(&ini.value()));
            *self.beam_effect.borrow_mut() = BeamArchetype::find(&name);
        } else if ini.is_value("snd_effect") {
            let name = IdString::new_name(Some(&ini.value()));
            *self.sound_effect.borrow_mut() = ArchetypeClientIniSound::find(name);
        } else if ini.is_value("lgt_effect") {
            *self.light.name.borrow_mut() = ini.value();
        } else if ini.is_value("lgt_range_scale") {
            self.light.range_scale.set(ini.get_float(0));
        } else if ini.is_value("lgt_time_scale") {
            self.light.time_scale.set(ini.get_float(0));
        } else if ini.is_value("lgt_radius") {
            self.light_radius.set(ini.get_float(0));
        } else if ini.is_value("lgt_color") {
            let mut color = self.light_color.get();
            color.r = FloatConversion::float_to_int(ini.get_float(0)) as u8;
            color.g = FloatConversion::float_to_int(ini.get_float(1)) as u8;
            color.b = FloatConversion::float_to_int(ini.get_float(2)) as u8;
            self.light_color.set(color);
        }
    }
    pub fn redefine(&self, other: &Rc<EffectArchetype>) {
        let nickname = self.nickname.get().get_string();
        let visual_effect = other.visual_effect.borrow().clone();
        if visual_effect.as_ref().map(Rc::as_ptr)
            != self.visual_effect.borrow().as_ref().map(Rc::as_ptr)
        {
            let name = visual_effect.as_ref().map_or_else(
                || "NULL".to_string(),
                |visual| visual.alchemy.borrow().value(),
            );
            Log::warning(&format!("{nickname}: 'vis_effect' changed to {name}"));
            *self.visual_effect.borrow_mut() = visual_effect;
        }

        let sound_effect = other.sound_effect.borrow().clone();
        let address = |sound: &Option<Rc<dyn ArchetypeClientSoundArchetype>>| {
            sound.as_ref().map(|sound| Rc::as_ptr(sound).cast::<()>())
        };
        if address(&sound_effect) != address(&self.sound_effect.borrow()) {
            let name = sound_effect
                .as_ref()
                .map_or_else(|| "NULL".to_string(), |sound| sound.get_file());
            Log::warning(&format!("{nickname}: 'snd_effect' changed to {name}"));
            *self.sound_effect.borrow_mut() = sound_effect;
        }

        let light = &self.light;
        let light_name = other.light.name.borrow().clone();
        if light_name != *light.name.borrow() {
            Log::warning(&format!(
                "{}: 'lgt_effect.name' changed to {light_name}.",
                light.name.borrow()
            ));
            *light.name.borrow_mut() = light_name;
        }
        if other.light.range_scale.get() != light.range_scale.get() {
            Log::warning(&format!(
                "{:.2}: 'lgt_effect.range_scale' changed to {:.2}.",
                light.range_scale.get(),
                other.light.range_scale.get()
            ));
            light.range_scale.set(other.light.range_scale.get());
        }
        if other.light.time_scale.get() != light.time_scale.get() {
            Log::warning(&format!(
                "{:.2}: 'lgt_effect.time_scale' changed to {:.2}.",
                light.time_scale.get(),
                other.light.time_scale.get()
            ));
            light.time_scale.set(other.light.time_scale.get());
        }
        if other.light_color_value() != self.light_color_value() {
            Log::warning(&format!(
                "{:x}: 'lgt_color_value' changed to {:x}.",
                self.light_color_value(),
                other.light_color_value()
            ));
            self.set_light_color_value(other.light_color_value());
        }
        if other.light_radius.get() != self.light_radius.get() {
            Log::warning(&format!(
                "{:>2.0}: 'lgt_radius' changed to {:>2.0}.",
                self.light_radius.get(),
                other.light_radius.get()
            ));
            self.light_radius.set(other.light_radius.get());
        }
        if other.looping.get() != self.looping.get() {
            Log::warning(&format!(
                "{:x}: 'flags' changed to {:x}.",
                u32::from(self.looping.get()),
                u32::from(other.looping.get())
            ));
            self.looping.set(other.looping.get());
        }
    }
    pub fn add_ref(&self) {
        let visual_effect = self.visual_effect.borrow().clone();
        if let Some(visual_effect) = visual_effect {
            visual_effect.add_ref();
        }
        let sound_effect = self.sound_effect.borrow().clone();
        if let Some(sound_effect) = sound_effect {
            sound_effect.add_ref();
        }
        self.reference_count.set(self.reference_count.get() + 1);
    }
    pub fn release(&self) {
        let visual_effect = self.visual_effect.borrow().clone();
        if let Some(visual_effect) = visual_effect {
            visual_effect.release();
        }
        let sound_effect = self.sound_effect.borrow().clone();
        if let Some(sound_effect) = sound_effect {
            sound_effect.release();
        }
        self.reference_count.set(self.reference_count.get() - 1);
    }
}

#[derive(Default)]
pub struct EffectArchetypeEffectLight {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub range_scale: Cell<f32>,
    pub time_scale: Cell<f32>,
}

impl EffectArchetypeEffectLight {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            range_scale: Cell::new(Default::default()),
            time_scale: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
