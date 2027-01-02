use crate::common::DisplayManager;
use crate::interface::EventIHandler;
use crate::interface::IWindowSetup;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::UIFastTableCreate;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCast;
use crate::interface::WindowManager;
use crate::interface::window3d_delete;
use crate::interface::window3d_on_close;
use crate::interface::window3d_setup;
use glam::{Affine3, Mat3, Vec2, Vec3};
use liberty_files::ini::Numbers;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::DataFiles;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UI_PAGE_CENSUS_PAGES: RefCell<Vec<Option<String>>> = RefCell::new(vec![
        Some("Interface\\intro\\PAGE_ServerSelect.page".to_string()),
        Some("Interface\\intro\\PAGE_AccountSelect.page".to_string()),
        Some("Interface\\intro\\PAGE_CharacterSelect.page".to_string()),
        Some("Interface\\intro\\PAGE_CharSelectSingle.page".to_string()),
        Some("Interface\\intro\\PAGE_CharacterCreate.page".to_string()),
    ]);
}

#[derive(Clone, Copy)]
pub struct ControlBounds {
    pub x: f32,
    pub y: f32,
    pub width: f32,
    pub height: f32,
}

pub struct UIPage;

impl UIPage {
    pub fn with_census_pages<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        UI_PAGE_CENSUS_PAGES.with(f)
    }
    pub const PAGE_DEPTH_OFFSET: f32 = -1.0e-08;
    pub const DEFAULT_MODEL: &str = "<default>";
    pub const NO_MODEL: &str = "<none>";
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.page"));
        let files = Self::with_census_pages(|pages| pages.borrow().clone());
        for file in files {
            let loader = UIPagePageLoader::new();
            let loaded = loader.load(file.as_deref());
            let _scope = CensusScope::new(
                census.clone(),
                &format!("page {}", file.as_deref().unwrap_or("")),
            );
            census.flag(Some("loaded"), loaded);
            let mut index = 0;
            let controls = loader.controls.borrow().clone();
            for control in controls {
                let _element = CensusScope::new(census.clone(), &format!("control[{}]", index));
                index += 1;
                let control_type = control.r#type.borrow().clone();
                census.text(Some("type"), Some(&control_type));
                census.text(Some("name"), Some(&control.name.borrow()));
                census.real(Some("x"), control.x.get());
                census.real(Some("y"), control.y.get());

                let size = control.parameters.borrow().clone();
                census.real(
                    Some("params.width"),
                    size.ui_page_size_parameters_base().width.get(),
                );
                census.real(
                    Some("params.height"),
                    size.ui_page_size_parameters_base().height.get(),
                );
                let r#type = control_type.as_str();
                if r#type == "UIStaticText" || r#type == "UITextEdit" || r#type == "UITextMsgButton"
                {
                    let text = Self::text_parameters(size.clone() as Rc<dyn Any>);
                    census.wide(
                        Some("params.text"),
                        Some(&text.ui_page_text_parameters_base().text.borrow()),
                    );
                }
                if r#type == "UITextMsgButton" {
                    let button = Self::cast_parameters::<UIPageTextMessageButtonParameters>(
                        size.clone() as Rc<dyn Any>,
                    );
                    census.integer(Some("params.message"), button.message.get() as i64);
                    census.integer_value(Some("params.ids"), button.ids.get());
                    census.text(Some("params.model"), button.model.borrow().as_deref());
                } else if r#type == "UIWinObject" {
                    let window_object = Self::cast_parameters::<UIPageWindowObjectParameters>(
                        size.clone() as Rc<dyn Any>,
                    );
                    census.text(Some("params.file"), window_object.file.borrow().as_deref());
                    census.real(Some("params.distance"), window_object.distance.get());
                } else if r#type == "UIFastTable" {
                    let table = Self::table_parameters(size.clone() as Rc<dyn Any>);
                    census.integer(
                        Some("params.rows"),
                        table.ui_page_table_parameters_base().rows.get() as i64,
                    );
                    census.integer(
                        Some("params.columns"),
                        table.ui_page_table_parameters_base().columns.get() as i64,
                    );
                } else if r#type == "UIScroll" || r#type == "UICycle" {
                    let scroll = Self::cast_parameters::<UIPageScrollParameters>(
                        size.clone() as Rc<dyn Any>
                    );
                    census.real(Some("params.first"), scroll.first.get());
                    census.real(Some("params.last"), scroll.last.get());
                    census.real(Some("params.page"), scroll.page.get());
                    census.real(Some("params.step"), scroll.step.get());
                    census.flag(Some("params.horizontal"), scroll.horizontal.get());
                }
            }
            census.integer(Some("control.count"), index as i64);
        }
    }
    pub fn cast_parameters<T: 'static>(parameters: Rc<dyn Any>) -> Rc<T> {
        parameters
            .downcast::<T>()
            .unwrap_or_else(|_| panic!("Unable to cast the page parameters."))
    }
    pub fn size_parameters(any: Rc<dyn Any>) -> Rc<dyn UIPageSizeParameters> {
        let any = match any.downcast::<UIPageSizeParametersBase>() {
            Ok(size) => return size,
            Err(any) => any,
        };
        let any = match any.downcast::<UIPageWindowObjectParameters>() {
            Ok(window_object) => return window_object,
            Err(any) => any,
        };
        let any = match any.downcast::<UIPageScrollParameters>() {
            Ok(scroll) => return scroll,
            Err(any) => any,
        };
        let any = match any.downcast::<UIPageTableParametersBase>() {
            Ok(table) => return table,
            Err(any) => any,
        };
        let any = match any.downcast::<UIFastTableCreate>() {
            Ok(create) => return create,
            Err(any) => any,
        };
        Self::text_parameters(any)
    }
    pub fn text_parameters(any: Rc<dyn Any>) -> Rc<dyn UIPageTextParameters> {
        match any.downcast::<UIPageTextParametersBase>() {
            Ok(text) => text,
            Err(any) => match any.downcast::<UIPageTextMessageButtonParameters>() {
                Ok(button) => button,
                Err(_) => panic!("Unable to cast the page parameters."),
            },
        }
    }
    pub fn table_parameters(any: Rc<dyn Any>) -> Rc<dyn UIPageTableParameters> {
        match any.downcast::<UIPageTableParametersBase>() {
            Ok(table) => table,
            Err(any) => match any.downcast::<UIFastTableCreate>() {
                Ok(create) => create,
                Err(_) => panic!("Unable to cast the page parameters."),
            },
        }
    }
    pub fn create_page(
        page_description: &Rc<UIPagePageDescription>,
        page_transform: Affine3,
        parent: Option<&Rc<dyn Window3D>>,
    ) -> Option<Rc<dyn UIPageIUIPage>> {
        let page = UIPagePage::new();
        if !page.initialize(page_description, page_transform, parent) {
            page.delete();
            return None;
        }
        Some(page)
    }
    pub fn copy_wide_string(text: &str) -> String {
        let copy: Vec<u16> = text
            .encode_utf16()
            .map(|character| character as u8 as i8 as i16 as u16)
            .collect();
        String::from_utf16_lossy(&copy)
    }
    pub fn add_control<TParameters: UIPageSizeParameters + 'static>(
        controls: &mut Vec<Rc<UIPageControlDescription>>,
        r#type: String,
        name: String,
        bounds: ControlBounds,
        make: fn() -> Rc<TParameters>,
    ) -> Rc<TParameters> {
        let ControlBounds {
            x: control_x,
            y: control_y,
            width,
            height,
        } = bounds;
        let control_description = UIPageControlDescription::new();
        control_description.x.set(control_x);
        control_description.y.set(control_y);
        *control_description.r#type.borrow_mut() = r#type;
        *control_description.name.borrow_mut() = name;

        let parameters = make();
        *control_description.parameters.borrow_mut() = parameters.clone();
        parameters.ui_page_size_parameters_base().width.set(width);
        parameters.ui_page_size_parameters_base().height.set(height);
        controls.push(control_description);
        parameters
    }
}

pub struct UIPageControlDescription {
    pub this: Weak<Self>,
    pub r#type: RefCell<String>,
    pub parameters: RefCell<Rc<dyn UIPageSizeParameters>>,
    pub name: RefCell<String>,
    pub x: Cell<f32>,
    pub y: Cell<f32>,
}

impl UIPageControlDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            r#type: RefCell::new(String::new()),
            parameters: RefCell::new(UIPageSizeParametersBase::new_rc()),
            name: RefCell::new(String::new()),
            x: Cell::new(0.0),
            y: Cell::new(0.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct UIPagePageDescription {
    pub this: Weak<Self>,
    pub controls: RefCell<Option<Vec<Option<Rc<UIPageControlDescription>>>>>,
}

impl UIPagePageDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            controls: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn zero(&self) {
        *self.controls.borrow_mut() = None;
    }
}

#[derive(Default)]
pub struct UIPageSizeParametersBase {
    pub this: Weak<Self>,
    pub width: Cell<f32>,
    pub height: Cell<f32>,
}

impl UIPageSizeParametersBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            width: Cell::new(Default::default()),
            height: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait UIPageSizeParameters: Any + IWindowSetup {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase;
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters>;
}

impl UIPageSizeParameters for UIPageSizeParametersBase {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        self
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageSizeParametersBase {}

#[derive(Default)]
pub struct UIPageTextParametersBase {
    pub this: Weak<Self>,
    pub base: UIPageSizeParametersBase,
    pub text: RefCell<String>,
}

impl UIPageTextParametersBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: UIPageSizeParametersBase::new(),
            text: RefCell::new("".to_string()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait UIPageTextParameters: UIPageSizeParameters {
    fn ui_page_text_parameters_base(&self) -> &UIPageTextParametersBase;
    fn ui_page_text_parameters_rc(&self) -> Rc<dyn UIPageTextParameters>;
}

impl UIPageSizeParameters for UIPageTextParametersBase {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl UIPageTextParameters for UIPageTextParametersBase {
    fn ui_page_text_parameters_base(&self) -> &UIPageTextParametersBase {
        self
    }
    fn ui_page_text_parameters_rc(&self) -> Rc<dyn UIPageTextParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageTextParametersBase {}

#[derive(Default)]
pub struct UIPageTextMessageButtonParameters {
    pub this: Weak<Self>,
    pub base: UIPageTextParametersBase,
    pub message: Cell<i32>,
    pub ids: Cell<StringId>,
    pub model: RefCell<Option<String>>,
}

impl UIPageTextMessageButtonParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageTextParametersBase::new(),
            message: Cell::new(Default::default()),
            ids: Cell::new(Default::default()),
            model: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIPageSizeParameters for UIPageTextMessageButtonParameters {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl UIPageTextParameters for UIPageTextMessageButtonParameters {
    fn ui_page_text_parameters_base(&self) -> &UIPageTextParametersBase {
        &self.base
    }
    fn ui_page_text_parameters_rc(&self) -> Rc<dyn UIPageTextParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageTextMessageButtonParameters {}

#[derive(Default)]
pub struct UIPageWindowObjectParameters {
    pub this: Weak<Self>,
    pub base: UIPageSizeParametersBase,
    pub file: RefCell<Option<String>>,
    pub distance: Cell<f32>,
}

impl UIPageWindowObjectParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageSizeParametersBase::new(),
            file: RefCell::new(Default::default()),
            distance: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIPageSizeParameters for UIPageWindowObjectParameters {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageWindowObjectParameters {}

#[derive(Default)]
pub struct UIPageTableParametersBase {
    pub this: Weak<Self>,
    pub base: UIPageSizeParametersBase,
    pub rows: Cell<u32>,
    pub columns: Cell<u32>,
}

impl UIPageTableParametersBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: UIPageSizeParametersBase::new(),
            rows: Cell::new(Default::default()),
            columns: Cell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait UIPageTableParameters: UIPageSizeParameters {
    fn ui_page_table_parameters_base(&self) -> &UIPageTableParametersBase;
    fn ui_page_table_parameters_rc(&self) -> Rc<dyn UIPageTableParameters>;
}

impl UIPageSizeParameters for UIPageTableParametersBase {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl UIPageTableParameters for UIPageTableParametersBase {
    fn ui_page_table_parameters_base(&self) -> &UIPageTableParametersBase {
        self
    }
    fn ui_page_table_parameters_rc(&self) -> Rc<dyn UIPageTableParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageTableParametersBase {}

#[derive(Default)]
pub struct UIPageScrollParameters {
    pub this: Weak<Self>,
    pub base: UIPageSizeParametersBase,
    pub first: Cell<f32>,
    pub last: Cell<f32>,
    pub page: Cell<f32>,
    pub step: Cell<f32>,
    pub horizontal: Cell<bool>,
}

impl UIPageScrollParameters {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageSizeParametersBase::new(),
            first: Cell::new(Default::default()),
            last: Cell::new(Default::default()),
            page: Cell::new(Default::default()),
            step: Cell::new(Default::default()),
            horizontal: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIPageSizeParameters for UIPageScrollParameters {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIPageScrollParameters {}

pub struct UIPagePageLoader {
    pub this: Weak<Self>,
    pub controls: RefCell<Vec<Rc<UIPageControlDescription>>>,
    pub page: Rc<UIPagePageDescription>,
}

impl UIPagePageLoader {
    pub fn new() -> Rc<Self> {
        let loader = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            controls: RefCell::new(Vec::new()),
            page: UIPagePageDescription::new(),
        });
        loader.page.zero();
        loader
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.controls.borrow_mut().clear();
        self.page.zero();
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn load(&self, filename: Option<&str>) -> bool {
        let mut result = false;

        self.clear();

        let mut content = String::new();
        if DataFiles::read(filename, &mut content) {
            let mut r#type = String::new();
            let mut name = String::new();
            let mut text;
            let mut model;
            let (mut control_x, mut control_y, mut width, mut height) =
                (0.0f32, 0.0f32, 0.0f32, 0.0f32);

            result = true;
            let mut controls = self.controls.borrow_mut();
            for line in DataFiles::read_text_lines(&content, 256) {
                match line.encode_utf16().next() {
                    None => continue,
                    Some(character)
                        if character == '#' as u16
                            || UIPagePageLoaderLineReader::is_space(character) =>
                    {
                        continue;
                    }
                    _ => {}
                }
                if UIPagePageLoaderLineReader::new(line.clone())
                    .word(&mut r#type)
                    .count()
                    != 1
                {
                    continue;
                }

                text = String::new();

                if r#type == "UIStaticText" || r#type == "UITextEdit" {
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .quote()
                        .quoted(&mut text)
                        .count();
                    if count != 6 && count != 7 {
                        result = false;
                        break;
                    }

                    let text_parameters = UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageTextParametersBase::new_rc,
                    );
                    *text_parameters.text.borrow_mut() = UIPage::copy_wide_string(&text);
                } else if r#type == "UITextMsgButton" {
                    let mut message = 0.0f32;
                    model = String::new();
                    let mut ids = 0i32;
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .quote()
                        .quoted(&mut text)
                        .quote()
                        .number(&mut message)
                        .quote()
                        .quoted(&mut model)
                        .quote()
                        .integer(&mut ids)
                        .count();
                    if !(7..=10).contains(&count) {
                        result = false;
                        break;
                    }

                    let button_parameters = UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageTextMessageButtonParameters::new,
                    );
                    *button_parameters.base.text.borrow_mut() = UIPage::copy_wide_string(&text);
                    button_parameters
                        .message
                        .set(FloatConversion::float_to_int(message));
                    button_parameters.ids.set(StringId(ids as u32));
                    if model == UIPage::NO_MODEL {
                        *button_parameters.model.borrow_mut() = None;
                    } else if !model.is_empty() && model != UIPage::DEFAULT_MODEL {
                        *button_parameters.model.borrow_mut() = Some(model.clone());
                    } else {
                        *button_parameters.model.borrow_mut() =
                            Some(UIPage::DEFAULT_MODEL.to_string());
                    }
                } else if r#type == "UIListBox"
                    || r#type == "UIWinDeform"
                    || r#type == "UIRichTextWin"
                    || r#type == "UIShipViewControl"
                {
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .count();
                    if count != 6 {
                        result = false;
                        break;
                    }

                    UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageSizeParametersBase::new_rc,
                    );
                } else if r#type == "UIWinObject" {
                    let mut distance = 0.0f32;
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .number(&mut distance)
                        .word(&mut text)
                        .count();
                    if count != 8 {
                        result = false;
                        break;
                    }

                    let object_parameters = UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageWindowObjectParameters::new,
                    );
                    *object_parameters.file.borrow_mut() = Some(text.clone());
                    object_parameters.distance.set(distance);
                } else if r#type == "UIFastTable" {
                    let (mut rows, mut columns) = (0.0f32, 0.0f32);
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .number(&mut rows)
                        .number(&mut columns)
                        .count();
                    if count != 8 {
                        result = false;
                        break;
                    }

                    let table_parameters = UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageTableParametersBase::new_rc,
                    );
                    table_parameters
                        .columns
                        .set(FloatConversion::float_to_long(columns) as u32);
                    table_parameters
                        .rows
                        .set(FloatConversion::float_to_long(rows) as u32);
                } else if r#type == "UIScroll" || r#type == "UICycle" {
                    let (mut first, mut last, mut page_size, mut step) =
                        (0.0f32, 0.0f32, 0.0f32, 0.0f32);
                    let mut horizontal = 0i32;
                    let count = UIPagePageLoaderLineReader::new(line.clone())
                        .word(&mut r#type)
                        .word(&mut name)
                        .number(&mut control_x)
                        .number(&mut control_y)
                        .number(&mut width)
                        .number(&mut height)
                        .number(&mut first)
                        .number(&mut last)
                        .number(&mut page_size)
                        .number(&mut step)
                        .integer(&mut horizontal)
                        .count();
                    if count != 10 && count != 11 {
                        result = false;
                        break;
                    }

                    let scroll_parameters = UIPage::add_control(
                        &mut controls,
                        r#type.clone(),
                        name.clone(),
                        ControlBounds {
                            x: control_x,
                            y: control_y,
                            width,
                            height,
                        },
                        UIPageScrollParameters::new,
                    );
                    scroll_parameters.first.set(first);
                    scroll_parameters.last.set(last);
                    scroll_parameters.page.set(page_size);
                    scroll_parameters.step.set(step);
                    scroll_parameters.horizontal.set(horizontal != 0);
                } else {
                    result = false;
                    break;
                }
            }

            if result {
                self.publish(&controls);
            }
        }

        result
    }
    pub fn add_button(&self, name: &str, bounds: ControlBounds, message: i32, ids: StringId) {
        let mut controls = self.controls.borrow_mut();
        let button_parameters = UIPage::add_control(
            &mut controls,
            "UITextMsgButton".to_string(),
            name.to_string(),
            bounds,
            UIPageTextMessageButtonParameters::new,
        );
        button_parameters.message.set(message);
        button_parameters.ids.set(ids);
        *button_parameters.model.borrow_mut() = Some(UIPage::DEFAULT_MODEL.to_string());
        self.publish(&controls);
    }
    fn publish(&self, controls: &[Rc<UIPageControlDescription>]) {
        let mut page_controls: Vec<Option<Rc<UIPageControlDescription>>> =
            controls.iter().cloned().map(Some).collect();
        page_controls.push(None);
        *self.page.controls.borrow_mut() = Some(page_controls);
    }
}

#[derive(Default)]
pub struct UIPagePageLoaderLineReader {
    pub this: Weak<Self>,
    position: Cell<i32>,
    failed: Cell<bool>,
    pub count: Cell<i32>,
    line: Vec<u16>,
}

impl UIPagePageLoaderLineReader {
    pub fn new(line: String) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            position: Cell::new(Default::default()),
            failed: Cell::new(Default::default()),
            count: Cell::new(Default::default()),
            line: line.encode_utf16().collect(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count(&self) -> i32 {
        self.count.get()
    }
    pub fn set_count(&self, value: i32) {
        self.count.set(value);
    }
    pub fn is_space(character: u16) -> bool {
        character == ' ' as u16 || (0x09..=0x0D).contains(&character)
    }
    fn at(&self, index: i32) -> Option<u16> {
        if index >= 0 && (index as usize) < self.line.len() {
            Some(self.line[index as usize])
        } else {
            None
        }
    }
    fn is_digit_at(&self, index: i32) -> bool {
        self.at(index)
            .is_some_and(|character| (0x30..=0x39).contains(&character))
    }
    fn text(&self, start: i32, end: i32) -> String {
        String::from_utf16_lossy(&self.line[start as usize..end as usize])
    }
    pub fn word(&self, word: &mut String) -> Rc<UIPagePageLoaderLineReader> {
        if self.failed.get() {
            return self.rc();
        }
        self.skip_space();
        let start = self.position.get();
        while self
            .at(self.position.get())
            .is_some_and(|character| !Self::is_space(character))
        {
            self.position.set(self.position.get() + 1);
        }
        let value = self.text(start, self.position.get());
        self.read(start, word, value)
    }
    pub fn number(&self, value: &mut f32) -> Rc<UIPagePageLoaderLineReader> {
        if self.failed.get() {
            return self.rc();
        }
        self.skip_space();
        let start = self.position.get();
        self.position.set(self.number_end(start, true));
        if self.position.get() == start {
            return self.read(start, value, 0.0f32);
        }
        let parsed = self
            .text(start, self.position.get())
            .parse::<f64>()
            .unwrap_or_else(|_| panic!("The input string was not in a correct format."))
            as f32;
        self.read(start, value, parsed)
    }
    pub fn integer(&self, value: &mut i32) -> Rc<UIPagePageLoaderLineReader> {
        if self.failed.get() {
            return self.rc();
        }
        self.skip_space();
        let start = self.position.get();
        self.position.set(self.number_end(start, false));
        let parsed = Numbers::parse_clamped_int(&self.text(start, self.position.get()));
        self.read(start, value, parsed)
    }
    pub fn quote(&self) -> Rc<UIPagePageLoaderLineReader> {
        if self.failed.get() {
            return self.rc();
        }
        self.skip_space();
        if self.at(self.position.get()) == Some('"' as u16) {
            self.position.set(self.position.get() + 1);
        } else {
            self.failed.set(true);
        }
        self.rc()
    }
    pub fn quoted(&self, text: &mut String) -> Rc<UIPagePageLoaderLineReader> {
        if self.failed.get() {
            return self.rc();
        }
        let start = self.position.get();
        let quote = self.line[start as usize..]
            .iter()
            .position(|&character| character == '"' as u16);
        self.position.set(match quote {
            Some(offset) => start + offset as i32,
            None => self.line.len() as i32,
        });
        let value = self.text(start, self.position.get());
        self.read(start, text, value)
    }
    fn read<T: 'static>(
        &self,
        start: i32,
        target: &mut T,
        value: T,
    ) -> Rc<UIPagePageLoaderLineReader> {
        if self.position.get() == start {
            self.failed.set(true);
            return self.rc();
        }
        *target = value;
        self.count.set(self.count.get() + 1);
        self.rc()
    }
    fn skip_space(&self) {
        while self.at(self.position.get()).is_some_and(Self::is_space) {
            self.position.set(self.position.get() + 1);
        }
    }
    fn is_sign_at(&self, index: i32) -> bool {
        self.at(index)
            .is_some_and(|character| character == '+' as u16 || character == '-' as u16)
    }
    fn number_end(&self, start: i32, fraction: bool) -> i32 {
        let mut index = start;
        if self.is_sign_at(index) {
            index += 1;
        }
        let mut digits = 0;
        while self.is_digit_at(index) {
            index += 1;
            digits += 1;
        }
        if fraction && self.at(index) == Some('.' as u16) {
            index += 1;
            while self.is_digit_at(index) {
                index += 1;
                digits += 1;
            }
        }
        if digits == 0 {
            return start;
        }
        if fraction
            && self
                .at(index)
                .is_some_and(|character| character == 'e' as u16 || character == 'E' as u16)
        {
            let mut exponent = index + 1;
            if self.is_sign_at(exponent) {
                exponent += 1;
            }
            if self.is_digit_at(exponent) {
                index = exponent;
                while self.is_digit_at(index) {
                    index += 1;
                }
            }
        }
        index
    }
}

pub trait UIPageIUIPage: Any {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>>;
}

#[derive(Default)]
pub struct UIPageMasterWindowBase {
    pub this: Weak<Self>,
    pub base: Window3DBase,
    pub description: RefCell<Option<Rc<UIPagePageDescription>>>,
    pub page: RefCell<Option<Rc<dyn UIPageIUIPage>>>,
}

impl UIPageMasterWindowBase {
    pub fn new(page_description: Option<Rc<UIPagePageDescription>>) -> Self {
        Self {
            this: Weak::new(),
            base: Window3DBase::new(),
            description: RefCell::new(page_description),
            page: RefCell::new(None),
        }
    }
    pub fn new_rc(page_description: Option<Rc<UIPagePageDescription>>) -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new(page_description);
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait UIPageMasterWindow: Window3D + UIPageIUIPage + EventIHandler {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase;
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow>;
    fn require_window<T: WindowCast + ?Sized>(&self, name: &str) -> Rc<T>
    where
        Self: Sized,
    {
        self.find(name)
            .and_then(|window| T::cast_window(&window))
            .unwrap_or_else(|| panic!("The page has no {name} window."))
    }
}

fn ui_page_master_window_delete_page(page: Option<Rc<dyn UIPageIUIPage>>) {
    if let Some(page) = page.and_then(|page| (page as Rc<dyn Any>).downcast::<UIPagePage>().ok()) {
        page.delete();
    }
}

pub fn ui_page_master_window_handle<This: UIPageMasterWindow + ?Sized>(
    _this: &This,
    _event: UserCommand,
) -> bool {
    false
}

pub fn ui_page_master_window_delete<This: UIPageMasterWindow + ?Sized>(this: &This) {
    let page = this.ui_page_master_window_base().page.borrow().clone();
    ui_page_master_window_delete_page(page);
    *this.ui_page_master_window_base().page.borrow_mut() = None;
    <dyn EventIHandler>::destruct(&(this.ui_page_master_window_rc() as Rc<dyn EventIHandler>));
    window3d_delete(this);
}

pub fn ui_page_master_window_find<This: UIPageMasterWindow + ?Sized>(
    this: &This,
    name: &str,
) -> Option<Rc<dyn Window3D>> {
    let page = this.ui_page_master_window_base().page.borrow().clone();
    match page {
        Some(page) => page.find(name),
        None => None,
    }
}

pub fn ui_page_master_window_setup<This: UIPageMasterWindow + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    window3d_setup(this, parent, setup);

    let description = this
        .ui_page_master_window_base()
        .description
        .borrow()
        .clone();
    let Some(description) = description else {
        return false;
    };

    let camera = WindowManager::get_camera();
    let mut top_left = Vec3::default();
    camera.screen_to_point(&mut top_left, Vec2::ZERO);
    let mut bottom_right = Vec3::default();
    camera.screen_to_point(
        &mut bottom_right,
        Vec2::new(
            DisplayManager::layout_width() as f32,
            DisplayManager::layout_height() as f32,
        ),
    );

    let height = top_left.y - bottom_right.y;
    let mut page_transform = Affine3::from_mat3_translation(
        Mat3::from_cols(
            Vec3::new(height, 0.0, 0.0),
            Vec3::new(0.0, height, 0.0),
            Vec3::new(0.0, 0.0, 1.0),
        ),
        Vec3::new(0.0, 0.0, 0.0),
    );
    page_transform.translation = Vec3::new(0.0, 0.0, UIPage::PAGE_DEPTH_OFFSET + top_left.z);
    let page = UIPage::create_page(&description, page_transform, Some(&this.window3d_rc()));
    let created = page.is_some();
    *this.ui_page_master_window_base().page.borrow_mut() = page;
    created
}

pub fn ui_page_master_window_on_close<This: UIPageMasterWindow + ?Sized>(this: &This) {
    let page = this.ui_page_master_window_base().page.borrow().clone();
    ui_page_master_window_delete_page(page);
    *this.ui_page_master_window_base().page.borrow_mut() = None;
    window3d_on_close(this);
}

impl LinkTree<dyn Window3D> for UIPageMasterWindowBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIPageMasterWindowBase {
    fn window3d_base(&self) -> &Window3DBase {
        &self.base
    }
    fn window3d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        ui_page_master_window_delete(self)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        ui_page_master_window_setup(self, parent, setup)
    }
    fn on_close(&self) {
        ui_page_master_window_on_close(self)
    }
}

impl UIPageMasterWindow for UIPageMasterWindowBase {
    fn ui_page_master_window_base(&self) -> &UIPageMasterWindowBase {
        self
    }
    fn ui_page_master_window_rc(&self) -> Rc<dyn UIPageMasterWindow> {
        self.rc()
    }
}

impl UIPageIUIPage for UIPageMasterWindowBase {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        ui_page_master_window_find(self, name)
    }
}

impl EventIHandler for UIPageMasterWindowBase {
    fn event_handler_rc(&self) -> Rc<dyn EventIHandler> {
        self.rc()
    }
    fn handle(&self, event: UserCommand) -> bool {
        ui_page_master_window_handle(self, event)
    }
}

#[derive(Default)]
pub struct UIPagePage {
    pub this: Weak<Self>,
    windows: RefCell<BTreeMap<String, Rc<dyn Window3D>>>,
}

impl UIPagePage {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            windows: RefCell::new(BTreeMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn initialize(
        &self,
        page_description: &Rc<UIPagePageDescription>,
        page_transform: Affine3,
        parent: Option<&Rc<dyn Window3D>>,
    ) -> bool {
        self.clear();
        let controls = page_description.controls.borrow().clone();
        self.create(controls.as_deref(), parent, page_transform)
    }
    fn clear(&self) {
        let windows: Vec<Rc<dyn Window3D>> = self.windows.borrow().values().cloned().collect();
        for window in windows {
            window.delete();
        }
        self.windows.borrow_mut().clear();
    }
    fn create(
        &self,
        descriptions: Option<&[Option<Rc<UIPageControlDescription>>]>,
        parent: Option<&Rc<dyn Window3D>>,
        page_transform: Affine3,
    ) -> bool {
        let Some(descriptions) = descriptions else {
            return true;
        };

        let mut control_index = 0;
        while let Some(control_description) = &descriptions[control_index] {
            let name = control_description.name.borrow().clone();
            let r#type = control_description.r#type.borrow().clone();
            let parameters =
                control_description.parameters.borrow().clone() as Rc<dyn IWindowSetup>;
            let Some(window) = WindowManager::create_window(
                Some(name.clone()),
                Some(r#type),
                parent,
                Some(&parameters),
            ) else {
                return false;
            };

            let mut place = Affine3::IDENTITY;
            place.translation = Vec3::new(
                control_description.x.get(),
                control_description.y.get(),
                0.0,
            );
            window.place(page_transform * place);
            self.windows.borrow_mut().insert(name, window);
            control_index += 1;
        }
        true
    }
}

impl UIPageIUIPage for UIPagePage {
    fn find(&self, name: &str) -> Option<Rc<dyn Window3D>> {
        self.windows.borrow().get(name).cloned()
    }
}
