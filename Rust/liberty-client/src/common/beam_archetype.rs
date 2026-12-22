use crate::common::BeamHeadTexture;
use crate::common::BeamTrailTexture;
use crate::common::BeamType;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::CacheString;
use liberty_game::common::IniReaderExtensionsTrait;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static BEAM_ARCHETYPE_BEAMS: RefCell<BTreeMap<String, Rc<BeamArchetype>>> = RefCell::new(Default::default());
}

#[derive(Default)]
pub struct BeamArchetype {
    pub this: Weak<Self>,
    pub nickname: RefCell<CacheString>,
    pub r#type: Cell<BeamType>,
    pub head_texture: Cell<BeamHeadTexture>,
    pub trail_texture: Cell<BeamTrailTexture>,
    pub tip_color: Cell<Vector>,
    pub tail_color: Cell<Vector>,
    pub core_color: Cell<Vector>,
    pub secondary_core_color: Cell<Vector>,
    pub outer_color: Cell<Vector>,
    pub secondary_outer_color: Cell<Vector>,
    pub head_brightness: Cell<f32>,
    pub trail_brightness: Cell<f32>,
    pub tip_length: Cell<f32>,
    pub tail_length: Cell<f32>,
    pub core_length: Cell<f32>,
    pub core_width: Cell<f32>,
    pub secondary_core_width: Cell<f32>,
    pub head_width: Cell<f32>,
    pub flash_size: Cell<f32>,
}

impl BeamArchetype {
    pub fn with_beams<R>(f: impl FnOnce(&RefCell<BTreeMap<String, Rc<BeamArchetype>>>) -> R) -> R {
        BEAM_ARCHETYPE_BEAMS.with(f)
    }
    pub fn new() -> Rc<Self> {
        let white = Vector::new(1.0, 1.0, 1.0);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: RefCell::new(CacheString::new()),
            r#type: Default::default(),
            head_texture: Default::default(),
            trail_texture: Default::default(),
            tip_color: Cell::new(white),
            tail_color: Cell::new(white),
            core_color: Cell::new(white),
            secondary_core_color: Cell::new(white),
            outer_color: Cell::new(white),
            secondary_outer_color: Cell::new(white),
            head_brightness: Cell::new(1.0),
            trail_brightness: Cell::new(1.0),
            tip_length: Cell::new(1.0),
            tail_length: Cell::new(1.0),
            core_length: Cell::new(1.0),
            core_width: Cell::new(1.0),
            secondary_core_width: Cell::new(1.0),
            head_width: Cell::new(1.0),
            flash_size: Cell::new(1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_section(ini: &mut IniReader) {
        let mut beam: Option<Rc<BeamArchetype>> = None;

        while ini.read_value() {
            if ini.is_value("nickname") {
                let nickname = CacheString::new_text(Some(&ini.value()));
                let found = Self::with_beams(|beams| {
                    beams
                        .borrow_mut()
                        .entry(nickname.value())
                        .or_insert_with(Self::new)
                        .clone()
                });
                *found.nickname.borrow_mut() = nickname;
                if ini.is_header("BeamSpear") {
                    found.r#type.set(BeamType::Spear);
                } else if ini.is_header("BeamBolt") {
                    found.r#type.set(BeamType::Bolt);
                }
                beam = Some(found);
            } else if let Some(beam) = &beam {
                beam.read(ini);
            }
        }

        if let Some(beam) = beam {
            beam.validate();
        }
    }
    pub fn find(nickname: &CacheString) -> Option<Rc<BeamArchetype>> {
        Self::with_beams(|beams| beams.borrow().get(&nickname.value).cloned())
    }
    pub fn read(&self, ini: &mut IniReader) {
        if ini.is_value("tip_color") {
            self.tip_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("tail_color") {
            self.tail_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("core_color") {
            self.core_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("sec_core_color") {
            self.secondary_core_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("outter_color") {
            self.outer_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("sec_outter_color") {
            self.secondary_outer_color.set(ini.get_vector() / 255.0);
        } else if ini.is_value("tip_length") {
            self.tip_length.set(ini.get_float(0));
        } else if ini.is_value("tail_length") {
            self.tail_length.set(ini.get_float(0));
        } else if ini.is_value("core_length") {
            self.core_length.set(ini.get_float(0));
        } else if ini.is_value("core_width") {
            self.core_width.set(ini.get_float(0));
        } else if ini.is_value("sec_core_width") {
            self.secondary_core_width.set(ini.get_float(0));
        } else if ini.is_value("head_brightness") {
            self.head_brightness.set(ini.get_float(0));
        } else if ini.is_value("trail_brightness") {
            self.trail_brightness.set(ini.get_float(0));
        } else if ini.is_value("flash_size") {
            self.flash_size.set(ini.get_float(0));
        } else if ini.is_value("head_width") {
            self.head_width.set(ini.get_float(0));
        } else if ini.is_value("head_texture") {
            self.head_texture.set(if ini.value() == "ball" {
                BeamHeadTexture::Ball
            } else {
                BeamHeadTexture::Star
            });
        } else if ini.is_value("trail_texture") {
            self.trail_texture.set(if ini.value() == "thin" {
                BeamTrailTexture::Thin
            } else {
                BeamTrailTexture::Wide
            });
        }
    }
    pub fn validate(&self) {
        fn raise(value: &Cell<f32>, minimum: f32) {
            if value.get() < minimum {
                value.set(minimum);
            }
        }
        fn limit(value: &Cell<f32>) {
            if value.get() < 0.01 {
                value.set(0.01);
            } else if value.get() > 1.0 {
                value.set(1.0);
            }
        }

        raise(&self.tip_length, self.core_width.get());
        match self.r#type.get() {
            BeamType::Spear => raise(&self.tail_length, self.core_width.get()),
            BeamType::Bolt => raise(&self.tail_length, self.secondary_core_width.get()),
        }
        raise(&self.head_width, self.core_width.get());
        limit(&self.head_brightness);
        limit(&self.trail_brightness);
    }
}
