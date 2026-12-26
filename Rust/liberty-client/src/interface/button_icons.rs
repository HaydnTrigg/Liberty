use crate::client_census::ClientCensus;
use crate::common::Blend;
use crate::common::LibraryTexture;
use crate::common::Paint;
use crate::common::Rgba;
use crate::common::ShapeMap;
use crate::common::ShapeMapBase;
use crate::common::argb_color;
use crate::common::clip_rect;
use crate::common::draw_mesh;
use crate::interface::ButtonIcon;
use epaint::Color32;
use epaint::Mesh;
use epaint::Vertex;
use epaint::pos2;
use glam::Vec3;
use liberty_engine::cameras::IRenderCamera;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_graphics::PipelineTexture;
use liberty_graphics::TextureFilter;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

thread_local! {
    static BUTTON_ICONS_ICONS: RefCell<Vec<Rc<ButtonIcon>>> = RefCell::new(Default::default());
    static BUTTON_ICONS_SHAPES: Rc<dyn ShapeMap> = ButtonIcons::initial_shapes();
    static BUTTON_ICONS_BATCHES: RefCell<Vec<(PipelineTexture, Mesh)>> = const { RefCell::new(Vec::new()) };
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
        position: Vec3,
        color: Rgba,
        size: f32,
        orientation: i32,
        angle: f32,
    ) -> bool {
        let Some((icon, shape)) = icon.and_then(|icon| Some((icon, icon.shape.as_ref()?))) else {
            return false;
        };

        let frame = shape.texture().frame(0);
        let left = icon.texture_u + Self::EDGE;
        let top = icon.texture_v + Self::EDGE;
        let right = icon.size + icon.texture_u - Self::EDGE;
        let bottom = icon.size + icon.texture_v - Self::EDGE;
        let (u0, v0, u1, v1) = match orientation {
            0 => (left, top, right, bottom),
            1 => (right, top, left, bottom),
            2 => (left, bottom, right, top),
            3 => (right, bottom, left, top),
            _ => (frame.u0, frame.v0, frame.u1, frame.v1),
        };
        let uv = epaint::Rect::from_min_max(pos2(u0, v0), pos2(u1, v1));
        let texture = frame.texture();
        BUTTON_ICONS_BATCHES.with(|batches| {
            let mut batches = batches.borrow_mut();
            let index = match batches.iter().position(|(used, _)| *used == texture) {
                Some(index) => index,
                None => {
                    batches.push((texture, Mesh::default()));
                    batches.len() - 1
                }
            };
            Self::billboard(
                &mut batches[index].1,
                &camera,
                position,
                argb_color(Rgba::to_argb(color)),
                size,
                angle,
                uv,
            );
        });
        true
    }
    fn billboard(
        mesh: &mut Mesh,
        camera: &Rc<dyn IRenderCamera>,
        position: Vec3,
        color: Color32,
        size: f32,
        angle: f32,
        uv: epaint::Rect,
    ) {
        let view_point = camera.inverse_transform().transform_point3(position);
        if view_point.z - camera.z_near() >= 0.0 {
            return;
        }
        let inverse_depth = -1.0 / view_point.z;
        let pixels_per_unit_x = camera.horizontal_projection_constant() * camera.z_near();
        let pixels_per_unit_y = camera.vertical_projection_constant() * camera.z_near();
        let half_width = pixels_per_unit_x * inverse_depth * size * 0.5;
        let half_height = (pixels_per_unit_y * inverse_depth * size * 0.5).abs();
        if half_width < 1.0 {
            return;
        }
        let pane = camera.pane();
        let screen_x = (pane.right - pane.left) as f32 * 0.5
            + view_point.x * pixels_per_unit_x * inverse_depth
            + pane.left as f32;
        let screen_y = view_point.y * pixels_per_unit_y * inverse_depth
            + pane.top as f32
            + (pane.bottom - pane.top) as f32 * 0.5;
        let clip = epaint::Rect::from_min_max(
            pos2(pane.left as f32, pane.top as f32),
            pos2(pane.right as f32, pane.bottom as f32),
        );

        if angle
            .abs()
            .partial_cmp(&0.00001)
            .is_none_or(Ordering::is_le)
        {
            let round = |value: f32| (f64::from(value) + 0.5) as f32;
            let rect = epaint::Rect::from_min_max(
                pos2(round(screen_x - half_width), round(screen_y - half_height)),
                pos2(round(screen_x + half_width), round(screen_y + half_height)),
            );
            if let Some((rect, uv)) = clip_rect(rect, uv, clip) {
                mesh.add_rect_with_uv(rect, uv, color);
            }
            return;
        }

        let (sine, cosine) = angle.sin_cos();
        let width_cos = cosine * half_width;
        let width_sin = half_width * sine;
        let height_cos = cosine * half_height;
        let height_sin = sine * half_height;
        let corners = [
            (
                pos2(
                    screen_x - width_cos - height_sin,
                    width_sin + screen_y - height_cos,
                ),
                uv.left_top(),
            ),
            (
                pos2(
                    screen_x - width_cos + height_sin,
                    height_cos + width_sin + screen_y,
                ),
                uv.left_bottom(),
            ),
            (
                pos2(
                    height_sin + width_cos + screen_x,
                    screen_y - width_sin + height_cos,
                ),
                uv.right_bottom(),
            ),
            (
                pos2(
                    width_cos + screen_x - height_sin,
                    screen_y - width_sin - height_cos,
                ),
                uv.right_top(),
            ),
        ];
        if corners.iter().any(|(corner, _)| {
            corner.x < clip.min.x
                || corner.x >= clip.max.x
                || corner.y < clip.min.y
                || corner.y >= clip.max.y
        }) {
            return;
        }
        let first = mesh.vertices.len() as u32;
        for (pos, uv) in corners {
            mesh.vertices.push(Vertex { pos, uv, color });
        }
        mesh.add_triangle(first, first + 1, first + 2);
        mesh.add_triangle(first, first + 2, first + 3);
    }
    pub fn load() {
        if !Self::loaded() {
            Self::read();
        }
    }
    pub fn flush() {
        let batches =
            BUTTON_ICONS_BATCHES.with(|batches| std::mem::take(&mut *batches.borrow_mut()));
        for (texture, mesh) in batches {
            draw_mesh(
                &mesh,
                &Paint::new(texture, Blend::ALPHA, TextureFilter::Linear),
            );
        }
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
