use crate::common::CameraDistances;
use crate::common::EngineCamera;
use crate::common::OpenGl;
use crate::flight::AsteroidFields;
use crate::flight::CameraNebula;
use crate::flight::ClientGameObject;
use crate::flight::ClientSolar;
use crate::flight::LodLevel;
use crate::flight::NebulaView;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::ObjectLod;
use crate::flight::PlanetaryRings;
use crate::flight::StarEffects;
use crate::flight::client_game_object::ClientObjectCast;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SimpleObject;
use liberty_game::common::Solar;
use liberty_graphics::CompareFunction;
use liberty_platform::ListSort;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static DEPTH_SORT_LISTS: Rc<DepthSortItemLists> = DepthSort::initial_lists();
    static DEPTH_SORT_LISTS_2: RefCell<Vec<Vec<Rc<dyn DepthSortItem>>>> = RefCell::new((0..DepthSortListIndex::Count as i32).map(|_| Vec::new()).collect());
}

pub struct DepthSort;

impl DepthSort {
    fn initial_lists() -> Rc<DepthSortItemLists> {
        DepthSortItemLists::new()
    }
    pub fn lists() -> Rc<DepthSortItemLists> {
        DEPTH_SORT_LISTS.with(Clone::clone)
    }
    pub fn with_static_lists<R>(
        f: impl FnOnce(&RefCell<Vec<Vec<Rc<dyn DepthSortItem>>>>) -> R,
    ) -> R {
        DEPTH_SORT_LISTS_2.with(f)
    }
    pub fn shutdown() {
        Self::lists().clear();
    }
}

#[derive(Default)]
pub struct DepthSortItemBase {
    pub distance_squared: Cell<f32>,
}

impl DepthSortItemBase {
    pub fn new() -> Self {
        Self {
            distance_squared: Cell::new(Default::default()),
        }
    }
}

pub trait DepthSortItem: Any {
    fn depth_sort_item_base(&self) -> &DepthSortItemBase;
    fn depth_sort_item_rc(&self) -> Rc<dyn DepthSortItem>;
    fn render(&self, camera: &Rc<dyn IRenderCamera>);
}

pub struct DepthSortObjectItem {
    pub this: Weak<Self>,
    pub base: DepthSortItemBase,
    pub object: Rc<dyn ClientGameObject>,
    pub lod: Rc<ObjectLod>,
}

impl DepthSortObjectItem {
    pub fn new(
        distance_squared: f32,
        object: Rc<dyn ClientGameObject>,
        lod: Rc<ObjectLod>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: DepthSortItemBase {
                distance_squared: Cell::new(distance_squared),
            },
            object,
            lod,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl DepthSortItem for DepthSortObjectItem {
    fn depth_sort_item_base(&self) -> &DepthSortItemBase {
        &self.base
    }
    fn depth_sort_item_rc(&self) -> Rc<dyn DepthSortItem> {
        self.rc()
    }
    fn render(&self, camera: &Rc<dyn IRenderCamera>) {
        self.object
            .draw(camera, &ObjectLod::duplicate(&self.lod), None);
    }
}

#[derive(Default)]
pub struct DepthSortItemLists {
    pub this: Weak<Self>,
    pub far_distance: Cell<f32>,
}

impl DepthSortItemLists {
    pub const HIDDEN_IMMERSION: f32 = 0.25;
    pub const NEAR_DISTANCE_SQUARED: f32 = 40000.0;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            far_distance: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        let lists = DEPTH_SORT_LISTS_2.with(|cell| {
            cell.borrow_mut()
                .iter_mut()
                .map(std::mem::take)
                .collect::<Vec<_>>()
        });
        drop(lists);
    }
    pub fn sort(&self) {
        DEPTH_SORT_LISTS_2.with(|cell| {
            for list in cell.borrow_mut().iter_mut() {
                ListSort::sort_as_visual_cpp(list, |first, second| {
                    first.depth_sort_item_base().distance_squared.get()
                        > second.depth_sort_item_base().distance_squared.get()
                });
            }
        });
    }
    pub fn add_near(&self, item: &Rc<dyn DepthSortItem>) {
        Self::add(DepthSortListIndex::Near, item);
    }
    pub fn add_far(&self, item: &Rc<dyn DepthSortItem>) {
        Self::add(DepthSortListIndex::Far, item);
    }
    pub fn add_object(&self, object: &Rc<dyn ClientGameObject>, camera: &Rc<dyn EngineCamera>) {
        let render_camera: Rc<dyn IRenderCamera> = camera.clone();
        let offset = object.get_position() - camera.position();
        let mut distance_squared = offset.x * offset.x + offset.y * offset.y + offset.z * offset.z;
        let kind = object.client_game_object_base().kind;

        let fade_distance = CameraDistances::fade_distance();
        if distance_squared >= fade_distance * fade_distance {
            if kind == ObjectKind::Solar && CameraNebula::state() != NebulaView::Inside {
                camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
                let far_lod = object.get_lod(&render_camera, None);
                camera.set_clip(camera.z_near(), self.far_distance.get());
                if far_lod.visibility.get() >= Visibility::PartiallyVisible
                    && far_lod.level.get() < LodLevel::BeyondLodRange
                {
                    let mut immersion = 0.0;
                    if object.get_zone(&mut immersion).is_none() {
                        let item: Rc<dyn DepthSortItem> = DepthSortObjectItem::new(
                            distance_squared,
                            object.clone(),
                            ObjectLod::duplicate(&far_lod),
                        );
                        Self::add(DepthSortListIndex::Far, &item);
                    }
                }
            }
            return;
        }

        if kind == ObjectKind::Solar
            && object
                .required_common_object()
                .downcast::<Solar>()
                .expect("Specified cast is not valid.")
                .simple_object_base()
                .r#type
                .get()
                .is_planetary()
            && object
                .require_client::<ClientSolar>()
                .star
                .borrow()
                .is_none()
        {
            let mut center = Vector::default();
            let radius = object.get_radius(&mut center);
            distance_squared -= radius * radius;
        }

        let mut list = DepthSortListIndex::Near;
        let current = CameraNebula::with_current(|cell| cell.borrow().clone());
        if let Some(current) = &current {
            let mut immersion = 0.0;
            let zone = object.get_zone(&mut immersion);
            if !zone.is_some_and(|zone| Rc::ptr_eq(&zone, current)) {
                if immersion > Self::HIDDEN_IMMERSION {
                    return;
                }
                immersion = 0.0;
            } else if immersion > 0.0 {
                list = DepthSortListIndex::Nebula;
            }

            if CameraNebula::state() == NebulaView::Inside {
                if immersion <= 0.0 {
                    return;
                }
            } else if CameraNebula::state() == NebulaView::None {
                if immersion >= 1.0 {
                    return;
                }
            } else if immersion >= 1.0 && distance_squared > CameraNebula::fade_distance_squared() {
                return;
            }
        }

        let lod = object.get_lod(&render_camera, None);
        if lod.visibility.get() < Visibility::PartiallyVisible
            || lod.level.get() >= LodLevel::BeyondLodRange
        {
            return;
        }

        if distance_squared < Self::NEAR_DISTANCE_SQUARED {
            list = if CameraNebula::state() != NebulaView::None {
                DepthSortListIndex::Nebula
            } else {
                DepthSortListIndex::Near
            };
        }

        let equipped = ReadOnlySpaceObject::get_common_object(&**object)
            .and_then(|common| common.as_equipped_object());
        if let Some(equipped) = equipped
            && equipped.game_object_base().archetype.borrow().is_some()
            && equipped
                .equipped_archetype()
                .archetype_equipped_object_base()
                .nomad
                .get()
        {
            list = if list == DepthSortListIndex::Near {
                DepthSortListIndex::Nomad
            } else {
                DepthSortListIndex::NomadNebula
            };
        }

        let item: Rc<dyn DepthSortItem> =
            DepthSortObjectItem::new(distance_squared, object.clone(), ObjectLod::duplicate(&lod));
        Self::add(list, &item);
    }
    pub fn add_objects(&self, kind: ObjectKind, camera: &Rc<dyn EngineCamera>) {
        let mut object = ObjectDatabase::first(kind);
        while let Some(current) = object {
            self.add_object(&current, camera);
            object = current.client_game_object_base().next.borrow().clone();
        }
    }
    pub fn draw_list(
        &self,
        camera: &Rc<dyn EngineCamera>,
        list: DepthSortListIndex,
        no_depth: bool,
    ) {
        let render_camera: Rc<dyn IRenderCamera> = camera.clone();
        OpenGl::perspective_camera(Some(&render_camera));
        let items = DEPTH_SORT_LISTS_2.with(|cell| cell.borrow()[list as usize].clone());
        for item in items {
            if no_depth {
                Self::set_depth(false);
            }
            item.render(&render_camera);
            RenderHost::batcher().flush(true);
        }
        if no_depth {
            Self::set_depth(true);
        }
    }
    pub fn draw_far(&self, camera: &Rc<dyn EngineCamera>) {
        if DEPTH_SORT_LISTS_2
            .with(|cell| !cell.borrow()[DepthSortListIndex::Far as usize].is_empty())
        {
            Self::set_depth(false);
            camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
            self.draw_list(camera, DepthSortListIndex::Far, true);
        }
    }
    pub fn draw(&self, camera: &Rc<dyn EngineCamera>) {
        let render_camera: Rc<dyn IRenderCamera> = camera.clone();
        camera.set_clip(camera.z_near(), self.far_distance.get());
        Self::set_depth(true);
        RenderHost::pipeline().borrow_mut().states().z_function = CompareFunction::LessEqual;

        if CameraNebula::state() == NebulaView::None {
            if CameraNebula::with_current(|cell| cell.borrow().is_some()) {
                camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
                CameraNebula::required_current().draw_exterior(&render_camera);
                camera.set_clip(camera.z_near(), self.far_distance.get());
                self.draw_list(camera, DepthSortListIndex::Nebula, false);
                camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
                CameraNebula::required_current().draw_interior(&render_camera);
                camera.set_clip(camera.z_near(), self.far_distance.get());
            }
            self.draw_list(camera, DepthSortListIndex::Near, false);
            PlanetaryRings::draw_clouds(&render_camera);
            AsteroidFields::draw(&render_camera);
            self.draw_list(camera, DepthSortListIndex::Nomad, false);
            return;
        }

        self.draw_list(camera, DepthSortListIndex::Near, false);
        self.draw_list(camera, DepthSortListIndex::Nomad, false);
        if CameraNebula::state() == NebulaView::Near {
            camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
            CameraNebula::required_current().draw_exterior(&render_camera);
            camera.set_clip(camera.z_near(), self.far_distance.get());
        }
        CameraNebula::required_current().draw_fog(&render_camera);

        let stars = StarEffects::stars();
        for star in stars {
            let nebula = CameraNebula::required_current();
            let size = nebula.sun_burnthrough_scaler.get();
            let alpha = nebula.sun_burnthrough_intensity.get() * nebula.fog_amount.get();
            star.draw_parts(&render_camera, alpha, size);
        }

        if CameraNebula::state() == NebulaView::Near {
            camera.set_clip(camera.z_near(), CameraDistances::MAX_Z_FAR);
            CameraNebula::required_current().draw_interior(&render_camera);
            camera.set_clip(camera.z_near(), self.far_distance.get());
        }
        self.draw_list(camera, DepthSortListIndex::Nebula, false);
        CameraNebula::required_current().draw_zone_shell(&render_camera);
        AsteroidFields::draw(&render_camera);
        self.draw_list(camera, DepthSortListIndex::NomadNebula, false);
        CameraNebula::required_current().draw_clouds(&render_camera);
    }
    pub fn add(list: DepthSortListIndex, item: &Rc<dyn DepthSortItem>) {
        DEPTH_SORT_LISTS_2.with(|cell| cell.borrow_mut()[list as usize].push(item.clone()));
    }
    pub fn set_depth(enabled: bool) {
        let pipeline = RenderHost::pipeline();
        let mut pipeline = pipeline.borrow_mut();
        pipeline.states().z_enable = enabled;
        pipeline.states().z_write_enable = enabled;
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum DepthSortListIndex {
    #[default]
    Near = 0,
    Nebula = 1,
    Far = 2,
    Nomad = 3,
    NomadNebula = 4,
    Count = 5,
}
