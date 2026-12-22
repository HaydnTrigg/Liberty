use crate::common::Archetype;
use crate::common::CacheString;
use crate::common::CommonAsteroidsLootableZone;
use crate::common::Geometry;
use crate::common::GeometryBox;
use crate::common::GeometryCylinder;
use crate::common::GeometryEllipsoid;
use crate::common::GeometryOrientedBox;
use crate::common::GeometryRing;
use crate::common::GeometryScaledEllipsoid;
use crate::common::GeometrySegment;
use crate::common::GeometrySphere;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::OrientationMatrices;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::common::UniverseZone;
use crate::common::UniverseZoneBase;
use crate::common::UniverseZoneImmersion;
use crate::common::UniverseZoneImmersionBase;
use crate::common::VisitState;
use crate::common::WeightedVector;
use crate::common::ZoneProperties;
use crate::common::ZoneShape;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::ArchetypeLease;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOADED_ZONE_ZONE_SHAPES: RefCell<Vec<Rc<LoadedZoneZoneShapeName>>> = RefCell::new(LoadedZone::initial_zone_shapes());
    static LOADED_ZONE_ZONE_UNSUPPORTED: RefCell<Option<String>> = RefCell::new(Some("PCI - zone type not supported!\n".to_string()));
    static LOADED_ZONE_FIELDS: Rc<IniFields<Rc<LoadedZone>>> = LoadedZone::initial_fields();
}

pub struct LoadedZone {
    pub this: Weak<Self>,
    pub base: UniverseZoneBase,
    pub id: Cell<IdString>,
    pub system: Cell<IdString>,
    pub transform: Cell<Transform>,
    pub shape: Cell<ZoneShape>,
    pub properties: Cell<ZoneProperties>,
    pub size: Cell<Vector>,
    pub mesh: RefCell<Option<ArchetypeLease>>,
    pub edge_fraction: Cell<f32>,
    pub cached_changes_flight: Cell<i32>,
    pub drag_modifier: Cell<f32>,
    pub damage: Cell<f32>,
    pub interference: Cell<f32>,
    pub bounding_radius: Cell<f32>,
    pub music: Cell<IdString>,
    pub spacedust: RefCell<CacheString>,
    pub spacedust_max_particles: Cell<i32>,
    pub fog_color: Cell<Vector>,
    pub lootable: RefCell<Option<Rc<CommonAsteroidsLootableZone>>>,
    pub path_label: Cell<bool>,
    pub population: Rc<WeightedVector<ReputationGroupId>>,
    pub visit: Cell<VisitState>,
    pub ids_name: Cell<StringId>,
    pub ids_info: Cell<StringId>,
}

fn zone_unsupported() -> String {
    LoadedZone::with_zone_unsupported(|text| text.borrow().clone().unwrap_or_default())
}

impl LoadedZone {
    pub fn with_zone_shapes<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<LoadedZoneZoneShapeName>>>) -> R,
    ) -> R {
        LOADED_ZONE_ZONE_SHAPES.with(f)
    }
    fn initial_zone_shapes() -> Vec<Rc<LoadedZoneZoneShapeName>> {
        [
            ("sphere", ZoneShape::Sphere),
            ("ellipsoid", ZoneShape::Ellipsoid),
            ("BOX", ZoneShape::Box),
            ("CYLINDER", ZoneShape::Cylinder),
            ("RING", ZoneShape::Ring),
            ("MESH", ZoneShape::Mesh),
        ]
        .into_iter()
        .map(|(name, shape)| {
            Rc::new_cyclic(|this| LoadedZoneZoneShapeName {
                this: this.clone(),
                name: Some(name.to_string()),
                shape,
            })
        })
        .collect()
    }
    pub const FAR_AWAY: f32 = 1.0e10;
    pub fn with_zone_unsupported<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        LOADED_ZONE_ZONE_UNSUPPORTED.with(f)
    }
    fn initial_fields() -> Rc<IniFields<Rc<LoadedZone>>> {
        IniFields::new()
            .with("nickname", |zone: &Rc<LoadedZone>, ini| {
                zone.id.set(IdString::new_name(Some(&ini.value())))
            })
            .with("name", |zone: &Rc<LoadedZone>, ini| {
                zone.id.set(IdString::new_name(Some(&ini.value())))
            })
            .with("pos", |zone: &Rc<LoadedZone>, ini| {
                let mut transform = zone.transform.get();
                transform.translation.x = ini.get_float(0);
                transform.translation.y = ini.get_float(1);
                transform.translation.z = ini.get_float(2);
                zone.transform.set(transform);
            })
            .with("rotate", |zone: &Rc<LoadedZone>, ini| {
                let angle_z = ini.get_float(2);
                let angle_y = ini.get_float(1);
                let angle_x = ini.get_float(0);
                let angles = Vector::new(angle_x, angle_y, angle_z);
                let mut transform = zone.transform.get();
                transform.orientation = OrientationMatrices::from_euler_angles(angles);
                zone.transform.set(transform);
            })
            .with("shape", |zone: &Rc<LoadedZone>, ini| {
                zone.shape
                    .set(LoadedZone::parse_zone_shape(Some(&ini.get_string(0))))
            })
            .with("size", |zone: &Rc<LoadedZone>, ini| {
                let x = ini.get_float(0);
                let y = if !ini.is_empty(1) {
                    ini.get_float(1)
                } else {
                    0.0
                };
                let z = if !ini.is_empty(2) {
                    ini.get_float(2)
                } else {
                    0.0
                };
                zone.size.set(Vector::new(x, y, z));
            })
            .with("mesh", |zone: &Rc<LoadedZone>, ini| {
                let (_, mesh) = Archetype::load(Some(&ini.value()));
                *zone.mesh.borrow_mut() = mesh;
            })
            .with("edge_fraction", |zone: &Rc<LoadedZone>, ini| {
                let fraction = ini.get_float(0);
                zone.edge_fraction.set(if fraction < 0.0 {
                    0.0
                } else if fraction < 1.0 {
                    fraction
                } else {
                    1.0
                });
            })
            .with("property_flags", |zone: &Rc<LoadedZone>, ini| {
                zone.properties
                    .set(zone.properties.get() | ZoneProperties(ini.get_int(0) as u32))
            })
            .with("property_fog_color", |zone: &Rc<LoadedZone>, ini| {
                let mut color = zone.fog_color.get();
                color.x = (ini.get_float(0) as f64 * (1.0 / 255.0)) as f32;
                color.y = (ini.get_float(1) as f64 * (1.0 / 255.0)) as f32;
                color.z = (ini.get_float(2) as f64 * (1.0 / 255.0)) as f32;
                zone.fog_color.set(color);
            })
            .with("drag_modifier", |zone: &Rc<LoadedZone>, ini| {
                let drag = ini.get_float(0);
                if drag < 1.0 {
                    Log::error(&format!(
                        "drag modifier should be >= 1.0  in zone ({}) in file ({})",
                        zone.id.get().get_string(),
                        ini.file_name()
                    ));
                }
                zone.drag_modifier.set(if drag < 1.0 { 1.0 } else { drag });
                if drag > 1.0 {
                    zone.properties
                        .set(zone.properties.get() | ZoneProperties::Drag);
                }
            })
            .with("damage", |zone: &Rc<LoadedZone>, ini| {
                zone.damage.set(ini.get_float(0));
                if zone.damage.get() > 0.0 {
                    zone.properties
                        .set(zone.properties.get() | ZoneProperties::Damage);
                }
            })
            .with("interference", |zone: &Rc<LoadedZone>, ini| {
                zone.interference.set(ini.get_float(0));
                if zone.interference.get() != 0.0 {
                    zone.properties
                        .set(zone.properties.get() | ZoneProperties::Interference);
                }
            })
            .with("music", |zone: &Rc<LoadedZone>, ini| {
                zone.music.set(IdString::new_name(Some(&ini.value())));
                zone.properties
                    .set(zone.properties.get() | ZoneProperties::Music);
            })
            .with("spacedust", |zone: &Rc<LoadedZone>, ini| {
                *zone.spacedust.borrow_mut() = CacheString::new_text(Some(&ini.value()));
                zone.properties
                    .set(zone.properties.get() | ZoneProperties::Spacedust);
            })
            .with("spacedust_maxparticles", |zone: &Rc<LoadedZone>, ini| {
                zone.spacedust_max_particles.set(ini.get_int(0))
            })
            .with("faction", |zone: &Rc<LoadedZone>, ini| {
                let faction = ReputationGroupId::from_nickname(&ini.get_string(0));
                let weight = ini.get_float(1);
                zone.population.base.borrow_mut().push((faction, weight));
            })
            .with("path_label", |zone: &Rc<LoadedZone>, _ini| {
                zone.path_label.set(true)
            })
            .with("visit", |zone: &Rc<LoadedZone>, ini| {
                zone.set_visit(VisitState(ini.get_int(0) as u8))
            })
            .with("ids_name", |zone: &Rc<LoadedZone>, ini| {
                zone.ids_name.set(StringId::from(ini.get_int(0) as u32))
            })
            .with("ids_info", |zone: &Rc<LoadedZone>, ini| {
                zone.ids_info.set(StringId::from(ini.get_int(0) as u32))
            })
    }
    fn fields() -> Rc<IniFields<Rc<LoadedZone>>> {
        LOADED_ZONE_FIELDS.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UniverseZoneBase::new(),
            id: Cell::new(IdString::default()),
            system: Cell::new(IdString::default()),
            transform: Cell::new(Transform::identity()),
            shape: Cell::new(ZoneShape::None),
            properties: Cell::new(ZoneProperties::None),
            size: Cell::new(Vector::default()),
            mesh: RefCell::new(None),
            edge_fraction: Cell::new(0.0),
            cached_changes_flight: Cell::new(-1),
            drag_modifier: Cell::new(1.0),
            damage: Cell::new(0.0),
            interference: Cell::new(0.0),
            bounding_radius: Cell::new(-1.0),
            music: Cell::new(IdString::default()),
            spacedust: RefCell::new(CacheString::default()),
            spacedust_max_particles: Cell::new(0),
            fog_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            lootable: RefCell::new(None),
            path_label: Cell::new(false),
            population: WeightedVector::new(),
            visit: Cell::new(VisitState::Zone),
            ids_name: Cell::new(StringId::None),
            ids_info: Cell::new(StringId::None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        let mesh = self.mesh.borrow_mut().take();
        if let Some(mut mesh) = mesh {
            mesh.dispose();
        }
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn parse_zone_shape(name: Option<&str>) -> ZoneShape {
        let shapes = Self::with_zone_shapes(|shapes| shapes.borrow().clone());
        for entry in &shapes {
            if let (Some(name), Some(entry_name)) = (name, entry.name.as_deref())
                && eq_ignore_case(name, entry_name)
            {
                return entry.shape;
            }
        }
        Log::warning(&format!("invalid ZoneShape '{}'", name.unwrap_or("")));
        ZoneShape::None
    }
    pub fn read(&self, ini: &mut IniReader) {
        self.properties.set(ZoneProperties::None);
        let zone = self.rc();
        let fields = Self::fields();
        while ini.read_value() {
            fields.read(ini, &zone);
        }
    }
    pub fn ring_edge(
        &self,
        local: Vector,
        circle: &mut Vector,
        direction: &mut Vector,
        distance: &mut f32,
    ) -> f32 {
        let size = self.size.get();
        *circle = Vector::new(local.x, 0.0, local.z);
        let resize = ((size.x + size.y) as f64 * 0.5) as f32;
        let inverse = resize / circle.magnitude();
        circle.x *= inverse;
        circle.y *= inverse;
        circle.z *= inverse;
        *direction = local - *circle;
        *distance = direction.magnitude();
        Geometry::try_normalize(direction);

        let half = (size.z as f64 * 0.5) as f32;
        let y = direction.y.abs();
        let corner = half / (size.x * size.x + half * half).sqrt();
        if y > corner {
            return half / y;
        }
        ((size.x - size.y) as f64 * 0.5
            / (direction.x * direction.x + direction.z * direction.z).sqrt() as f64) as f32
    }
    fn oriented_box(transform: Transform, extent: Vector) -> Rc<GeometryOrientedBox> {
        GeometryOrientedBox::new(transform, extent)
    }
}

impl UniverseZoneImmersion for LoadedZone {
    fn universe_zone_immersion_base(&self) -> &UniverseZoneImmersionBase {
        &self.base.base
    }
    fn universe_zone_immersion_rc(&self) -> Rc<dyn UniverseZoneImmersion> {
        self.rc()
    }
    fn get_immersion(&self, position: Vector) -> f32 {
        let radius = self.get_radius();
        if (position - self.transform.get().translation).magnitude_squared() > radius * radius {
            return 0.0;
        }
        let depth = self.classify_point(position);
        if depth as f64 >= 1.0 {
            return 0.0;
        }
        let edge_fraction = self.edge_fraction.get();
        if (depth as f64) < 1.0 - edge_fraction as f64 || (edge_fraction as f64) < 0.0001 {
            return 1.0;
        }
        ((1.0 - depth as f64) / edge_fraction as f64) as f32
    }
}

impl UniverseZone for LoadedZone {
    fn universe_zone_base(&self) -> &UniverseZoneBase {
        &self.base
    }
    fn universe_zone_rc(&self) -> Rc<dyn UniverseZone> {
        self.rc()
    }
    fn get_id(&self) -> u32 {
        self.id.get().id
    }
    fn get_system(&self) -> SystemId {
        SystemId::new(self.system.get().id)
    }
    fn get_transform(&self) -> Transform {
        self.transform.get()
    }
    fn get_position(&self) -> Vector {
        self.transform.get().translation
    }
    fn get_orientation(&self) -> Matrix3 {
        self.transform.get().orientation
    }
    fn get_shape(&self) -> ZoneShape {
        self.shape.get()
    }
    fn get_properties(&self) -> ZoneProperties {
        self.properties.get()
    }
    fn has_fog(&self) -> bool {
        (self.properties.get() & ZoneProperties::Fog) != ZoneProperties::None
    }
    fn get_fog_color(&self) -> Vector {
        self.fog_color.get()
    }
    fn get_size(&self) -> Vector {
        self.size.get()
    }
    fn get_radius(&self) -> f32 {
        if self.bounding_radius.get() < 0.0 {
            let size = self.size.get();
            let mut radius = 0.0;
            match self.shape.get() {
                ZoneShape::Sphere => radius = size.x,
                ZoneShape::Ellipsoid => radius = size.x.max(size.y).max(size.z),
                ZoneShape::Box => {
                    radius = (Geometry::diagonal(size.x, size.y, size.z) as f64 * 0.5) as f32
                }
                ZoneShape::Cylinder => {
                    radius = Geometry::cylinder_bounding_radius(size.x as f64, size.y as f64)
                }
                ZoneShape::Ring => {
                    radius = Geometry::cylinder_bounding_radius(size.x as f64, size.z as f64)
                }
                _ => Log::warning(&zone_unsupported()),
            }
            self.bounding_radius.set(radius);
        }
        self.bounding_radius.get()
    }
    fn in_zone(&self, position: Vector, radius: f32) -> bool {
        let transform = self.transform.get();
        let size = self.size.get();
        let mut offset = position - transform.translation;
        let distance_squared = offset.magnitude_squared();
        if distance_squared < Geometry::EPSILON {
            return true;
        }

        let reach = self.get_radius() + radius;
        if distance_squared >= reach * reach {
            return false;
        }

        match self.shape.get() {
            ZoneShape::Sphere => true,
            ZoneShape::Ellipsoid => {
                let distance = distance_squared.sqrt();
                offset /= distance;
                self.get_edge_distance(offset) + radius >= distance
            }
            ZoneShape::Box => {
                LoadedZone::oriented_box(
                    transform,
                    Vector::new(size.x * 0.5, size.y * 0.5, size.z * 0.5),
                )
                .get_distance_squared(position)
                    < radius * radius
            }
            ZoneShape::Cylinder => {
                let local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                if (local.y as f64).abs() - radius as f64 <= size.y as f64 * 0.5 {
                    let axis_distance_squared = local.x * local.x + local.z * local.z;
                    return axis_distance_squared
                        - ((2.0 * radius + size.x) * size.x + radius * radius)
                        < 0.0;
                }
                false
            }
            ZoneShape::Ring => {
                let local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                let inner = Geometry::cylinder_bounding_radius(size.y as f64, size.z as f64);
                if (local.y as f64).abs() - radius as f64 <= size.z as f64 * 0.5 {
                    let axis_distance_squared = local.x * local.x + local.z * local.z;
                    return axis_distance_squared
                        - ((2.0 * radius + size.x) * size.x + radius * radius)
                        <= 0.0
                        && axis_distance_squared
                            - ((2.0 * inner + size.y) * size.y + inner * inner)
                            >= 0.0;
                }
                false
            }
            ZoneShape::Mesh => false,
            _ => {
                Log::warning(&zone_unsupported());
                false
            }
        }
    }
    fn in_zone_xz(&self, position: Vector, radius: f32) -> bool {
        let transform = self.transform.get();
        let size = self.size.get();
        let mut offset = position - transform.translation;
        offset.y = 0.0;
        let distance_squared = offset.z * offset.z + offset.x * offset.x;
        if distance_squared < Geometry::EPSILON {
            return true;
        }

        let reach = self.get_radius() + radius;
        if distance_squared >= reach * reach {
            return false;
        }

        match self.shape.get() {
            ZoneShape::Sphere => true,
            ZoneShape::Ellipsoid => {
                let distance = distance_squared.sqrt();
                offset /= distance;
                self.get_edge_distance(offset) + radius >= distance
            }
            ZoneShape::Box => {
                let mut flat = transform;
                flat.translation.y = 0.0;
                LoadedZone::oriented_box(
                    flat,
                    Vector::new(size.x * 0.5, size.y * 0.5, size.z * 0.5),
                )
                .get_distance_squared(position)
                    < radius * radius
            }
            ZoneShape::Cylinder => {
                let mut local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                local.y = 0.0;
                (local.y as f64).abs() - radius as f64 <= size.y as f64 * 0.5
                    && local.x * local.x + local.z * local.z
                        - ((2.0 * radius + size.x) * size.x + radius * radius)
                        < 0.0
            }
            ZoneShape::Ring => {
                let mut local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                local.y = 0.0;
                let inner = Geometry::cylinder_bounding_radius(size.y as f64, size.z as f64);
                if (local.y as f64).abs() - radius as f64 <= size.z as f64 * 0.5 {
                    let axis_distance_squared = local.x * local.x + local.z * local.z;
                    return axis_distance_squared
                        - ((2.0 * radius + size.x) * size.x + radius * radius)
                        <= 0.0
                        && axis_distance_squared
                            - ((2.0 * inner + size.y) * size.y + inner * inner)
                            >= 0.0;
                }
                false
            }
            ZoneShape::Mesh => false,
            _ => {
                Log::warning(&zone_unsupported());
                false
            }
        }
    }
    fn get_distance(&self, position: Vector) -> f32 {
        let transform = self.transform.get();
        let size = self.size.get();
        match self.shape.get() {
            ZoneShape::Sphere => (position - transform.translation).magnitude() - size.x,
            ZoneShape::Cylinder | ZoneShape::Box => {
                let extent = if self.shape.get() == ZoneShape::Box {
                    size * 0.5
                } else {
                    Vector::new(size.x, (size.y as f64 * 0.5) as f32, size.x)
                };
                let distance_squared =
                    LoadedZone::oriented_box(transform, extent).get_distance_squared(position);
                if distance_squared < 0.0 {
                    -(-distance_squared).sqrt()
                } else {
                    distance_squared.sqrt()
                }
            }
            ZoneShape::Ellipsoid => {
                GeometryScaledEllipsoid::new(transform, size).get_distance(position)
            }
            _ => {
                let distance = (self.get_edge_point(position) - transform.translation).magnitude();
                if self.in_zone(position, 0.0) {
                    -distance
                } else {
                    distance
                }
            }
        }
    }
    fn get_edge_distance(&self, direction: Vector) -> f32 {
        let transform = self.transform.get();
        let size = self.size.get();
        match self.shape.get() {
            ZoneShape::Sphere => size.x,
            ZoneShape::Ellipsoid => GeometryScaledEllipsoid::new(transform, size).get_radius(
                Matrix3::transpose_multiply(transform.orientation, direction),
            ),
            ZoneShape::Box => {
                let local = Matrix3::transpose_multiply(transform.orientation, direction);
                let x = if local.x.abs() > Geometry::EPSILON {
                    size.x / local.x.abs()
                } else {
                    LoadedZone::FAR_AWAY
                };
                let y = if local.y.abs() > Geometry::EPSILON {
                    size.y / local.y.abs()
                } else {
                    LoadedZone::FAR_AWAY
                };
                let z = if local.z.abs() > Geometry::EPSILON {
                    size.z / local.z.abs()
                } else {
                    LoadedZone::FAR_AWAY
                };
                (x.min(y).min(z) as f64 * 0.5) as f32
            }
            ZoneShape::Cylinder | ZoneShape::Ring => {
                let local = Matrix3::transpose_multiply(transform.orientation, direction);
                let half = ((if self.shape.get() == ZoneShape::Cylinder {
                    size.y
                } else {
                    size.z
                }) as f64
                    * 0.5) as f32;
                let y = local.y.abs();
                let corner =
                    (half as f64 / ((size.x * size.x) as f64 + (half * half) as f64).sqrt()) as f32;
                if y > corner {
                    return half / y;
                }
                size.x / (local.x * local.x + local.z * local.z).sqrt()
            }
            _ => {
                Log::warning(&zone_unsupported());
                self.get_radius()
            }
        }
    }
    fn get_edge_point(&self, position: Vector) -> Vector {
        let transform = self.transform.get();
        match self.shape.get() {
            ZoneShape::Ring => {
                let local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                let mut circle = Vector::default();
                let mut direction = Vector::default();
                let mut distance = 0.0;
                let scale = self.ring_edge(local, &mut circle, &mut direction, &mut distance);
                transform.translation + transform.orientation * (circle + direction * scale)
            }
            ZoneShape::Box => LoadedZone::oriented_box(transform, self.size.get() * 0.5)
                .get_closest_point(position),
            _ => {
                let mut direction = position - transform.translation;
                if Geometry::try_normalize(&mut direction) {
                    return transform.translation + direction * self.get_edge_distance(direction);
                }
                transform.translation
            }
        }
    }
    fn classify_point(&self, position: Vector) -> f32 {
        let transform = self.transform.get();
        match self.shape.get() {
            ZoneShape::Ring => {
                let local = Matrix3::transpose_multiply(
                    transform.orientation,
                    position - transform.translation,
                );
                let mut circle = Vector::default();
                let mut direction = Vector::default();
                let mut distance = 0.0;
                let edge = self.ring_edge(local, &mut circle, &mut direction, &mut distance);
                if edge > Geometry::EPSILON {
                    distance / edge
                } else {
                    0.0
                }
            }
            ZoneShape::Box => {
                let distance = LoadedZone::oriented_box(transform, self.size.get() * 0.5)
                    .get_distance_squared(position);
                let radius = self.get_radius();
                (distance + radius * radius) / (radius * radius)
            }
            _ => {
                let mut direction = position - transform.translation;
                let distance = direction.magnitude();
                if distance < Geometry::EPSILON {
                    return 0.0;
                }
                direction *= (1.0 / distance as f64) as f32;
                let edge = self.get_edge_distance(direction);
                if edge > Geometry::EPSILON {
                    distance / edge
                } else {
                    0.0
                }
            }
        }
    }
    fn intersect(&self, start: Vector, end: Vector, intersection: &mut Vector) -> bool {
        let segment = GeometrySegment::new(start, end);
        let transform = self.transform.get();
        let size = self.size.get();
        match self.shape.get() {
            ZoneShape::Ellipsoid => {
                let ellipsoid = Rc::new_cyclic(|this| GeometryEllipsoid {
                    this: this.clone(),
                    transform,
                    radii: Cell::new(size),
                });
                Geometry::intersect_ellipsoid(&ellipsoid, &segment, intersection)
            }
            ZoneShape::Cylinder => {
                let cylinder = Rc::new_cyclic(|this| GeometryCylinder {
                    this: this.clone(),
                    transform,
                    radius: size.x,
                    height: size.y,
                });
                Geometry::intersect_cylinder(&cylinder, &segment, intersection)
            }
            ZoneShape::Box => {
                let r#box = Rc::new_cyclic(|this| GeometryBox {
                    this: this.clone(),
                    transform,
                    size,
                });
                Geometry::intersect_box(&r#box, &segment, intersection)
            }
            ZoneShape::Ring => {
                let ring = Rc::new_cyclic(|this| GeometryRing {
                    this: this.clone(),
                    transform,
                    outer: size.x,
                    inner: size.y,
                    height: size.z,
                });
                Geometry::intersect_ring(&ring, &segment, intersection)
            }
            _ => {
                if self.shape.get() != ZoneShape::Sphere {
                    Log::warning(&zone_unsupported());
                }
                Geometry::intersect(
                    GeometrySphere::new_sphere_center_sphere_radius(
                        transform.translation,
                        self.get_radius(),
                    ),
                    &segment,
                    intersection,
                )
            }
        }
    }
    fn get_edge_fraction(&self) -> f32 {
        self.edge_fraction.get()
    }
    fn changes_flight(&self) -> bool {
        if self.cached_changes_flight.get() < 0 {
            self.cached_changes_flight.set(
                if self.drag_modifier.get() > 1.0
                    || self.interference.get() > 0.0
                    || self.damage.get() > 0.0
                {
                    1
                } else {
                    0
                },
            );
        }
        self.cached_changes_flight.get() != 0
    }
    fn get_drag_modifier(&self) -> f32 {
        self.drag_modifier.get()
    }
    fn get_damage(&self) -> f32 {
        self.damage.get()
    }
    fn get_interference(&self) -> f32 {
        self.interference.get()
    }
    fn get_faction_count(&self) -> u32 {
        self.population.base.borrow().len() as u32
    }
    fn get_faction(&self, index: i32, faction: &mut ReputationGroupId, weight: &mut f32) -> bool {
        let population = self.population.base.borrow();
        if index < 0 || index as u32 >= population.len() as u32 {
            return false;
        }
        (*faction, *weight) = population[index as usize];
        true
    }
    fn get_population(&self) -> Option<Rc<WeightedVector<ReputationGroupId>>> {
        Some(self.population.clone())
    }
    fn has_path_label(&self) -> bool {
        self.path_label.get()
    }
    fn get_music(&self) -> IdString {
        self.music.get()
    }
    fn get_spacedust(&self, spacedust: &mut CacheString, max_particles: &mut i32) -> bool {
        *spacedust = self.spacedust.borrow().clone();
        *max_particles = self.spacedust_max_particles.get();
        (self.properties.get() & ZoneProperties::Spacedust) != ZoneProperties::None
    }
    fn get_lootable(&self) -> Option<Rc<CommonAsteroidsLootableZone>> {
        self.lootable.borrow().clone()
    }
    fn get_visit(&self) -> VisitState {
        self.visit.get()
    }
    fn get_name(&self) -> StringId {
        self.ids_name.get()
    }
    fn get_ids_info(&self) -> StringId {
        self.ids_info.get()
    }
    fn set_lootable(&self, loot: Option<Rc<CommonAsteroidsLootableZone>>) {
        *self.lootable.borrow_mut() = loot;
    }
    fn set_visit(&self, visit: VisitState) {
        self.visit.set(visit | VisitState::Zone);
    }
}

#[derive(Default)]
pub struct LoadedZoneZoneShapeName {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub shape: ZoneShape,
}

impl LoadedZoneZoneShapeName {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: Default::default(),
            shape: Default::default(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
