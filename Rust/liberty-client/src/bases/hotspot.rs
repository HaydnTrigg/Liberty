use crate::bases::HotspotMouse;
use crate::bases::HotspotMouseEvent;
use crate::bases::SupportObject;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ScreenProjection;
use liberty_game::common::ScreenRectangle;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Point;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static HOTSPOT_ALL: RefCell<Option<Vec<Rc<dyn Hotspot>>>> = RefCell::new(Default::default());
}

pub struct HotspotBase {
    pub owner: RefCell<Option<Rc<dyn SupportObject>>>,
    pub enabled: Cell<bool>,
    pub rect: Cell<ScreenRectangle>,
    pub target: Rc<dyn SupportObject>,
}

impl HotspotBase {
    pub fn with_static_all<R>(f: impl FnOnce(&RefCell<Option<Vec<Rc<dyn Hotspot>>>>) -> R) -> R {
        HOTSPOT_ALL.with(f)
    }
    pub fn new(target: Rc<dyn SupportObject>) -> Self {
        let mut rect = ScreenRectangle::new();
        rect.initialize(0, 0, 0, 0);
        Self {
            owner: RefCell::new(None),
            enabled: Cell::new(false),
            rect: Cell::new(rect),
            target,
        }
    }
    pub fn register(hotspot: &Rc<dyn Hotspot>) {
        Self::with_static_all(|all| {
            all.borrow_mut()
                .get_or_insert_with(Vec::new)
                .push(hotspot.clone())
        });
    }
    pub fn find(point: Point, found: &mut Option<Rc<dyn Hotspot>>) {
        let mut best: Option<Rc<dyn Hotspot>> = None;
        let mut best_distance = 0.0f32;
        for hotspot in Self::all() {
            let rect = hotspot.hotspot_base().rect.get();
            if !hotspot.hotspot_base().enabled.get() || !rect.point_is_inside(point.x, point.y) {
                continue;
            }
            let (center_x, center_y) = rect.get_center();
            let mut distance = 1.0f32;
            let width = rect.get_width();
            let height = rect.get_height();
            if width > 0 && height > 0 {
                let offset_x = (point.x - center_x) as f32 / width as f32;
                let offset_y = (point.y - center_y) as f32 / height as f32;
                distance = offset_x * offset_x + offset_y * offset_y;
            }
            if best.is_none() || distance < best_distance {
                best_distance = distance;
                best = Some(hotspot);
            }
        }
        *found = best;
    }
    pub fn report_leaks() {
        for _hotspot in Self::all() {
            Log::warning("hotspot = Liberty.Client.Bases.CharacterHotspot id = -1 not freed");
        }
    }
    pub fn all() -> Vec<Rc<dyn Hotspot>> {
        Self::with_static_all(|all| all.borrow_mut().get_or_insert_with(Vec::new).clone())
    }
}

pub trait Hotspot: Any {
    fn hotspot_base(&self) -> &HotspotBase;
    fn hotspot_rc(&self) -> Rc<dyn Hotspot>;
    fn delete(&self) {
        hotspot_delete(self)
    }
    fn notify(&self, event: HotspotMouseEvent) {
        let owner = self.hotspot_base().owner.borrow().clone();
        let Some(owner) = owner else {
            return;
        };
        match event {
            HotspotMouseEvent::Enter => owner.on_hotspot_enter(),
            HotspotMouseEvent::Leave => owner.on_hotspot_leave(),
            HotspotMouseEvent::Click => owner.on_hotspot_click(),
        }
    }
    fn update_rect(&self, camera: &Rc<dyn IRenderCamera>) {
        let b = self.hotspot_base();
        let position = b
            .target
            .get_instance()
            .map_or(Vector::default(), |instance| instance.position());
        let (mut x, mut y, mut radius) = (0.0f32, 0.0f32, 0.0f32);
        if ScreenProjection::get_bounding_circle(camera, position, 1.0, &mut x, &mut y, &mut radius)
        {
            let left = FloatConversion::double_to_int(
                (x as f64 - radius as f64 * (1.2f32 as f64 * 0.5) + 0.5).floor(),
            );
            let top = FloatConversion::double_to_int(((y - radius) as f64 + 0.5).floor());
            let width = FloatConversion::double_to_int(((radius * 1.2) as f64 + 0.5).floor());
            let height = FloatConversion::double_to_int(((radius * 2.0) as f64 + 0.5).floor());
            b.rect.set(ScreenRectangle::new_i32_i32_i32_i32(
                left, top, width, height,
            ));
        } else {
            b.rect.set(ScreenRectangle::new());
        }
    }
}

pub fn hotspot_delete<This: Hotspot + ?Sized>(this: &This) {
    let hotspot = this.hotspot_rc();
    HotspotMouse::release_hotspot(Some(&hotspot));
    HotspotBase::with_static_all(|all| {
        let mut all = all.borrow_mut();
        let all = all.get_or_insert_with(Vec::new);
        if let Some(index) = all.iter().position(|entry| Rc::ptr_eq(entry, &hotspot)) {
            all.remove(index);
        }
    });
}
