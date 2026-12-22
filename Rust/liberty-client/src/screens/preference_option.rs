use crate::PerformanceOptions;
use liberty_files::ini::IniReader;
use liberty_game::common::StringId;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PreferenceOption {
    pub this: Weak<Self>,
    pub ids: Cell<StringId>,
    pub tool_tip_ids: Cell<StringId>,
    pub default_percent: Cell<i32>,
    pub detail_from: Cell<i32>,
    pub detail_to: Cell<i32>,
    pub is_slider: Cell<bool>,
    pub gray_in_game: Cell<bool>,
    pub name_only: Cell<bool>,
}

impl PreferenceOption {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ids: Cell::new(StringId::Invalid),
            tool_tip_ids: Cell::new(StringId::Invalid),
            default_percent: Cell::new(-1),
            detail_from: Cell::new(-1),
            detail_to: Cell::new(-1),
            is_slider: Cell::new(false),
            gray_in_game: Cell::new(false),
            name_only: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<PreferenceOption> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<PreferenceOption>) {
        self.ids.set(other.ids.get());
        self.tool_tip_ids.set(other.tool_tip_ids.get());
        self.default_percent.set(other.default_percent.get());
        self.detail_from.set(other.detail_from.get());
        self.detail_to.set(other.detail_to.get());
        self.is_slider.set(other.is_slider.get());
        self.gray_in_game.set(other.gray_in_game.get());
        self.name_only.set(other.name_only.get());
    }
    pub fn read(&self, ini: &mut IniReader, apply: bool) {
        let count = ini.parameter_count() as i32;
        self.ids.set(StringId(ini.get_int(0) as u32));
        if count > 1 {
            self.tool_tip_ids.set(StringId(ini.get_int(1) as u32));
            self.default_percent.set(ini.get_int(2));
            self.is_slider.set(ini.get_bool(3));
            self.gray_in_game.set(ini.get_bool(4));
            if count > 5 {
                self.detail_from.set(ini.get_int(5));
                self.detail_to.set(ini.get_int(6));
            }
        } else {
            self.name_only.set(true);
        }
        if apply && let Some(callback) = PerformanceOptions::find_callback_ids_name(self.ids.get())
        {
            callback
                .performance_options_callback_class_base()
                .value
                .set((self.default_percent.get() as f64 * 0.01) as f32);
        }
    }
}
