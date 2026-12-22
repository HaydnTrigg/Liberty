use crate::ClientConfig;
use crate::common::Required;
use crate::common::Rgb;
use crate::common::SoundSource;
use crate::common::SoundSource3DBase;
use crate::flight::ClientGameObject;
use crate::flight::ClientShip;
use crate::flight::ClientSolar;
use crate::flight::CreateEffectFactory;
use crate::flight::Effect;
use crate::flight::EffectInstance;
use crate::flight::GateTunnel;
use crate::flight::GateTunnelState;
use crate::flight::JumpGateEffect;
use crate::flight::JumpGateEffectDescriptor;
use crate::flight::JumpParticles;
use crate::flight::JumpShipEffectDescriptor;
use crate::flight::JumpState;
use crate::flight::Space;
use crate::flight::same_client_object;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::HardpointInfo;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_game::common::ArchetypeSolar;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::EngineObject;
use liberty_game::common::EquippedObject;
use liberty_game::common::Hierarchy;
use liberty_game::common::IdString;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_game::common::ObjectType;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SpaceObject;
use liberty_game::common::SystemId;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static JUMP_EFFECT_GATE_EFFECTS: RefCell<Vec<Rc<JumpGateEffectDescriptor>>> = RefCell::new(Default::default());
    static JUMP_EFFECT_SHIP_EFFECT: RefCell<Option<Rc<JumpShipEffectDescriptor>>> = RefCell::new(Default::default());
    static JUMP_EFFECT_FACTORY: Rc<CreateEffectFactory> = JumpEffect::initial_factory();
}

pub struct JumpEffect {
    pub this: Weak<Self>,
    pub ship_effect: RefCell<Rc<JumpShipEffectDescriptor>>,
    pub jump_out_time: Cell<f32>,
    pub jump_out_tunnel_time: Cell<f32>,
    pub jump_in_tunnel_time: Cell<f32>,
    pub jump_in_time: Cell<f32>,
    pub kill_time: Cell<f32>,
    pub tunnel_effect_name: IdString,
    pub ambient: Cell<Option<Rgb>>,
    pub background_color: Cell<Option<Rgb>>,
    pub tunnel: RefCell<Option<Rc<GateTunnel>>>,
    pub out_effect: Rc<EffectInstance>,
    pub tunnel_effect: Rc<EffectInstance>,
    pub in_effect: Rc<EffectInstance>,
    pub done_effect: Rc<EffectInstance>,
    pub ship: RefCell<Rc<ClientShip>>,
    pub tunnel_effect_stopped: Cell<bool>,
    pub time_in_state: Cell<f32>,
    pub arrival_position: Cell<Vector>,
    pub arrival_orientation: Cell<Matrix3>,
    pub destination_system: SystemId,
    pub jump_out_transform: Transform,
    pub jumping_in: Cell<bool>,
}

impl JumpEffect {
    pub fn with_gate_effects<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<JumpGateEffectDescriptor>>>) -> R,
    ) -> R {
        JUMP_EFFECT_GATE_EFFECTS.with(f)
    }
    pub fn with_ship_effect<R>(
        f: impl FnOnce(&RefCell<Option<Rc<JumpShipEffectDescriptor>>>) -> R,
    ) -> R {
        JUMP_EFFECT_SHIP_EFFECT.with(f)
    }
    fn initial_factory() -> Rc<CreateEffectFactory> {
        CreateEffectFactory::new(
            Rc::new(|| Some(JumpParticles::new() as Rc<dyn Effect>)),
            Rc::new(|| Some(SoundSource3DBase::new_rc() as Rc<dyn SoundSource>)),
        )
    }
    pub fn factory() -> Rc<CreateEffectFactory> {
        JUMP_EFFECT_FACTORY.with(Clone::clone)
    }
    fn share(self) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ..self
        })
    }
    pub fn new_gate(owner: &Rc<ClientShip>, gate: Option<&Rc<ClientSolar>>) -> Rc<Self> {
        let mut effect = Self::init(owner.clone());
        let Some(gate) = gate else {
            return effect.share();
        };

        let mut gate_effect = gate.jump_gate_effect.borrow().clone();
        let mut temporary = None;
        if gate_effect.is_none() {
            temporary = Some(JumpGateEffect::new(Some(gate.clone())));
            gate_effect = temporary.clone();
        }

        let descriptor = Required::require(gate_effect.as_ref()).descriptor.clone();
        if let Some(descriptor) = &descriptor {
            let mut r#type = ObjectType::None;
            gate.query_object_type(&mut r#type);
            effect.jump_out_time.set(if r#type == ObjectType::JumpHole {
                0.0
            } else {
                descriptor.jump_out_time.get()
            });
            effect
                .jump_out_tunnel_time
                .set(descriptor.jump_out_tunnel_time.get());
            effect
                .jump_in_tunnel_time
                .set(descriptor.jump_in_tunnel_time.get());
            effect.jump_in_time.set(descriptor.jump_in_time.get());
            effect.kill_time.set(descriptor.kill_time_before_done.get());
            effect.tunnel_effect_name = descriptor.jump_tunnel_effect.get();
            effect.ambient.set(Some(descriptor.jump_ambient.get()));
            effect
                .background_color
                .set(Some(descriptor.jump_background_color.get()));
        } else {
            Log::error("no jump descriptor in JumpGateEffect");
        }

        let solar = gate.common_solar();
        let index = solar.engine_object_base().instance.borrow().clone();
        let archetype: Rc<dyn Any> = solar.equipped_archetype();
        let archetype = archetype
            .downcast::<ArchetypeSolar>()
            .expect("Specified cast is not valid.");
        let hardpoint_name = archetype.jump_out_hardpoint.borrow().value();
        let mut hardpoint_index = None;
        let mut hardpoint = HardpointInfo::default();
        if Hierarchy::find_hardpoint_in_parent_space(
            index.as_ref(),
            Some(&hardpoint_name),
            &mut hardpoint_index,
            &mut hardpoint,
        ) {
            Hierarchy::hardpoint_to_world(index.as_ref(), &mut hardpoint);
            effect.jump_out_transform = Transform::new(hardpoint.orientation, hardpoint.point);
        } else {
            Log::error(&format!(
                "Hardpoint ({hardpoint_name}) not found on jumpgate"
            ));
            effect.jump_out_transform = Transform::identity();
        }

        if same_client_object(Some(owner), Space::get_player().as_ref()) {
            if let Some(descriptor) = &descriptor {
                *effect.tunnel.borrow_mut() = GateTunnel::find(descriptor.jump_tunnel.get());
                if effect.tunnel.borrow().is_none() {
                    Log::error(&format!(
                        "gate tunnel '{}' not found.",
                        descriptor.jump_tunnel.get().get_string()
                    ));
                }
            }
            if let Some(tunnel) = effect.tunnel.borrow().as_ref() {
                *tunnel.ship.borrow_mut() = Some(owner.clone());
                tunnel.transform.set(effect.jump_out_transform);
            }
            effect.destination_system = solar.get_destination_system();
        }

        if let Some(temporary) = temporary {
            temporary.delete();
        }
        effect.share()
    }
    pub fn new(owner: &Rc<ClientShip>) -> Rc<Self> {
        let effect = Self::init(owner.clone());
        effect.jump_in_time.set(0.5);
        effect.share()
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn load() {
        let mut ini = IniReader::new();
        let path = DataFolder::path(&ClientConfig::current().jump_effect.borrow());
        let opened = ini.open(&path);
        Self::with_ship_effect(|ship_effect| *ship_effect.borrow_mut() = None);
        if !opened {
            return;
        }

        while ini.read_header() {
            if ini.is_header("JumpGateEffect") {
                let descriptor = JumpGateEffectDescriptor::new();
                let mut effect_count = 0i32;
                let mut hardpoint_count = 0i32;
                let mut time_count = 0i32;
                while ini.read_value() {
                    if ini.is_value("nickname") {
                        descriptor
                            .nickname
                            .set(IdString::new_name(Some(&ini.value())));
                    } else if ini.is_value("glow_ring_effect") {
                        Self::read_glow_values(
                            &mut ini,
                            &mut effect_count,
                            &mut |ini, glow_index| {
                                descriptor.glows[glow_index as usize].effect.set(
                                    IdString::new_name(Some(&ini.get_string(glow_index as u32))),
                                )
                            },
                        );
                    } else if ini.is_value("glow_ring_hp") {
                        Self::read_glow_values(
                            &mut ini,
                            &mut hardpoint_count,
                            &mut |ini, glow_index| {
                                *descriptor.glows[glow_index as usize].hardpoint.borrow_mut() =
                                    ini.get_string(glow_index as u32)
                            },
                        );
                    } else if ini.is_value("glow_create_time") {
                        Self::read_glow_values(
                            &mut ini,
                            &mut time_count,
                            &mut |ini, glow_index| {
                                descriptor.glows[glow_index as usize]
                                    .create_time
                                    .set(ini.get_number(glow_index as u32) as f32)
                            },
                        );
                    } else if ini.is_value("jump_out_time") {
                        descriptor.jump_out_time.set(ini.get_number(0) as f32);
                    } else if ini.is_value("jump_out_tunnel_time") {
                        descriptor
                            .jump_out_tunnel_time
                            .set(ini.get_number(0) as f32);
                    } else if ini.is_value("jump_in_tunnel_time") {
                        descriptor.jump_in_tunnel_time.set(ini.get_number(0) as f32);
                    } else if ini.is_value("jump_in_time") {
                        descriptor.jump_in_time.set(ini.get_number(0) as f32);
                    } else if ini.is_value("kill_time_before_done") {
                        descriptor
                            .kill_time_before_done
                            .set(ini.get_number(0) as f32);
                    } else if ini.is_value("jump_tunnel_effect") {
                        descriptor
                            .jump_tunnel_effect
                            .set(IdString::new_name(Some(&ini.value())));
                    } else if ini.is_value("jump_tunnel") {
                        descriptor
                            .jump_tunnel
                            .set(IdString::new_name(Some(&ini.value())));
                    } else if ini.is_value("jump_ambient") {
                        descriptor.jump_ambient.set(Self::read_color(&ini));
                    } else if ini.is_value("jump_background_color") {
                        descriptor.jump_background_color.set(Self::read_color(&ini));
                    } else {
                        Log::warning("UNKNOWN jumpeffect parameter");
                    }
                }

                let mut count = if time_count < hardpoint_count {
                    time_count
                } else {
                    hardpoint_count
                };
                if effect_count < count {
                    count = effect_count;
                }
                descriptor.glow_count.set(count);
                Self::with_gate_effects(|gate_effects| gate_effects.borrow_mut().push(descriptor));
            } else if ini.is_header("JumpShipEffect") {
                let ship_effect = JumpShipEffectDescriptor::new();
                Self::with_ship_effect(|current| *current.borrow_mut() = Some(ship_effect.clone()));
                while ini.read_value() {
                    let slot = if ini.is_value("jump_out_effect") {
                        &ship_effect.jump_out_effect
                    } else if ini.is_value("jump_in_effect") {
                        &ship_effect.jump_in_effect
                    } else if ini.is_value("jump_done_effect_player") {
                        &ship_effect.jump_done_effect_player
                    } else if ini.is_value("jump_done_effect_nonplayer") {
                        &ship_effect.jump_done_effect_nonplayer
                    } else {
                        Log::warning("UNKNOWN jump ship effect parameter");
                        continue;
                    };
                    slot.set(IdString::new_name(Some(&ini.value())));
                }
            }
        }
    }
    fn read_color(ini: &IniReader) -> Rgb {
        Rgb {
            r: FloatConversion::double_to_int(ini.get_number(0)) as u8,
            g: FloatConversion::double_to_int(ini.get_number(1)) as u8,
            b: FloatConversion::double_to_int(ini.get_number(2)) as u8,
        }
    }
    pub fn unload() {
        Self::with_gate_effects(|gate_effects| gate_effects.borrow_mut().clear());
        Self::with_ship_effect(|ship_effect| *ship_effect.borrow_mut() = None);
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        let load = Self::with_gate_effects(|gate_effects| gate_effects.borrow().is_empty())
            && Self::with_ship_effect(|ship_effect| ship_effect.borrow().is_none());
        if load {
            Self::load();
        }

        census.section(Some("client.jump_effect"));
        let gate_effects = Self::with_gate_effects(|gate_effects| gate_effects.borrow().clone());
        for (index, descriptor) in gate_effects.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("jump_gate_effect[{index}]"));
            census.hex(Some("nickname"), descriptor.nickname.get().id);
            census.integer(Some("glow.count"), i64::from(descriptor.glow_count.get()));
            for (glow_index, glow) in descriptor.glows.iter().enumerate() {
                let _glow = CensusScope::new(census.clone(), &format!("glow[{glow_index}]"));
                census.hex(Some("effect"), glow.effect.get().id);
                census.text(Some("hp"), Some(&glow.hardpoint.borrow()));
                census.real(Some("time"), glow.create_time.get());
            }
            census.real(Some("jump_out_time"), descriptor.jump_out_time.get());
            census.real(
                Some("jump_out_tunnel_time"),
                descriptor.jump_out_tunnel_time.get(),
            );
            census.real(
                Some("jump_in_tunnel_time"),
                descriptor.jump_in_tunnel_time.get(),
            );
            census.real(Some("jump_in_time"), descriptor.jump_in_time.get());
            census.real(
                Some("kill_time_before_done"),
                descriptor.kill_time_before_done.get(),
            );
            census.hex(
                Some("jump_tunnel_effect"),
                descriptor.jump_tunnel_effect.get().id,
            );
            census.hex(Some("jump_tunnel"), descriptor.jump_tunnel.get().id);
            census.integer(
                Some("jump_ambient.r"),
                i64::from(descriptor.jump_ambient.get().r),
            );
            census.integer(
                Some("jump_ambient.g"),
                i64::from(descriptor.jump_ambient.get().g),
            );
            census.integer(
                Some("jump_ambient.b"),
                i64::from(descriptor.jump_ambient.get().b),
            );
            census.integer(
                Some("jump_background_color.r"),
                i64::from(descriptor.jump_background_color.get().r),
            );
            census.integer(
                Some("jump_background_color.g"),
                i64::from(descriptor.jump_background_color.get().g),
            );
            census.integer(
                Some("jump_background_color.b"),
                i64::from(descriptor.jump_background_color.get().b),
            );
        }
        {
            let _scope = CensusScope::new(census.clone(), "jump_gate_effect");
            census.integer(Some("count"), gate_effects.len() as i64);
        }
        let ship_effect = Self::with_ship_effect(|ship_effect| ship_effect.borrow().clone());
        census.flag(Some("jump_ship_effect"), ship_effect.is_some());
        if let Some(ship_effect) = ship_effect {
            let _scope = CensusScope::new(census.clone(), "jump_ship_effect");
            census.hex(
                Some("jump_out_effect"),
                ship_effect.jump_out_effect.get().id,
            );
            census.hex(Some("jump_in_effect"), ship_effect.jump_in_effect.get().id);
            census.hex(
                Some("jump_done_effect_player"),
                ship_effect.jump_done_effect_player.get().id,
            );
            census.hex(
                Some("jump_done_effect_nonplayer"),
                ship_effect.jump_done_effect_nonplayer.get().id,
            );
        }

        if load {
            Self::unload();
        }
    }
    pub fn read_glow_values(
        ini: &mut IniReader,
        value_count: &mut i32,
        set_value: &mut dyn FnMut(&mut IniReader, i32),
    ) {
        for value_index in 0..JumpGateEffectDescriptor::MAX_GLOWS {
            if !ini.is_empty(value_index as u32) {
                *value_count = value_index + 1;
                set_value(ini, value_index);
            }
        }
    }
    pub fn get_ship_effect() -> Rc<JumpShipEffectDescriptor> {
        if Self::with_ship_effect(|ship_effect| ship_effect.borrow().is_none()) {
            Log::warning("no JumpShipEffectDesc was loaded, creating a default");
            Self::with_ship_effect(|ship_effect| {
                *ship_effect.borrow_mut() = Some(JumpShipEffectDescriptor::new())
            });
        }
        Self::with_ship_effect(|ship_effect| Required::require(ship_effect.borrow().as_ref()))
    }
    pub fn init(owner: Rc<ClientShip>) -> Self {
        Self {
            this: Weak::new(),
            ship_effect: RefCell::new(Self::get_ship_effect()),
            jump_out_time: Cell::new(0.0),
            jump_out_tunnel_time: Cell::new(5.0),
            jump_in_tunnel_time: Cell::new(5.0),
            jump_in_time: Cell::new(0.0),
            kill_time: Cell::new(0.5),
            tunnel_effect_name: IdString::new(),
            ambient: Cell::new(None),
            background_color: Cell::new(None),
            tunnel: RefCell::new(None),
            out_effect: EffectInstance::new(),
            tunnel_effect: EffectInstance::new(),
            in_effect: EffectInstance::new(),
            done_effect: EffectInstance::new(),
            ship: RefCell::new(owner),
            tunnel_effect_stopped: Cell::new(false),
            time_in_state: Cell::new(0.0),
            arrival_position: Cell::new(Vector::default()),
            arrival_orientation: Cell::new(Matrix3::default()),
            destination_system: SystemId::default(),
            jump_out_transform: Transform::identity(),
            jumping_in: Cell::new(false),
        }
    }
    pub fn delete(&self) {
        let ship = self.ship.borrow().clone();
        self.out_effect.stop();
        self.in_effect.stop();
        ship.client_game_object_base()
            .effects
            .remove(&self.done_effect);
        self.tunnel_effect.stop();
        self.done_effect.delete();
        self.in_effect.delete();
        self.tunnel_effect.delete();
        self.out_effect.delete();
    }
    pub fn update(&self, seconds: f32) {
        let jump_state = self.ship.borrow().jump_state.get();
        if jump_state == JumpState::OutTunnel || jump_state == JumpState::InTunnel {
            let tunnel = self.tunnel.borrow().clone();
            if let Some(tunnel) = tunnel {
                tunnel.update(seconds);
            }
        }

        if self.ship.borrow().jump_state.get() == JumpState::JumpIn {
            if !self.jumping_in.get()
                && !self.tunnel_effect_stopped.get()
                && self.jump_in_time.get() - self.kill_time.get() < self.time_in_state.get()
            {
                self.tunnel_effect.stop();
                self.tunnel_effect_stopped.set(true);
            }
            if self.jumping_in.get() {
                self.jumping_in.set(false);
            }
        }
    }
    pub fn get_shake(&self) -> f32 {
        match self.ship.borrow().jump_state.get() {
            JumpState::JumpOut => {
                if self.jump_out_time.get() > 0.0 {
                    0.015 / self.jump_out_time.get() * self.time_in_state.get()
                } else {
                    0.015
                }
            }
            JumpState::OutTunnel | JumpState::InTunnel => 0.015,
            JumpState::JumpIn if self.jump_in_time.get() > 0.0 => {
                (1.0 - self.time_in_state.get() / self.jump_in_time.get()) * 0.015
            }
            _ => 0.0,
        }
    }
    pub fn jump_out(&self) {
        let tunnel = self.tunnel.borrow().clone();
        let Some(tunnel) = tunnel else {
            return;
        };

        tunnel.set_state(GateTunnelState::JumpOut);
        if !Self::factory().create(
            self.tunnel_effect_name,
            self.jump_out_transform,
            Vector::new(0.0, 0.0, 0.0),
            Some(&self.tunnel_effect),
        ) {
            Log::warning(&format!(
                "jump out effect ({}) did not create.",
                self.tunnel_effect_name.get_string()
            ));
        }
        self.tunnel_effect_stopped.set(false);
    }
    fn set_tunnel_state(&self, state: GateTunnelState) {
        let tunnel = self.tunnel.borrow().clone();
        if let Some(tunnel) = tunnel {
            tunnel.set_state(state);
        }
    }
    pub fn tunnel_out(&self) {
        self.set_tunnel_state(GateTunnelState::TunnelOut);

        let ship = self.ship.borrow().clone();
        let object: Rc<dyn SpaceObject> = ship.clone();
        let name = self.ship_effect.borrow().jump_out_effect.get();
        self.tunnel_effect.attach(
            Some(&object),
            ship.get_instance().as_ref(),
            Transform::identity(),
        );
        if Self::factory().create(
            name,
            Transform::from_translation(ship.get_position()),
            Vector::new(0.0, 0.0, 0.0),
            Some(&self.out_effect),
        ) {
            self.out_effect.attach(
                Some(&object),
                ship.get_instance().as_ref(),
                Transform::identity(),
            );
        } else {
            Log::warning(&format!(
                "jump out effect ({}) did not create.",
                name.get_string()
            ));
        }
    }
    pub fn tunnel_in(&self) {
        self.set_tunnel_state(GateTunnelState::TunnelIn);

        let ship = self.ship.borrow().clone();
        let object: Rc<dyn SpaceObject> = ship.clone();
        let name = self.ship_effect.borrow().jump_in_effect.get();
        if Self::factory().create(
            name,
            Transform::from_translation(ship.get_position()),
            Vector::new(0.0, 0.0, 0.0),
            Some(&self.in_effect),
        ) {
            self.in_effect.attach(
                Some(&object),
                ship.get_instance().as_ref(),
                Transform::identity(),
            );
        } else {
            Log::warning(&format!(
                "jump in effect ({}) did not create.",
                name.get_string()
            ));
        }
        self.jumping_in.set(true);
    }
    pub fn jump_done(&self) {
        self.set_tunnel_state(GateTunnelState::JumpDone);

        let origin = Transform::from_translation(Vector::new(0.0, 0.0, 0.0));
        let ship = self.ship.borrow().clone();
        let object: Rc<dyn SpaceObject> = ship.clone();
        let (effect, kind) = if same_client_object(Some(&ship), Space::get_player().as_ref()) {
            (
                self.ship_effect.borrow().jump_done_effect_player.get(),
                "player",
            )
        } else {
            (
                self.ship_effect.borrow().jump_done_effect_nonplayer.get(),
                "non-player",
            )
        };
        if !effect.is_empty()
            && !CreateEffectFactory::basic().create_owner_engine_instance(
                effect,
                Some(&object),
                ship.get_instance().as_ref(),
                origin,
                Some(&self.done_effect),
            )
        {
            Log::warning(&format!(
                "{kind} jump done effect ({}) did not create.",
                effect.get_string()
            ));
        }
    }
    pub fn draw(&self, camera: Option<&Rc<dyn IRenderCamera>>) {
        let tunnel = self.tunnel.borrow().clone();
        if let Some(tunnel) = tunnel {
            tunnel.draw(camera);
        }
    }
}
