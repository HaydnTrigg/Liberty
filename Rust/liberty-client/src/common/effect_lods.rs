use crate::flight::EffectLodType;
use crate::flight::EffectType;
use crate::flight::EffectTypes;
use liberty_engine::cameras::IRenderCamera;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static EFFECT_LODS_SCREEN_SIZES: RefCell<Vec<Rc<EffectLodsScreenSizes>>> = RefCell::new((0..=EffectLodType::SmallDistant as i32).map(|_| EffectLodsScreenSizes::new()).collect());
}

pub struct EffectLods;

impl EffectLods {
    pub const TYPE_NAMES: [&'static str; 7] = [
        "none",
        "lod_type_trail",
        "lod_type_weapon",
        "lod_type_small",
        "lod_type_medium",
        "lod_type_large",
        "lod_type_small_distant",
    ];
    pub fn with_screen_sizes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<EffectLodsScreenSizes>>>) -> R,
    ) -> R {
        EFFECT_LODS_SCREEN_SIZES.with(f)
    }
    pub fn read_section(ini: &mut IniReader) {
        if !ini.read_value() || !ini.is_value("type") {
            return;
        }

        let r#type = ini.value();
        let index = (EffectLodType::Trail as usize..=EffectLodType::SmallDistant as usize)
            .find(|index| eq_ignore_case(&r#type, Self::TYPE_NAMES[*index]));
        let Some(index) = index else {
            Log::error(&format!("invalid LOD type ({})", r#type));
            return;
        };
        let lod = Self::with_screen_sizes(|sizes| sizes.borrow()[index].clone());

        while ini.read_value() {
            if ini.is_value("max_lod_screen_size") {
                lod.max_lod_screen_size.set(ini.get_float(0));
            } else if ini.is_value("min_lod_screen_size") {
                lod.min_lod_screen_size.set(ini.get_float(0));
            } else if ini.is_value("min_screen_size") {
                lod.min_screen_size.set(ini.get_float(0));
            }
        }
    }
    pub fn get_scale(
        effect_type: EffectType,
        camera: &Rc<dyn IRenderCamera>,
        distance: f32,
        scale: &mut f32,
    ) -> bool {
        if let Some(definition) = EffectTypes::get(effect_type)
            && definition.lod_type.get() != EffectLodType::None
        {
            let sizes = Self::with_screen_sizes(|sizes| {
                sizes.borrow()[definition.lod_type.get() as usize].clone()
            });
            return sizes.get_scale(camera, distance, definition.radius.get(), scale);
        }

        *scale = 1.0;
        true
    }
}

#[derive(Default)]
pub struct EffectLodsScreenSizes {
    pub this: Weak<Self>,
    pub max_lod_screen_size: Cell<f32>,
    pub min_lod_screen_size: Cell<f32>,
    pub min_screen_size: Cell<f32>,
}

impl EffectLodsScreenSizes {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            max_lod_screen_size: Cell::new(-1.0),
            min_lod_screen_size: Cell::new(-1.0),
            min_screen_size: Cell::new(-1.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_scale(
        &self,
        camera: &Rc<dyn IRenderCamera>,
        distance: f32,
        radius: f32,
        scale: &mut f32,
    ) -> bool {
        if f64::from(distance) < 1e-5 {
            *scale = 1.0;
            return true;
        }

        let size = camera.horizontal_projection_constant() * camera.z_near() * (radius / distance);
        let visible = size > self.min_screen_size.get();
        if !visible {
            *scale = 0.0;
        } else {
            let fraction = (size - self.min_lod_screen_size.get())
                / (self.max_lod_screen_size.get() - self.min_lod_screen_size.get());
            *scale = fraction.clamp(0.0, 1.0);
        }
        visible
    }
}
