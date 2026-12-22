use crate::common::NicknameId;
use indexmap::IndexMap;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static RTC_SLIDER_SETTINGS: RefCell<IndexMap<u32, Rc<RtcSliderSliderSetting>>> = RefCell::new(Default::default());
    static RTC_SLIDER_SLIDER: Cell<f32> = const { Cell::new(0.0) };
}

pub struct RtcSlider;

impl RtcSlider {
    pub fn with_settings<R>(
        f: impl FnOnce(&RefCell<IndexMap<u32, Rc<RtcSliderSliderSetting>>>) -> R,
    ) -> R {
        RTC_SLIDER_SETTINGS.with(f)
    }
    pub fn static_slider() -> f32 {
        RTC_SLIDER_SLIDER.with(Cell::get)
    }
    pub fn set_static_slider(value: f32) {
        RTC_SLIDER_SLIDER.with(|cell| cell.set(value));
    }
    pub fn load(file_name: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file_name) {
            Log::error(&format!(
                "Cannot open rtc performance slider ini file {file_name}"
            ));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("RtcSlider") {
                Log::warning(&format!(
                    "Invalid header {} in rtc performance slider ini file {file_name}",
                    ini.header()
                ));
                continue;
            }
            while ini.read_value() {
                let set = ini.is_value("set");
                if !set && !ini.is_value("set_less") {
                    Log::warning(&format!(
                        "Invalid value {} in rtc performance slider ini file {file_name}",
                        ini.value()
                    ));
                    continue;
                }
                if ini.is_empty(0) || ini.is_empty(1) {
                    Log::warning(&format!(
                        "Invalid syntax {} in rtc performance slider ini file {file_name}",
                        ini.line()
                    ));
                    continue;
                }
                let name_crc = NicknameId::create(Some(&ini.get_string(0)));
                let threshold = ini.get_float(1);
                RtcSlider::with_settings(|settings| {
                    settings.borrow_mut().entry(name_crc).or_insert_with(|| {
                        Rc::new_cyclic(|this| RtcSliderSliderSetting {
                            this: this.clone(),
                            threshold,
                            enabled_below_threshold: !set,
                        })
                    });
                });
            }
        }
    }
    pub fn is_enabled(name: Option<&str>) -> bool {
        let Some(setting) = RtcSlider::find_setting(NicknameId::create(name)) else {
            Log::warning(&format!(
                "Cannot find performance slider setting for name {}",
                name.unwrap_or("")
            ));
            return true;
        };
        setting.is_enabled(RtcSlider::static_slider())
    }
    pub fn is_enabled_name_crc(name_crc: u32) -> bool {
        if name_crc == 0 {
            return true;
        }
        let Some(setting) = RtcSlider::find_setting(name_crc) else {
            Log::warning(&format!(
                "Cannot find performance slider setting for name_crc {name_crc}"
            ));
            return true;
        };
        setting.is_enabled(RtcSlider::static_slider())
    }
    pub fn set_slider(value: f32) {
        RtcSlider::set_static_slider(value);
    }
    pub fn get_fps_cap() -> f32 {
        if RtcSlider::is_enabled(Some("fps_20_cap")) {
            return 20.0;
        }
        if RtcSlider::is_enabled(Some("fps_30_cap")) {
            return 30.0;
        }
        RtcSlider::get_default_fps_cap()
    }
    pub fn get_default_fps_cap() -> f32 {
        200.0
    }
    pub fn find_setting(name_crc: u32) -> Option<Rc<RtcSliderSliderSetting>> {
        RtcSlider::with_settings(|settings| settings.borrow().get(&name_crc).cloned())
    }
}

#[derive(Default)]
pub struct RtcSliderSliderSetting {
    pub this: Weak<Self>,
    pub threshold: f32,
    pub enabled_below_threshold: bool,
}

impl RtcSliderSliderSetting {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            threshold: Default::default(),
            enabled_below_threshold: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn is_enabled(&self, value: f32) -> bool {
        if self.enabled_below_threshold {
            value < self.threshold
        } else {
            value >= self.threshold
        }
    }
}
