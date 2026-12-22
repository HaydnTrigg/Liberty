use crate::client_census::ClientCensus;
use crate::common::LibraryTexture;
use crate::common::QuadBlend;
use crate::common::QuadCache;
use crate::common::QuadGroup;
use crate::common::QuadImage;
use crate::common::QuadRect;
use crate::common::Rgba;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::interface::ButtonIcon;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::CompareFunction;
use liberty_graphics::ScopedState;
use liberty_platform::eq_ignore_case;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static BUTTON_ICONS_ICONS: RefCell<Vec<Rc<ButtonIcon>>> = RefCell::new(Default::default());
    static BUTTON_ICONS_SHAPES: Rc<dyn ShapeMap> = ButtonIcons::initial_shapes();
    static BUTTON_ICONS_QUAD_GROUP: Cell<QuadGroup> = Cell::new(QuadGroup::new_name("buttons"));
    static BUTTON_ICONS_LOADED: Cell<bool> = Cell::new(Default::default());
}

pub struct ButtonIcons;

impl ButtonIcons {
    pub fn with_icons<R>(f: impl FnOnce(&RefCell<Vec<Rc<ButtonIcon>>>) -> R) -> R {
        BUTTON_ICONS_ICONS.with(f)
    }
    fn initial_shapes() -> Rc<dyn ShapeMap> {
        ShapeMapBase::new_rc()
    }
    pub fn shapes() -> Rc<dyn ShapeMap> {
        BUTTON_ICONS_SHAPES.with(Clone::clone)
    }
    pub fn quad_group() -> QuadGroup {
        BUTTON_ICONS_QUAD_GROUP.with(Cell::get)
    }
    pub fn set_quad_group(value: QuadGroup) {
        BUTTON_ICONS_QUAD_GROUP.with(|cell| cell.set(value));
    }
    pub fn loaded() -> bool {
        BUTTON_ICONS_LOADED.with(Cell::get)
    }
    pub fn set_loaded(value: bool) {
        BUTTON_ICONS_LOADED.with(|cell| cell.set(value));
    }
    pub const EDGE: f32 = 0.00390625;
    pub fn draw(
        camera: Rc<dyn IRenderCamera>,
        icon: Option<&Rc<ButtonIcon>>,
        position: Vector,
        color: Rgba,
        size: f32,
        orientation: i32,
        angle: f32,
    ) -> bool {
        let Some((icon, shape)) = icon.and_then(|icon| Some((icon, icon.shape.as_ref()?))) else {
            return false;
        };

        let image = QuadImage::from_frame(&shape.texture().frame(0));

        let left = icon.texture_u + Self::EDGE;
        let top = icon.texture_v + Self::EDGE;
        let right = icon.size + icon.texture_u - Self::EDGE;
        let bottom = icon.size + icon.texture_v - Self::EDGE;
        match orientation {
            0 => image.uv.set(QuadRect {
                x0: left,
                y0: top,
                x1: right,
                y1: bottom,
            }),
            1 => image.uv.set(QuadRect {
                x0: right,
                y0: top,
                x1: left,
                y1: bottom,
            }),
            2 => image.uv.set(QuadRect {
                x0: left,
                y0: bottom,
                x1: right,
                y1: top,
            }),
            3 => image.uv.set(QuadRect {
                x0: right,
                y0: bottom,
                x1: left,
                y1: top,
            }),
            _ => {}
        }

        QuadCache::set_group(Self::quad_group());
        QuadCache::get_batch(&image, QuadBlend::Alpha, true);
        QuadCache::add_billboard(&camera, position, Rgba::to_argb(color), size, angle);
        true
    }
    pub fn load() {
        if !Self::loaded() {
            Self::read();
        }
    }
    pub fn flush() {
        let pipeline = RenderHost::pipeline();
        let _z_function = ScopedState::new(
            &pipeline,
            |states| &mut states.z_function,
            CompareFunction::Always,
        );
        let _z_write = ScopedState::new(&pipeline, |states| &mut states.z_write_enable, false);
        QuadCache::flush(&pipeline, Self::quad_group());
    }
    pub fn unload() {
        Self::with_icons(|icons| icons.borrow_mut().clear());
        Self::shapes().unload();
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        Self::load();
        census.section(Some("client.button"));
        ClientCensus::write_shape_map(census, "button.shape", &Self::shapes());
        let icons = Self::with_icons(|icons| icons.borrow().clone());
        for (icon_index, icon) in icons.iter().enumerate() {
            let scope = CensusScope::new(census.clone(), &format!("button.icon[{icon_index}]"));
            census.text(Some("name"), Some(&icon.name));
            census.real(Some("u"), icon.texture_u);
            census.real(Some("v"), icon.texture_v);
            census.real(Some("size"), icon.size);

            let mut shape = None;
            for (name, candidate) in Self::shapes().get_enumerator() {
                if icon
                    .shape
                    .as_ref()
                    .is_some_and(|shape| Rc::ptr_eq(shape, &candidate))
                {
                    shape = Some(name);
                }
            }
            census.text(Some("shape"), shape.as_deref());
            census.real(Some("scale"), icon.scale);
            scope.dispose();
        }
        let count_scope = CensusScope::new(census.clone(), "button.icon");
        census.integer(Some("count"), icons.len() as i64);
        count_scope.dispose();
    }
    pub fn read() {
        Self::set_loaded(true);

        let shapes = Self::shapes();
        shapes.load("Interface\\ButtonTextures.ini");
        let montage32 = shapes.find_shape(Some("Montage32"));
        let montage64 = shapes.find_shape(Some("Montage64"));
        let targeting_elements = shapes.find_shape(Some("HUD_targetingelement"));
        let talk_elements = shapes.find_shape(Some("HUD_talkelement"));

        let path = DataFolder::path("interface\\ButtonMontage.ini");

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Montage") {
                continue;
            }

            let mut texture_u: f32 = 0.0;
            let mut texture_v: f32 = 0.0;
            let mut step: f32 = 0.0;
            let mut size = 0;
            let mut texture = 0;
            while ini.read_value() {
                if ini.is_value("size") {
                    size = ini.get_int(0);
                    let count = if size > 0 { 256 / size } else { 4 };
                    step = 1.0 / count as f32;
                    texture_u = 0.0;
                    texture_v = 0.0;
                } else if ini.is_value("texture") {
                    texture = ini.get_int(0);
                } else if !ini.is_value("num_pages") {
                    let mut shape = None;
                    if texture == 2 {
                        shape = targeting_elements.clone();
                    } else if texture == 3 {
                        shape = talk_elements.clone();
                        step = 0.5;
                    } else if size == 32 {
                        shape = montage32.clone();
                    } else if size == 64 {
                        shape = montage64.clone();
                    }

                    let scale = if ini.is_empty(1) {
                        0.0
                    } else {
                        ini.get_number(1) as f32
                    };
                    let icon = ButtonIcon::new(
                        ini.name().to_string(),
                        texture_u,
                        texture_v,
                        step,
                        shape,
                        scale,
                    );
                    Self::with_icons(|icons| icons.borrow_mut().push(icon));

                    texture_u += step;
                    if texture_u > 0.99 {
                        texture_u = 0.0;
                        texture_v += step;
                        if texture_v > 0.99 {
                            texture_v = 0.0;
                        }
                    }
                }
            }
        }
    }
    pub fn find(name: Option<&str>) -> Option<Rc<ButtonIcon>> {
        Self::load();
        let name = name?;
        Self::with_icons(|icons| {
            icons
                .borrow()
                .iter()
                .find(|icon| eq_ignore_case(&icon.name, name))
                .cloned()
        })
    }
}
