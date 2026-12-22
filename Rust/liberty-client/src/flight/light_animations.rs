use crate::common::Rgb;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_platform::FloatConversion;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LIGHT_ANIMATIONS_ANIMATIONS: RefCell<Vec<Rc<LightAnimationsAnimation>>> = RefCell::new(Default::default());
}

pub struct LightAnimations;

impl LightAnimations {
    pub fn with_animations<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<LightAnimationsAnimation>>>) -> R,
    ) -> R {
        LIGHT_ANIMATIONS_ANIMATIONS.with(f)
    }
    pub fn load_animations(file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("LightAnim") {
                continue;
            }

            let animation = LightAnimationsAnimation::new();
            while ini.read_value() {
                if ini.is_value("name") {
                    *animation.name.borrow_mut() = ini.value();
                } else if ini.is_value("frame") {
                    let frame = LightAnimationsAnimationFrame::new();
                    frame.time.set(ini.get_number(0) as f32);
                    frame.color.set(Rgb {
                        r: FloatConversion::double_to_int(ini.get_number(1)) as u8,
                        g: FloatConversion::double_to_int(ini.get_number(2)) as u8,
                        b: FloatConversion::double_to_int(ini.get_number(3)) as u8,
                    });
                    frame.range.set(ini.get_number(4) as f32);
                    if frame.range.get() <= 0.0 {
                        frame.range.set(0.01);
                    }
                    frame.last.set(0);
                    animation.frames.borrow_mut().push(frame);
                }
            }
            if let Some(frame) = animation.frames.borrow().last() {
                frame.last.set(-1);
            }
            Self::with_animations(|animations| animations.borrow_mut().push(animation));
        }
    }
    pub fn free_animations() {
        Self::with_animations(|animations| animations.borrow_mut().clear());
    }
    pub fn find_animation(name: Option<&str>) -> Option<Rc<LightAnimationsAnimation>> {
        let name = name?;
        Self::with_animations(|animations| {
            animations
                .borrow()
                .iter()
                .find(|animation| eq_ignore_case(&animation.name.borrow(), name))
                .cloned()
        })
    }
    pub fn census_animations(census: &Rc<CensusWriter>) {
        let load = Self::with_animations(|animations| animations.borrow().is_empty());
        if load {
            let path = DataFolder::path("fx\\lightanim.ini");
            Self::load_animations(&path);
        }

        census.section(Some("client.light_anim"));
        let animations = Self::with_animations(|animations| animations.borrow().clone());
        for (animation_index, animation) in animations.iter().enumerate() {
            let _scope =
                CensusScope::new(census.clone(), &format!("light_anim[{animation_index}]"));
            census.text(Some("name"), Some(&animation.name.borrow()));
            let frames = animation.frames.borrow();
            census.integer(Some("frame.count"), frames.len() as i64);
            for (frame_index, frame) in frames.iter().enumerate() {
                let _element = CensusScope::new(census.clone(), &format!("frame[{frame_index}]"));
                census.real(Some("time"), frame.time.get());
                census.integer(Some("color.r"), i64::from(frame.color.get().r));
                census.integer(Some("color.g"), i64::from(frame.color.get().g));
                census.integer(Some("color.b"), i64::from(frame.color.get().b));
                census.real(Some("range"), frame.range.get());
                census.integer(Some("last"), i64::from(frame.last.get()));
            }
        }
        {
            let _scope = CensusScope::new(census.clone(), "light_anim");
            census.integer(Some("count"), animations.len() as i64);
        }

        if load {
            Self::free_animations();
        }
    }
}

#[derive(Default)]
pub struct LightAnimationsAnimationFrame {
    pub this: Weak<Self>,
    pub time: Cell<f32>,
    pub color: Cell<Rgb>,
    pub range: Cell<f32>,
    pub last: Cell<i32>,
}

impl LightAnimationsAnimationFrame {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            time: Cell::new(Default::default()),
            color: Cell::new(Default::default()),
            range: Cell::new(Default::default()),
            last: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn copy_from(&self, other: &Rc<LightAnimationsAnimationFrame>) {
        self.time.set(other.time.get());
        self.color.set(other.color.get());
        self.range.set(other.range.get());
        self.last.set(other.last.get());
    }
}

#[derive(Default)]
pub struct LightAnimationsAnimation {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub frames: RefCell<Vec<Rc<LightAnimationsAnimationFrame>>>,
    pub buffers: RefCell<VecDeque<Vec<Rc<LightAnimationsAnimationFrame>>>>,
}

impl LightAnimationsAnimation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new("".to_string()),
            frames: RefCell::new(Default::default()),
            buffers: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_buffer(&self) -> Vec<Rc<LightAnimationsAnimationFrame>> {
        if let Some(buffer) = self.buffers.borrow_mut().pop_front() {
            return buffer;
        }
        self.frames
            .borrow()
            .iter()
            .map(|_| LightAnimationsAnimationFrame::new())
            .collect()
    }
    pub fn give_back(&self, buffer: Vec<Rc<LightAnimationsAnimationFrame>>) {
        self.buffers.borrow_mut().push_back(buffer);
    }
}
