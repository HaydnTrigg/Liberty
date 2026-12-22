use crate::audio::ClientSoundManager;
use crate::common::ArchetypeClientIniSound;
use crate::common::ArchetypeClientSoundArchetype;
use crate::common::SoundSource;
use crate::common::SoundSourceBase;
use crate::common::sound_source_delete;
use crate::common::sound_source_describe;
use crate::flight::ClientEquippedObject;
use crate::flight::ClientGameObject;
use crate::flight::ClientShip;
use crate::flight::Space;
use crate::screens::Player;
use liberty_audio::SoundCone;
use liberty_audio::SoundSourceState;
use liberty_engine::mathematics::Vector;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::ThrusterConstants;
use liberty_game::common::ThrusterEquip;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThrusterSound {
    pub this: Weak<Self>,
    pub base: SoundSourceBase,
    pub ship: Rc<ClientShip>,
    pub position: Cell<Vector>,
    pub exterior: Cell<bool>,
    pub interior_sound: RefCell<Option<Rc<dyn ArchetypeClientSoundArchetype>>>,
    pub exterior_sound: Option<Rc<dyn ArchetypeClientSoundArchetype>>,
}

impl ThrusterSound {
    pub fn new(ship: Rc<ClientShip>) -> Rc<Self> {
        let exterior_sound =
            ArchetypeClientIniSound::find(ThrusterConstants::exterior_sound_name());
        if let Some(sound) = &exterior_sound {
            sound.add_ref();
        }

        let mut interior_sound = None;
        if ship.owner_player() == Player::client_id() {
            interior_sound =
                ArchetypeClientIniSound::find(ThrusterConstants::interior_sound_name());
            if let Some(sound) = &interior_sound {
                sound.add_ref();
            }
        }

        let base = SoundSourceBase::new(true);
        base.looping.set(true);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            ship,
            position: Cell::new(Vector::default()),
            exterior: Cell::new(true),
            interior_sound: RefCell::new(interior_sound),
            exterior_sound,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn current_sound(&self) -> Option<Rc<dyn ArchetypeClientSoundArchetype>> {
        let interior_sound = self.interior_sound.borrow().clone();
        if self.exterior.get() {
            return self.exterior_sound.clone().or(interior_sound);
        }
        interior_sound.or_else(|| self.exterior_sound.clone())
    }
    pub fn set_exterior(&self, exterior: bool) {
        if self.exterior.get() != exterior {
            if !self.exterior.get() {
                self.exterior.set(true);
            } else {
                self.exterior.set(false);
                if self.interior_sound.borrow().is_none() {
                    let interior_sound =
                        ArchetypeClientIniSound::find(ThrusterConstants::interior_sound_name());
                    if let Some(sound) = &interior_sound {
                        sound.add_ref();
                    }
                    *self.interior_sound.borrow_mut() = interior_sound;
                }
            }
            self.stop();
        }
    }
    pub fn update(&self) {
        if self.current_sound().is_none() {
            return;
        }

        let mut sum = Vector::new(0.0, 0.0, 0.0);
        let mut force = 0.0f32;
        let mut count = 0i32;
        let client_equipment = self
            .ship
            .client_equipped_object_base()
            .client_equipment
            .borrow()
            .clone();
        for client_equip in &client_equipment {
            let equipment = client_equip.required_equipment();
            if equipment.get_type() == EquipType::Thruster && equipment.is_functioning() {
                let thruster = <dyn Equip>::downcast::<ThrusterEquip>(&equipment)
                    .expect("Specified cast is not valid.");
                if thruster.could_thrust() {
                    let thrust = thruster.get_thrust();
                    let mut point = Vector::default();
                    thruster.get_connection_position(&mut point);
                    count += 1;
                    sum += point;
                    force += thrust;
                }
            }
        }

        if count != 0 && force > 0.0 {
            sum /= count as f32;
            self.position.set(sum);
            if !self.is_on() {
                self.play_from(self.current_sound().as_ref(), 0);
            }

            let level = if force < ThrusterConstants::min_volume_force() {
                0.0
            } else if force > ThrusterConstants::max_volume_force() {
                1.0
            } else {
                (force - ThrusterConstants::min_volume_force())
                    / (ThrusterConstants::max_volume_force()
                        - ThrusterConstants::min_volume_force())
            };
            self.set_volume(((f64::from(level) * 0.8 + 0.2).log10() * 10.0) as f32);

            self.set_exterior(!(self.ship.get_id() == Player::ship_id() && Space::is_inside()));
        } else if self.is_on() {
            self.stop();
        }
    }
    pub fn describe(&self, state: &mut SoundSourceState) {
        sound_source_describe(self, state);
        state.velocity = ClientSoundManager::to_audio(self.ship.get_velocity());
        state.cone = SoundCone::new(
            FloatConversion::float_to_long(ThrusterConstants::inside_cone_angle()) as u32,
            FloatConversion::float_to_long(ThrusterConstants::outside_cone_angle()) as u32,
            ClientSoundManager::to_audio(self.ship.get_orientation().get_k()),
            ThrusterConstants::outside_cone_attenuation(),
        );
    }
}

impl SoundSource for ThrusterSound {
    fn sound_source_base(&self) -> &SoundSourceBase {
        &self.base
    }
    fn sound_source_rc(&self) -> Rc<dyn SoundSource> {
        self.rc()
    }
    fn is3_d(&self) -> bool {
        self.exterior.get()
    }
    fn world_position(&self) -> Vector {
        self.position.get()
    }
    fn describe(&self, state: &mut SoundSourceState) {
        ThrusterSound::describe(self, state)
    }
    fn delete(&self) {
        if let Some(sound) = &self.exterior_sound {
            sound.release();
        }
        let interior_sound = self.interior_sound.borrow().clone();
        if let Some(sound) = interior_sound {
            sound.release();
        }
        sound_source_delete(self);
    }
}
