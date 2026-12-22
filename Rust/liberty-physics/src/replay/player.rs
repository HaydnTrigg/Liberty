use std::any::Any;
use std::cell::{Cell, RefCell};
use std::collections::BTreeMap;
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_engine::mathematics::{Quaternion, Vector};
use liberty_files::file_systems::FileSystem;

use crate::replay::{Callback, Function, Record, ReplayUser, TraceReader};
use crate::world::{
    CollisionGroup, IPhysicsControllerUser, IPhysicsGolemUser, IPhysicsObjectUser,
    IPhysicsPhantomUser, IPhysicsWorldUser, PhysicsBeamHit, PhysicsBody, PhysicsBodyParameters,
    PhysicsBodyState, PhysicsCollision, PhysicsCollisionState, PhysicsController, PhysicsGolem,
    PhysicsGolemParameters, PhysicsIntruder, PhysicsObjectEvent, PhysicsPhantom,
    PhysicsPhantomParameters, PhysicsRayHit, PhysicsShape, PhysicsSurface, PhysicsWorld,
    PhysicsWorldParameters,
};

#[derive(Clone)]
pub enum Handle {
    World(Rc<PhysicsWorld>),
    Surface(Rc<PhysicsSurface>),
    Shape(Rc<PhysicsShape>),
    Body(Rc<PhysicsBody>),
    CollisionState(Rc<PhysicsCollisionState>),
    Phantom(Rc<PhysicsPhantom>),
    Controller(Rc<PhysicsController>),
    Golem(Rc<PhysicsGolem>),
}

impl Handle {
    pub fn type_name(&self) -> &'static str {
        match self {
            Handle::World(_) => PhysicsWorld::TYPE_NAME,
            Handle::Surface(_) => PhysicsSurface::TYPE_NAME,
            Handle::Shape(_) => PhysicsShape::TYPE_NAME,
            Handle::Body(_) => PhysicsBody::TYPE_NAME,
            Handle::CollisionState(_) => PhysicsCollisionState::TYPE_NAME,
            Handle::Phantom(_) => PhysicsPhantom::TYPE_NAME,
            Handle::Controller(_) => PhysicsController::TYPE_NAME,
            Handle::Golem(_) => PhysicsGolem::TYPE_NAME,
        }
    }
}

pub trait HandleObject: Sized {
    const TYPE_NAME: &'static str;

    fn from_handle(handle: &Handle) -> Option<Rc<Self>>;
}

macro_rules! handle_objects {
    ($($variant:ident => $type:ident),* $(,)?) => {
        $(
            impl HandleObject for $type {
                const TYPE_NAME: &'static str = concat!("Liberty.Physics.World.", stringify!($type));

                fn from_handle(handle: &Handle) -> Option<Rc<$type>> {
                    match handle {
                        Handle::$variant(object) => Some(object.clone()),
                        _ => None,
                    }
                }
            }
        )*
    };
}

handle_objects! {
    World => PhysicsWorld,
    Surface => PhysicsSurface,
    Shape => PhysicsShape,
    Body => PhysicsBody,
    CollisionState => PhysicsCollisionState,
    Phantom => PhysicsPhantom,
    Controller => PhysicsController,
    Golem => PhysicsGolem,
}

pub struct Replay {
    this: Weak<Replay>,
    reader: TraceReader,
    objects_by_handle_id: RefCell<IndexMap<u32, Handle>>,
    bodies: RefCell<BTreeMap<u32, (u32, Rc<PhysicsBody>)>>,
    groups: RefCell<IndexMap<String, CollisionGroup>>,
    group_texts: RefCell<Vec<String>>,
    callbacks_made: Cell<[u64; Callback::COUNT]>,
    call_count: Cell<u64>,
    max_moving_body_count: Cell<i32>,
    last_handle_id: Cell<u32>,
    replayed: RefCell<Vec<u8>>,
    replayed_length: Cell<i32>,
    users: RefCell<IndexMap<isize, Rc<ReplayUser>>>,
}

impl Replay {
    const GROUP_SIZE: i32 = 9;
    const BODY_STATE_SIZE: i32 = 56;
    const DEFAULT_X87_CONTROL_WORD: i32 = 0x9001F;
    const DEFAULT_MXCSR: i32 = 0x1F80;
    const MXCSR_EXCEPTION_FLAGS: i32 = 0x3F;
    const POINTER_SIZE: i32 = size_of::<isize>() as i32;

    const STATE_FIELDS: [&'static str; 14] = [
        "position.x",
        "position.y",
        "position.z",
        "speed.x",
        "speed.y",
        "speed.z",
        "rotSpeed.x",
        "rotSpeed.y",
        "rotSpeed.z",
        "orientation.x",
        "orientation.y",
        "orientation.z",
        "orientation.w",
        "moving",
    ];

    fn new(reader: TraceReader) -> Rc<Replay> {
        let mut groups = IndexMap::new();
        groups.insert(String::new(), CollisionGroup::NONE);
        Rc::new_cyclic(|this| Replay {
            this: this.clone(),
            reader,
            objects_by_handle_id: RefCell::new(IndexMap::new()),
            bodies: RefCell::new(BTreeMap::new()),
            groups: RefCell::new(groups),
            group_texts: RefCell::new(vec![String::new()]),
            callbacks_made: Cell::new([0; Callback::COUNT]),
            call_count: Cell::new(0),
            max_moving_body_count: Cell::new(0),
            last_handle_id: Cell::new(0),
            replayed: RefCell::new(vec![0; 256]),
            replayed_length: Cell::new(0),
            users: RefCell::new(IndexMap::new()),
        })
    }

    pub fn run(path: &str) -> i32 {
        let data = match FileSystem::read_all_bytes(path) {
            Ok(data) => data,
            Err(_) => {
                TraceReader::write_line(&format!("{path}: cannot be read"));
                return 2;
            }
        };
        if (data.len() as i64) < TraceReader::HEADER_SIZE as i64 {
            TraceReader::write_line(&format!("{path}: not a physics trace"));
            return 2;
        }
        let header = &data[..];
        if &header[..8] != b"PHYTRACE"
            || TraceReader::int_at(header, 8) != TraceReader::VERSION
            || TraceReader::int_at(header, 16) != Function::COUNT as i32
            || TraceReader::int_at(header, 20) != Callback::COUNT as i32
        {
            TraceReader::write_line(&format!("{path}: not a physics trace of this version"));
            return 2;
        }
        let pointer_bits = TraceReader::int_at(header, 12);
        if pointer_bits != Replay::POINTER_SIZE * 8 {
            TraceReader::write_line(&format!(
                "{path}: recorded by the {pointer_bits}-bit build; replay it with that build's PhysicsReplay"
            ));
            return 2;
        }
        if TraceReader::int_at(header, 28)
            != (if Replay::POINTER_SIZE == 4 {
                Replay::DEFAULT_X87_CONTROL_WORD
            } else {
                0
            })
            || ((TraceReader::int_at(header, 32) | Replay::DEFAULT_MXCSR)
                & !Replay::MXCSR_EXCEPTION_FLAGS)
                != Replay::DEFAULT_MXCSR
        {
            TraceReader::write_line(&format!(
                "{path}: recorded with a floating point state that .NET does not run with"
            ));
            return 2;
        }
        PhysicsWorld::set_random_seed(TraceReader::int_at(header, 24));

        let replay = Replay::new(TraceReader::new(
            data[TraceReader::HEADER_SIZE as usize..].to_vec(),
        ));
        let reader = &replay.reader;
        while !reader.at_end() {
            let record = reader.read_u8();
            reader.record_count.set(reader.record_count.get() + 1);
            if record != Record::Call as u8 {
                reader.fail(&format!(
                    "a {} record outside any call",
                    TraceReader::record_name(record)
                ));
            }
            replay.replay_call();
        }

        let callbacks_made = replay.callbacks_made.get();
        let mut made = String::new();
        for (name, count) in Callback::NAMES.iter().zip(callbacks_made) {
            made += &format!("{}{name} {count}", if made.is_empty() { "" } else { ", " });
        }
        TraceReader::write_line(&format!(
            "{path}: equal ({} records, {} calls, {} WorldSimulate calls, up to {} bodies moving, {} bodies at the end; callbacks: {made})",
            reader.record_count.get(),
            replay.call_count.get(),
            reader.simulation_count.get(),
            replay.max_moving_body_count.get(),
            replay.bodies.borrow().len()
        ));
        0
    }

    fn read_int(&self) -> i32 {
        self.reader.read_i32()
    }

    fn read_float(&self) -> f32 {
        self.reader.read_f32()
    }

    fn read_handle<T: HandleObject>(&self, argument: i32) -> Rc<T> {
        self.read_handle_id::<T>(argument).0
    }

    fn read_optional_handle<T: HandleObject>(&self, argument: i32) -> Option<Rc<T>> {
        self.find_handle::<T>(argument).0
    }

    fn read_handle_id<T: HandleObject>(&self, argument: i32) -> (Rc<T>, u32) {
        let (handle, id) = self.find_handle::<T>(argument);
        match handle {
            Some(handle) => (handle, id),
            None => self
                .reader
                .fail(&format!("handle of argument {argument} is null")),
        }
    }

    fn find_handle<T: HandleObject>(&self, argument: i32) -> (Option<Rc<T>>, u32) {
        let id = self.reader.read_u32();
        if id == 0 {
            return (None, id);
        }
        let handle = self.objects_by_handle_id.borrow().get(&id).cloned();
        let Some(handle) = handle else {
            self.reader.fail(&format!(
                "handle {id} of argument {argument} was never made"
            ));
        };
        match T::from_handle(&handle) {
            Some(object) => (Some(object), id),
            None => panic!(
                "Unable to cast object of type '{}' to type '{}'.",
                handle.type_name(),
                T::TYPE_NAME
            ),
        }
    }

    fn user(&self, address: isize) -> Rc<ReplayUser> {
        let existing = self.users.borrow().get(&address).cloned();
        match existing {
            Some(user) => user,
            None => {
                let user = Rc::new(ReplayUser {
                    replay: self.this.clone(),
                    address,
                });
                self.users.borrow_mut().insert(address, user.clone());
                user
            }
        }
    }

    fn read_required_user(&self) -> Rc<ReplayUser> {
        self.user(self.reader.read_u64() as isize)
    }

    fn read_user(&self) -> Option<Rc<ReplayUser>> {
        let user = self.read_required_user();
        if user.address != 0 { Some(user) } else { None }
    }

    fn read_text(&self) -> Option<String> {
        let count = self.reader.read_i32();
        if count >= 0 {
            Some(TraceReader::decode_text(
                self.reader.read_bytes(count as i64),
            ))
        } else {
            None
        }
    }

    fn read_required_text(&self) -> String {
        match self.read_text() {
            Some(text) => text,
            None => self.reader.fail("a text argument is null"),
        }
    }

    fn read_structure(&self, size: i32) -> &[u8] {
        if self.reader.read_u8() == 0 {
            self.reader.fail("a structure argument is null");
        }
        self.reader.read_bytes(size as i64)
    }

    fn read_vector(&self) -> Vector {
        TraceReader::vector_at(self.read_structure(12), 0)
    }

    fn read_quaternion(&self) -> Quaternion {
        TraceReader::quaternion_at(self.read_structure(16), 0)
    }

    fn read_world_parameters(&self) -> PhysicsWorldParameters {
        let bytes = self.read_structure(80);
        let mut parameters = PhysicsWorldParameters {
            simulation_rate: TraceReader::float_at(bytes, 0),
            max_spawned_min_distances: TraceReader::int_at(bytes, 4),
            max_velocity: TraceReader::float_at(bytes, 8),
            max_angular_velocity_per_psi: TraceReader::float_at(bytes, 12),
            friction: TraceReader::double_at(bytes, 16),
            elasticity: TraceReader::double_at(bytes, 24),
            min_time_between_collisions: TraceReader::double_at(bytes, 32),
            ..PhysicsWorldParameters::default()
        };
        for look_ahead_index in 0..5 {
            parameters.look_ahead_world[look_ahead_index as usize] =
                TraceReader::float_at(bytes, 40 + look_ahead_index * 4);
            parameters.look_ahead_intra[look_ahead_index as usize] =
                TraceReader::float_at(bytes, 60 + look_ahead_index * 4);
        }
        parameters
    }

    fn group_text_at(bytes: &[u8], offset: i32) -> String {
        TraceReader::decode_text(&bytes[offset as usize..(offset + Replay::GROUP_SIZE) as usize])
    }

    fn read_body_parameters(&self) -> PhysicsBodyParameters {
        let bytes = self.read_structure(56);
        PhysicsBodyParameters {
            mass: TraceReader::float_at(bytes, 0),
            linear_damping: TraceReader::float_at(bytes, 4),
            angular_damping: TraceReader::vector_at(bytes, 8),
            unmovable: TraceReader::int_at(bytes, 20) != 0,
            group: self.group_of(Some(&Replay::group_text_at(bytes, 24))),
            has_inertia: TraceReader::int_at(bytes, 36) != 0,
            inertia: TraceReader::vector_at(bytes, 40),
            mass_center_at_origin: TraceReader::int_at(bytes, 52) != 0,
        }
    }

    fn read_phantom_parameters(&self) -> PhysicsPhantomParameters {
        let bytes = self.read_structure(48);
        PhysicsPhantomParameters {
            position: TraceReader::vector_at(bytes, 0),
            orientation: TraceReader::quaternion_at(bytes, 12),
            group: self.group_of(Some(&Replay::group_text_at(bytes, 28))),
            unmovable: TraceReader::int_at(bytes, 40) != 0,
            full_collision: TraceReader::int_at(bytes, 44) != 0,
        }
    }

    fn read_golem_parameters(&self) -> PhysicsGolemParameters {
        let bytes = self.read_structure(44);
        PhysicsGolemParameters {
            force_factor: TraceReader::float_at(bytes, 0),
            damp_factor: TraceReader::float_at(bytes, 4),
            torque_factor: TraceReader::float_at(bytes, 8),
            angular_damp_factor: TraceReader::float_at(bytes, 12),
            max_force: TraceReader::vector_at(bytes, 16),
            max_torque: TraceReader::float_at(bytes, 28),
            max_delta_position: TraceReader::float_at(bytes, 32),
            max_delta_orientation: TraceReader::float_at(bytes, 36),
            remote: TraceReader::int_at(bytes, 40) != 0,
        }
    }

    fn put_bytes(&self, bytes: &[u8]) {
        let mut replayed = self.replayed.borrow_mut();
        let length = self.replayed_length.get() as usize;
        if length + bytes.len() > replayed.len() {
            let new_length = replayed.len() * 2;
            replayed.resize(new_length, 0);
        }
        replayed[length..length + bytes.len()].copy_from_slice(bytes);
        self.replayed_length.set((length + bytes.len()) as i32);
    }

    fn put_u8(&self, value: u8) {
        self.put_bytes(&[value]);
    }

    fn put_i32(&self, value: i32) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_u32(&self, value: u32) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_u64(&self, value: u64) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_isize(&self, value: isize) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_f32(&self, value: f32) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_f64(&self, value: f64) {
        self.put_bytes(&value.to_le_bytes());
    }

    fn put_vector(&self, vector: &Vector) {
        self.put_f32(vector.x);
        self.put_f32(vector.y);
        self.put_f32(vector.z);
    }

    fn put_quaternion(&self, quaternion: &Quaternion) {
        self.put_f32(quaternion.x);
        self.put_f32(quaternion.y);
        self.put_f32(quaternion.z);
        self.put_f32(quaternion.w);
    }

    fn put_user(&self, user: Option<&Rc<dyn IPhysicsObjectUser>>) {
        self.put_isize(Replay::address_of(user));
    }

    fn address_of(user: Option<&Rc<dyn IPhysicsObjectUser>>) -> isize {
        match user {
            Some(user) => {
                let user: &dyn Any = &**user;
                match user.downcast_ref::<ReplayUser>() {
                    Some(replay_user) => replay_user.address,
                    None => 0,
                }
            }
            None => 0,
        }
    }

    fn align(&self) {
        while self.replayed_length.get() % Replay::POINTER_SIZE != 0 {
            self.put_u8(0);
        }
    }

    fn check(&self, what: &str) {
        let size = self.replayed_length.get();
        self.replayed_length.set(0);
        let recorded = self.reader.read_bytes(size as i64);
        let replayed = self.replayed.borrow();
        self.reader
            .compare(recorded, &replayed[..size as usize], what);
    }

    fn result_i32(&self, result: i32) {
        self.put_i32(result);
        self.check("the result");
    }

    fn result_f32(&self, result: f32) {
        self.put_f32(result);
        self.check("the result");
    }

    fn result_f64(&self, result: f64) {
        self.put_f64(result);
        self.check("the result");
    }

    fn output_f32(&self, output: f32) {
        self.put_f32(output);
        self.check("an output");
    }

    fn output_vector(&self, output: &Vector) {
        self.put_vector(output);
        self.check("an output");
    }

    fn output_quaternion(&self, output: &Quaternion) {
        self.put_quaternion(output);
        self.check("an output");
    }

    fn register_handle(&self, made: Handle) {
        let id = self.reader.read_u32();
        if id == 0 {
            self.reader.fail(&format!(
                "the recorded handle is {id}, the replayed one {}",
                made.type_name()
            ));
        }
        self.objects_by_handle_id.borrow_mut().insert(id, made);
        self.last_handle_id.set(id);
    }

    fn group_of(&self, text: Option<&str>) -> CollisionGroup {
        let text = text.unwrap_or("");
        let existing = self.groups.borrow().get(text).copied();
        match existing {
            Some(group) => group,
            None => {
                let group = CollisionGroup::new(self.group_texts.borrow().len() as u32);
                self.groups.borrow_mut().insert(text.to_string(), group);
                self.group_texts.borrow_mut().push(text.to_string());
                group
            }
        }
    }

    fn group_result(&self, result: CollisionGroup) {
        let group = self.group_texts.borrow()[result.value as usize].clone();
        let count = self.reader.read_i32();
        let recorded = if count > 0 {
            TraceReader::latin1_string(self.reader.read_bytes(count as i64))
        } else {
            String::new()
        };
        let truncated: String = group
            .chars()
            .take((Replay::GROUP_SIZE - 1) as usize)
            .collect();
        let actual = TraceReader::decode_text(&TraceReader::latin1_bytes(&truncated));
        if count < 0 || recorded != actual {
            self.reader.fail(&format!(
                "the result is \"{actual}\", recorded \"{recorded}\""
            ));
        }
    }

    fn written_count(count: i32, max_count: i32) -> i32 {
        if count < 0 {
            0
        } else if count < max_count {
            count
        } else {
            max_count
        }
    }

    fn ray_hits(&self, hits: &[PhysicsRayHit], count: i32, max_count: i32) {
        for hit_index in 0..Replay::written_count(count, max_count) {
            let hit = &hits[hit_index as usize];
            self.put_user(hit.user.as_ref());
            self.put_f32(hit.distance);
            self.put_vector(&hit.normal_object_space);
            self.put_u32(hit.part);
            self.align();
        }
        self.check("an array output");
    }

    fn users_output(
        &self,
        users: &[Option<Rc<dyn IPhysicsObjectUser>>],
        count: i32,
        max_count: i32,
    ) {
        for user_index in 0..Replay::written_count(count, max_count) {
            self.put_user(users[user_index as usize].as_ref());
        }
        self.check("an array output");
    }

    fn put_state(&self, state: &PhysicsBodyState) {
        self.put_vector(&state.position);
        self.put_vector(&state.speed);
        self.put_vector(&state.rotation_speed_core_space);
        self.put_quaternion(&state.orientation);
        self.put_i32(if state.moving { 1 } else { 0 });
    }

    fn replay_call(&self) {
        let function = self.reader.read_u16();
        if function >= Function::COUNT {
            self.reader
                .fail(&format!("function {function} is not one of the physics'"));
        }
        let outer = self.reader.context.borrow().clone();
        self.call(Function::ALL[function as usize]);
        *self.reader.context.borrow_mut() = outer;
    }

    fn begin(&self, function: Function) {
        self.call_count.set(self.call_count.get() + 1);
        *self.reader.context.borrow_mut() =
            format!("{} (call {})", function.name(), self.call_count.get());
    }

    fn end(&self) {
        self.reader.expect(Record::Result, "the call's end");
    }

    fn world_user(user: &Rc<ReplayUser>) -> Rc<dyn IPhysicsWorldUser> {
        user.clone()
    }

    fn object_user(user: &Option<Rc<ReplayUser>>) -> Option<Rc<dyn IPhysicsObjectUser>> {
        user.as_ref()
            .map(|user| -> Rc<dyn IPhysicsObjectUser> { user.clone() })
    }

    fn call(&self, function: Function) {
        match function {
            Function::SetCallbacks => {
                self.begin(function);
                self.end();
            }
            Function::GetRandomSeed => {
                self.begin(function);
                let seed = PhysicsWorld::random_seed();
                self.end();
                self.result_i32(seed);
            }
            Function::SetRandomSeed => {
                let seed = self.read_int();
                self.begin(function);
                PhysicsWorld::set_random_seed(seed);
                self.end();
            }
            Function::WorldCreate => {
                let parameters = self.read_world_parameters();
                let user = Replay::world_user(&self.read_required_user());
                self.begin(function);
                let world = PhysicsWorld::create(&parameters, &user);
                self.end();
                self.register_handle(Handle::World(world));
            }
            Function::WorldDestroy => {
                let (world, id) = self.read_handle_id::<PhysicsWorld>(0);
                self.begin(function);
                world.dispose();
                self.end();
                self.bodies
                    .borrow_mut()
                    .retain(|_, (body_world, _)| *body_world != id);
            }
            Function::WorldSimulate => {
                let (world, id) = self.read_handle_id::<PhysicsWorld>(0);
                let delta_time = self.read_float();
                self.begin(function);
                world.simulate(delta_time);
                self.end();
                self.reader
                    .simulation_count
                    .set(self.reader.simulation_count.get() + 1);
                self.check_snapshot(id, &world);
            }
            Function::WorldTime => {
                let world = self.read_handle::<PhysicsWorld>(0);
                self.begin(function);
                let time = world.time();
                self.end();
                self.result_f64(time);
            }
            Function::WorldRayHits => {
                let world = self.read_handle::<PhysicsWorld>(0);
                let start = self.read_vector();
                let direction = self.read_vector();
                let ray_length = self.read_float();
                let max_count = self.read_int();
                self.begin(function);
                let mut hits = vec![PhysicsRayHit::default(); max_count.max(0) as usize];
                let count = world.ray_hits(&start, &direction, ray_length, &mut hits);
                self.end();
                self.result_i32(count);
                self.ray_hits(&hits, count, max_count);
            }
            Function::WorldBeamHit => {
                let world = self.read_handle::<PhysicsWorld>(0);
                let start = self.read_vector();
                let direction = self.read_vector();
                let beam_length = self.read_float();
                let group = self.group_of(Some(&self.read_required_text()));
                self.begin(function);
                let found_hit = world.beam_hit(&start, &direction, beam_length, group);
                self.end();
                let found = found_hit.is_some();
                let hit: PhysicsBeamHit = found_hit.unwrap_or_default();
                self.result_i32(if found { 1 } else { 0 });
                self.put_user(hit.user.as_ref());
                self.put_u32(hit.part);
                self.put_f32(hit.distance);
                self.put_vector(&hit.normal_world_space);
                self.put_vector(&hit.surface_speed_world_space);
                self.check("an output");
            }
            Function::WorldGetObjectsInSphere => {
                let world = self.read_handle::<PhysicsWorld>(0);
                let center = self.read_vector();
                let radius = self.read_float();
                let max_count = self.read_int();
                self.begin(function);
                let mut users: Vec<Option<Rc<dyn IPhysicsObjectUser>>> =
                    vec![None; max_count.max(0) as usize];
                let count = world.get_objects_in_sphere(&center, radius, &mut users);
                self.end();
                self.result_i32(count);
                self.users_output(&users, count, max_count);
            }
            Function::SurfaceFromBytes => {
                let bytes = self.reader.surface_bytes(self.reader.read_u32());
                let size = self.read_int();
                self.begin(function);
                let surface = PhysicsSurface::from_bytes(&bytes[..size as usize]);
                self.end();
                self.register_handle(Handle::Surface(surface));
            }
            Function::SurfaceAddReference => {
                self.read_handle::<PhysicsSurface>(0);
                self.begin(function);
                self.end();
            }
            Function::SurfaceRelease => {
                self.read_handle::<PhysicsSurface>(0);
                self.begin(function);
                self.end();
            }
            Function::ShapeCreate => {
                let surface = self.read_handle::<PhysicsSurface>(0);
                let user: Rc<dyn IPhysicsObjectUser> = self.read_required_user();
                self.begin(function);
                let shape = PhysicsShape::new(&surface, &user);
                self.end();
                self.register_handle(Handle::Shape(shape));
            }
            Function::ShapeDestroy => {
                self.read_handle::<PhysicsShape>(0);
                self.begin(function);
                self.end();
            }
            Function::BodyCreatePolygon | Function::BodyCreateBall => {
                let (world, id) = self.read_handle_id::<PhysicsWorld>(0);
                let shape = if function == Function::BodyCreatePolygon {
                    Some(self.read_handle::<PhysicsShape>(1))
                } else {
                    None
                };
                let radius = if function == Function::BodyCreateBall {
                    self.read_float()
                } else {
                    0.0
                };
                let parameters = self.read_body_parameters();
                let position = self.read_vector();
                let orientation = self.read_quaternion();
                let user = Replay::object_user(&self.read_user());
                self.begin(function);
                let body = match &shape {
                    Some(shape) => PhysicsBody::create_polygon(
                        &world,
                        shape,
                        &parameters,
                        &position,
                        &orientation,
                        user.as_ref(),
                    ),
                    None => PhysicsBody::create_ball(
                        &world,
                        radius,
                        &parameters,
                        &position,
                        &orientation,
                        user.as_ref(),
                    ),
                };
                self.end();
                self.register_handle(Handle::Body(body.clone()));
                self.bodies
                    .borrow_mut()
                    .insert(self.last_handle_id.get(), (id, body));
            }
            Function::BodyDestroy => {
                let (body, id) = self.read_handle_id::<PhysicsBody>(0);
                self.begin(function);
                body.dispose();
                self.end();
                self.bodies.borrow_mut().remove(&id);
            }
            Function::BodyGetTransform => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let (position, orientation) = body.get_transform();
                self.end();
                self.output_vector(&position);
                self.output_quaternion(&orientation);
            }
            Function::BodyBeam => {
                let body = self.read_handle::<PhysicsBody>(0);
                let position = self.read_vector();
                let orientation = self.read_quaternion();
                let optimize = self.read_int();
                self.begin(function);
                body.beam(&position, &orientation, optimize != 0);
                self.end();
            }
            Function::BodyGetMass => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let mass = body.mass();
                self.end();
                self.result_f32(mass);
            }
            Function::BodySetMass => {
                let body = self.read_handle::<PhysicsBody>(0);
                let mass = self.read_float();
                self.begin(function);
                body.set_mass(mass);
                self.end();
            }
            Function::BodyGetInertia => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let inertia = body.inertia();
                self.end();
                self.output_vector(&inertia);
            }
            Function::BodySetInertia => {
                let body = self.read_handle::<PhysicsBody>(0);
                let inertia = self.read_vector();
                self.begin(function);
                body.set_inertia(inertia);
                self.end();
            }
            Function::BodyGetDamping => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let (linear, angular) = body.get_damping();
                self.end();
                self.output_f32(linear);
                self.output_vector(&angular);
            }
            Function::BodySetDamping => {
                let body = self.read_handle::<PhysicsBody>(0);
                let linear = self.read_float();
                let angular = self.read_vector();
                self.begin(function);
                body.set_damping(linear, &angular);
                self.end();
            }
            Function::BodyGetGroup => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let group = body.group();
                self.end();
                self.group_result(group);
            }
            Function::BodySetGroup => {
                let body = self.read_handle::<PhysicsBody>(0);
                let text = self.read_required_text();
                let truncated: String = text
                    .chars()
                    .take((Replay::GROUP_SIZE - 2) as usize)
                    .collect();
                let group = self.group_of(Some(&truncated));
                self.begin(function);
                body.set_group(group);
                self.end();
            }
            Function::BodyGeometryRadius => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let radius = body.geometry_radius();
                self.end();
                self.result_f32(radius);
            }
            Function::BodyOwnRadius => {
                let body = self.read_handle::<PhysicsBody>(0);
                let shape = self.read_optional_handle::<PhysicsShape>(1);
                self.begin(function);
                let own_radius = body.own_radius(shape.as_ref());
                self.end();
                self.result_i32(if own_radius.is_some() { 1 } else { 0 });
                self.output_f32(own_radius.unwrap_or(0.0));
            }
            Function::BodyRayHits => {
                let body = self.read_handle::<PhysicsBody>(0);
                let start = self.read_vector();
                let direction = self.read_vector();
                let ray_length = self.read_float();
                let max_count = self.read_int();
                self.begin(function);
                let mut hits = vec![PhysicsRayHit::default(); max_count.max(0) as usize];
                let count = body.ray_hits(&start, &direction, ray_length, &mut hits);
                self.end();
                self.result_i32(count);
                self.ray_hits(&hits, count, max_count);
            }
            Function::BodyCenterOfMass => {
                let body = self.read_handle::<PhysicsBody>(0);
                let shape = self.read_optional_handle::<PhysicsShape>(1);
                self.begin(function);
                let center = body.center_of_mass(shape.as_ref());
                self.end();
                self.output_vector(&center);
            }
            Function::BodyGetVelocity => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let velocity = body.velocity();
                self.end();
                self.output_vector(&velocity);
            }
            Function::BodyGetRotationSpeedCoreSpace => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let rotation_speed = body.rotation_speed_core_space();
                self.end();
                self.output_vector(&rotation_speed);
            }
            Function::BodyAddCoreVelocity
            | Function::BodyAddVelocity
            | Function::BodyAddRotationSpeedCoreSpace => {
                let body = self.read_handle::<PhysicsBody>(0);
                let velocity = self.read_vector();
                self.begin(function);
                if function == Function::BodyAddCoreVelocity {
                    body.add_core_velocity(&velocity);
                } else if function == Function::BodyAddVelocity {
                    body.add_velocity(&velocity);
                } else {
                    body.add_rotation_speed_core_space(&velocity);
                }
                self.end();
            }
            Function::BodyPushAtPoint => {
                let body = self.read_handle::<PhysicsBody>(0);
                let impulse = self.read_vector();
                let point = self.read_vector();
                self.begin(function);
                body.push_at_point(&impulse, &point);
                self.end();
            }
            Function::BodyCenterPush => {
                let body = self.read_handle::<PhysicsBody>(0);
                let impulse = self.read_vector();
                let factor = self.read_float();
                self.begin(function);
                body.center_push(&impulse, factor);
                self.end();
            }
            Function::BodyRotationPush => {
                let body = self.read_handle::<PhysicsBody>(0);
                let impulse = self.read_vector();
                let factor = self.read_float();
                let core_space = self.read_int();
                self.begin(function);
                body.rotation_push(&impulse, factor, core_space != 0);
                self.end();
            }
            Function::BodyEnsureInSimulation => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                body.ensure_in_simulation();
                self.end();
            }
            Function::BodyDisableSimulation => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                body.disable_simulation();
                self.end();
            }
            Function::BodyAttach => {
                let root = self.read_handle::<PhysicsBody>(0);
                let child = self.read_handle::<PhysicsBody>(1);
                let distance = self.read_float();
                let copy_group = self.read_int();
                self.begin(function);
                root.attach(&child, distance, copy_group != 0);
                self.end();
            }
            Function::BodyDetach => {
                let child = self.read_handle::<PhysicsBody>(0);
                let parameters = self.read_body_parameters();
                self.begin(function);
                child.detach(&parameters);
                self.end();
            }
            Function::BodyRepositionAttached => {
                let body = self.read_handle::<PhysicsBody>(0);
                let position = self.read_vector();
                let orientation = self.read_quaternion();
                self.begin(function);
                body.reposition_attached(&position, &orientation);
                self.end();
            }
            Function::BodyDebugState => {
                let body = self.read_handle::<PhysicsBody>(0);
                self.begin(function);
                let state = body.debug_state();
                self.end();
                self.put_state(&state);
                self.check("an output");
            }
            Function::CollisionStateCreate => {
                let phantom_physics = self.read_int();
                self.begin(function);
                let state = PhysicsCollisionState::new(phantom_physics != 0);
                self.end();
                self.register_handle(Handle::CollisionState(state));
            }
            Function::CollisionStateDestroy => {
                let state = self.read_handle::<PhysicsCollisionState>(0);
                let body = self.read_optional_handle::<PhysicsBody>(1);
                self.begin(function);
                state.destroy(body.as_deref());
                self.end();
            }
            Function::CollisionStateEnable => {
                let state = self.read_handle::<PhysicsCollisionState>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                let enable = self.read_int();
                let force = self.read_int();
                self.begin(function);
                state.enable(&body, enable != 0, force != 0);
                self.end();
            }
            Function::CollisionStateIsDesired | Function::CollisionStateIsActual => {
                let state = self.read_handle::<PhysicsCollisionState>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                self.begin(function);
                let result = if function == Function::CollisionStateIsDesired {
                    state.is_desired(&body)
                } else {
                    state.is_actual(&body)
                };
                self.end();
                self.result_i32(if result { 1 } else { 0 });
            }
            Function::CollisionStateUpdate => {
                let state = self.read_handle::<PhysicsCollisionState>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                self.read_float();
                self.begin(function);
                state.update(&body);
                self.end();
            }
            Function::CollisionStateGetIntruderUsers => {
                let state = self.read_handle::<PhysicsCollisionState>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                let max_count = self.read_int();
                self.begin(function);
                let mut users: Vec<Option<Rc<dyn IPhysicsObjectUser>>> =
                    vec![None; max_count.max(0) as usize];
                let count = state.get_intruder_users(&body, &mut users);
                self.end();
                self.result_i32(count);
                self.users_output(&users, count, max_count);
            }
            Function::PhantomCreateBall => {
                let world = self.read_handle::<PhysicsWorld>(0);
                let parameters = self.read_phantom_parameters();
                let radius = self.read_float();
                let user = self
                    .read_user()
                    .map(|user| -> Rc<dyn IPhysicsPhantomUser> { user });
                self.begin(function);
                let phantom =
                    PhysicsPhantom::create_ball(&world, &parameters, radius, user.as_ref());
                self.end();
                self.register_handle(Handle::Phantom(phantom));
            }
            Function::PhantomCreateShape => {
                let world = self.read_handle::<PhysicsWorld>(0);
                let parameters = self.read_phantom_parameters();
                let surface = self.read_handle::<PhysicsSurface>(2);
                let user = self
                    .read_user()
                    .map(|user| -> Rc<dyn IPhysicsPhantomUser> { user });
                self.begin(function);
                let phantom =
                    PhysicsPhantom::create_shape(&world, &parameters, &surface, user.as_ref());
                self.end();
                self.register_handle(Handle::Phantom(phantom));
            }
            Function::PhantomDestroy => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                self.begin(function);
                phantom.dispose();
                self.end();
            }
            Function::PhantomAttach => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                let distance = self.read_float();
                self.begin(function);
                phantom.attach(&body, distance);
                self.end();
            }
            Function::PhantomDetach => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                let group = self.group_of(self.read_text().as_deref());
                self.begin(function);
                phantom.detach(group);
                self.end();
            }
            Function::PhantomGetPosition => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                self.begin(function);
                let position = phantom.position();
                self.end();
                self.output_vector(&position);
            }
            Function::PhantomSetPosition => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                let position = self.read_vector();
                self.begin(function);
                phantom.set_position(position);
                self.end();
            }
            Function::PhantomGetCollision => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                self.begin(function);
                let collision = phantom.collision_enabled();
                self.end();
                self.result_i32(if collision { 1 } else { 0 });
            }
            Function::PhantomSetCollision => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                let enable = self.read_int();
                self.begin(function);
                phantom.set_collision_enabled(enable != 0);
                self.end();
            }
            Function::PhantomGetIntruders => {
                let phantom = self.read_handle::<PhysicsPhantom>(0);
                let max_count = self.read_int();
                self.begin(function);
                let mut intruders = vec![PhysicsIntruder::default(); max_count.max(0) as usize];
                let count = phantom.get_intruders(&mut intruders);
                self.end();
                self.result_i32(count);
                for intruder_index in 0..Replay::written_count(count, max_count) {
                    let intruder = &intruders[intruder_index as usize];
                    self.put_user(intruder.user.as_ref());
                    self.put_vector(&intruder.closest_point);
                    self.put_f32(intruder.squared_distance);
                }
                self.check("an array output");
            }
            Function::ControllerCreate => {
                let user: Rc<dyn IPhysicsControllerUser> = self.read_required_user();
                self.begin(function);
                let controller = PhysicsController::new(&user);
                self.end();
                self.register_handle(Handle::Controller(controller));
            }
            Function::ControllerDestroy
            | Function::ControllerUnregister
            | Function::ControllerWakeup => {
                let controller = self.read_handle::<PhysicsController>(0);
                self.begin(function);
                if function == Function::ControllerDestroy {
                    controller.dispose();
                } else if function == Function::ControllerUnregister {
                    controller.unregister();
                } else {
                    controller.wakeup();
                }
                self.end();
            }
            Function::ControllerRegister => {
                let controller = self.read_handle::<PhysicsController>(0);
                let body = self.read_handle::<PhysicsBody>(1);
                self.begin(function);
                controller.register(&body);
                self.end();
            }
            Function::ControllerPush | Function::ControllerRotate => {
                let controller = self.read_handle::<PhysicsController>(0);
                let force_or_torque = self.read_vector();
                let time = self.read_float();
                self.begin(function);
                if function == Function::ControllerPush {
                    controller.push(&force_or_torque, time);
                } else {
                    controller.rotate(&force_or_torque, time);
                }
                self.end();
            }
            Function::GolemCreate => {
                let body = self.read_handle::<PhysicsBody>(0);
                let parameters = self.read_golem_parameters();
                let user = self
                    .read_user()
                    .map(|user| -> Rc<dyn IPhysicsGolemUser> { user });
                self.begin(function);
                let golem = body.add_golem(&parameters, user.as_ref());
                self.end();
                self.register_handle(Handle::Golem(golem));
            }
            Function::GolemDestroy | Function::GolemWake => {
                let golem = self.read_handle::<PhysicsGolem>(0);
                self.begin(function);
                if function == Function::GolemDestroy {
                    golem.dispose();
                } else {
                    golem.wake();
                }
                self.end();
            }
            Function::GolemSetTarget => {
                let golem = self.read_handle::<PhysicsGolem>(0);
                let position = self.read_vector();
                let velocity = self.read_vector();
                let orientation = self.read_quaternion();
                self.begin(function);
                golem.set_target(&position, &velocity, &orientation);
                self.end();
            }
            _ => self
                .reader
                .fail(&format!("{} is not supported", function.name())),
        }
    }

    fn check_snapshot(&self, world_id: u32, physics_world: &Rc<PhysicsWorld>) {
        self.reader.expect(Record::Snapshot, "after WorldSimulate");
        let recorded_world = self.reader.read_u32();
        if recorded_world != world_id {
            self.reader.fail(&format!(
                "the snapshot is of world {recorded_world}, the replay's of world {world_id}"
            ));
        }
        self.put_f64(physics_world.time());
        self.check("the world's time");

        let count = self.reader.read_u32();
        let recorded = self
            .reader
            .read_bytes((4 + Replay::BODY_STATE_SIZE as i64) * count as i64);
        let live_bodies: Vec<(u32, u32, Rc<PhysicsBody>)> = self
            .bodies
            .borrow()
            .iter()
            .map(|(&id, (world, body))| (id, *world, body.clone()))
            .collect();
        let mut snapshot: Vec<(u32, PhysicsBodyState)> = Vec::new();
        for (id, world, body) in live_bodies {
            if world == world_id {
                let state = body.debug_state();
                if state.moving {
                    snapshot.push((id, state));
                }
            }
        }
        self.max_moving_body_count
            .set(self.max_moving_body_count.get().max(snapshot.len() as i32));
        let record_size = 4 + Replay::BODY_STATE_SIZE as usize;
        let mut snapshot_index = 0usize;
        while (snapshot_index as u64) < count as u64 || snapshot_index < snapshot.len() {
            let in_recording = (snapshot_index as u64) < count as u64;
            let recorded_body: &[u8] = if in_recording {
                &recorded[snapshot_index * record_size..(snapshot_index + 1) * record_size]
            } else {
                &[]
            };
            let id = if in_recording {
                TraceReader::int_at(recorded_body, 0) as u32
            } else {
                0
            };
            if !in_recording || snapshot_index >= snapshot.len() || id != snapshot[snapshot_index].0
            {
                self.reader.fail(&format!(
                    "the moving bodies differ: recorded body {}, replayed body {} ({count} recorded, {} replayed)",
                    if in_recording { id as i32 } else { -1 },
                    if snapshot_index < snapshot.len() { snapshot[snapshot_index].0 as i32 } else { -1 },
                    snapshot.len()
                ));
            }
            self.put_state(&snapshot[snapshot_index].1);
            self.replayed_length.set(0);
            for field_index in 0..Replay::BODY_STATE_SIZE / 4 {
                let recorded_word = TraceReader::int_at(recorded_body, 4 + field_index * 4) as u32;
                let replayed_word =
                    TraceReader::int_at(&self.replayed.borrow(), field_index * 4) as u32;
                if recorded_word != replayed_word {
                    self.reader.fail(&format!(
                        "body {id}'s {}: recorded {recorded_word:08x}, replayed {replayed_word:08x}",
                        Replay::STATE_FIELDS[field_index as usize]
                    ));
                }
            }
            snapshot_index += 1;
        }
    }

    fn begin_callback(&self, callback: Callback) -> String {
        self.reader.expect(
            Record::Callback,
            &format!("the physics' callback {}", callback.name()),
        );
        let recorded = self.reader.read_u8();
        if recorded != callback as u8 {
            self.reader.fail(&format!(
                "the recording has callback {} here, the replay {}",
                if (recorded as usize) < Callback::COUNT {
                    Callback::NAMES[recorded as usize]
                } else {
                    "?"
                },
                callback.name()
            ));
        }
        let mut callbacks_made = self.callbacks_made.get();
        callbacks_made[callback as usize] += 1;
        self.callbacks_made.set(callbacks_made);
        let outer = self.reader.context.borrow().clone();
        *self.reader.context.borrow_mut() = format!("{outer} > {}", callback.name());
        outer
    }

    fn replay_calls_until_answer(&self) {
        loop {
            let record = self.reader.read_u8();
            self.reader
                .record_count
                .set(self.reader.record_count.get() + 1);
            if record == Record::Call as u8 {
                self.replay_call();
            } else if record == Record::Answer as u8 {
                break;
            } else {
                self.reader.fail(&format!(
                    "a {} record before the callback's answer",
                    TraceReader::record_name(record)
                ));
            }
        }
    }

    fn check_user(&self, address: isize) {
        self.put_u64(address as usize as u64);
        self.check("a user");
    }

    fn check_argument_i32(&self, argument: i32) {
        self.put_i32(argument);
        self.check("an argument");
    }

    fn check_argument_u32(&self, argument: u32) {
        self.put_u32(argument);
        self.check("an argument");
    }

    fn check_argument_f32(&self, argument: f32) {
        self.put_f32(argument);
        self.check("an argument");
    }

    fn end_callback(&self, outer: String) {
        *self.reader.context.borrow_mut() = outer;
    }

    pub fn can_collide(
        &self,
        first_user: Option<&Rc<dyn IPhysicsObjectUser>>,
        second_user: Option<&Rc<dyn IPhysicsObjectUser>>,
    ) -> bool {
        let outer = self.begin_callback(Callback::Filter);
        self.check_user(Replay::address_of(first_user));
        self.check_user(Replay::address_of(second_user));
        self.replay_calls_until_answer();
        let result = self.read_int() != 0;
        self.end_callback(outer);
        result
    }

    pub fn object_changed(
        &self,
        world_user: &ReplayUser,
        user: Option<&Rc<dyn IPhysicsObjectUser>>,
        object_event: PhysicsObjectEvent,
    ) {
        let outer = self.begin_callback(Callback::ObjectEvent);
        self.check_user(world_user.address);
        self.check_user(Replay::address_of(user));
        self.check_argument_i32(object_event as i32);
        self.replay_calls_until_answer();
        self.end_callback(outer);
    }

    pub fn collided(&self, world_user: &ReplayUser, collision: &PhysicsCollision) {
        let outer = self.begin_callback(Callback::Collision);
        self.check_user(world_user.address);
        self.put_u8(1);
        self.check("a structure's presence");
        self.put_user(collision.first_user.as_ref());
        self.put_user(collision.second_user.as_ref());
        self.put_u32(collision.first_part);
        self.put_u32(collision.second_part);
        self.put_vector(&collision.position);
        self.put_vector(&collision.normal);
        self.put_vector(&collision.speed);
        self.align();
        self.check("a structure argument");
        self.replay_calls_until_answer();
        self.end_callback(outer);
    }

    pub fn phantom_crossed(
        &self,
        phantom_user: &ReplayUser,
        object_user: &Rc<dyn IPhysicsObjectUser>,
        entered: bool,
    ) {
        let outer = self.begin_callback(Callback::PhantomEvent);
        self.check_user(phantom_user.address);
        self.check_user(Replay::address_of(Some(object_user)));
        self.check_argument_i32(if entered { 1 } else { 0 });
        self.replay_calls_until_answer();
        self.end_callback(outer);
    }

    pub fn has_part(&self, shape_user: &ReplayUser, part: u32) -> bool {
        let outer = self.begin_callback(Callback::PartPresent);
        self.check_user(shape_user.address);
        self.check_argument_u32(part);
        self.replay_calls_until_answer();
        let result = self.read_int() != 0;
        self.end_callback(outer);
        result
    }

    pub fn simulate(&self, controller_user: &ReplayUser, delta_time: f32) {
        let outer = self.begin_callback(Callback::ControllerStep);
        self.check_user(controller_user.address);
        self.check_argument_f32(delta_time);
        self.replay_calls_until_answer();
        self.end_callback(outer);
    }

    pub fn predict(
        &self,
        golem_user: &ReplayUser,
        delta_time: f32,
    ) -> (Vector, Vector, Quaternion) {
        let outer = self.begin_callback(Callback::RemotePredict);
        self.check_user(golem_user.address);
        self.check_argument_f32(delta_time);
        self.replay_calls_until_answer();
        let position = self.reader.read_vector();
        let velocity = self.reader.read_vector();
        let orientation = self.reader.read_quaternion();
        self.end_callback(outer);
        (position, velocity, orientation)
    }
}
