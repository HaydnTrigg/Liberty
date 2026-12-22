use crate::ClientConfig;
use crate::ConfigOption;
use crate::common::ObjectHandle;
use crate::common::Required;
use crate::flight::StarSphereModel;
use liberty_engine::cameras::IRenderCamera;
use liberty_files::ini::IniReader;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct StarSphere {
    pub this: Weak<Self>,
    pub nebulae: Rc<StarSphereModel>,
    pub basic_stars: Rc<StarSphereModel>,
    pub complex_stars: Rc<StarSphereModel>,
    pub loaded_detail: Cell<i32>,
    pub wanted_detail: Cell<i32>,
}

impl StarSphere {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nebulae: StarSphereModel::new(),
            basic_stars: StarSphereModel::new(),
            complex_stars: StarSphereModel::new(),
            loaded_detail: Cell::new(0),
            wanted_detail: Cell::new(3),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update(&self) {
        if self.wanted_detail.get() != self.loaded_detail.get() {
            match self.wanted_detail.get() {
                1 => {
                    self.nebulae.load();
                    self.basic_stars.unload();
                    self.complex_stars.unload();
                }
                2 => {
                    self.nebulae.load();
                    self.basic_stars.load();
                    self.complex_stars.unload();
                }
                3 => {
                    self.nebulae.load();
                    self.basic_stars.unload();
                    self.complex_stars.load();
                }
                _ => {
                    self.nebulae.unload();
                    self.basic_stars.unload();
                    self.complex_stars.unload();
                }
            }

            self.loaded_detail.set(self.wanted_detail.get());
        }
    }
    pub fn read(&self, ini: &mut IniReader) {
        self.basic_stars.file.borrow_mut().clear();
        self.complex_stars.file.borrow_mut().clear();
        self.nebulae.file.borrow_mut().clear();

        while ini.read_value() {
            if ini.is_value("basic_stars") {
                self.basic_stars.file.borrow_mut().set_value(ini.value());
            } else if ini.is_value("complex_stars") {
                self.complex_stars.file.borrow_mut().set_value(ini.value());
            } else if ini.is_value("nebulae") {
                self.nebulae.file.borrow_mut().set_value(ini.value());
            } else if ini.is_value("file") {
                self.complex_stars.file.borrow_mut().set_value(ini.value());
            }
        }
    }
    pub fn release(&self) {
        self.nebulae.unload();
        self.basic_stars.unload();
        self.complex_stars.unload();
        self.loaded_detail.set(0);
    }
    pub fn draw(&self, camera: Option<&Rc<dyn IRenderCamera>>) {
        if !ClientConfig::is_option_on(ConfigOption::Background) {
            return;
        }

        self.update();

        let appearance = RenderHost::appearance();
        for model in [&self.basic_stars, &self.complex_stars, &self.nebulae] {
            if model.is_valid() {
                let instance = model.base.instance.borrow().clone();
                appearance.render_starsphere(&*Required::require(camera), instance.as_ref());
            }
        }
    }
}
