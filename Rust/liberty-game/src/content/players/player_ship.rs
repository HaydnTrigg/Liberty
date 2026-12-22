use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::SystemId;
use crate::content::ContentTime;
use crate::content::ControlledObject;
use crate::content::ControlledObjectBase;
use crate::content::GameSupport;
use crate::content::NpcDirectives;
use crate::content::NpcDirectivesBase;
use crate::content::NpcDirectivesInfo;
use crate::content::PlayerShipInfo;
use crate::content::PlayerThreat;
use crate::content::ReputationScale;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::ShipAi;
use crate::server::ShipAiIDirectiveCallback;
use crate::server::ShipAiOperation;
use crate::server::ShipAiSetPersonalityParameters;
use crate::server::StateGraphs;
use crate::server::StateGraphsGraphType;
use crate::server::space::SpaceObjects;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PlayerShip {
    pub this: Weak<Self>,
    pub base: NpcDirectivesBase,
    pub last_jump_object: Cell<ObjectId>,
    pub peace_time: Cell<f64>,
    pub near_threats: RefCell<Vec<Rc<PlayerThreat>>>,
    pub threat_count: Cell<i32>,
    pub owner: RefCell<Option<Weak<ContentPlayer>>>,
}

impl PlayerShip {
    pub const THREAT_RANGE: f32 = 2500.0;
    pub const SCRIPT_NICKNAME: &str = "Player";
    pub fn new(info: &Rc<PlayerShipInfo>) -> Rc<Self> {
        let directives_info: Rc<dyn NpcDirectivesInfo> = info.clone();
        let ship = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: NpcDirectivesBase::new(&directives_info),
            last_jump_object: Cell::new(ObjectId::default()),
            peace_time: Cell::new(ContentTime::NOT_SET as f64),
            near_threats: RefCell::new(Vec::new()),
            threat_count: Cell::new(0),
            owner: RefCell::new(None),
        });

        ship.base.base.id.set(info.ship.get());

        let parameters = ShipAiSetPersonalityParameters::new();
        parameters.personality_valid.set(false);
        parameters.state_graph.set(StateGraphs::get_state_graph(
            Some("PLAYER"),
            StateGraphsGraphType::Leader,
        ));
        *parameters.content_callback.borrow_mut() = None;
        *parameters.directive_callback.borrow_mut() = None;
        ShipAi::submit_state(
            ship.base.base.id.get(),
            &(parameters as Rc<dyn ShipAiOperation>),
        );
        ship
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn owner(&self) -> Option<Rc<ContentPlayer>> {
        self.owner.borrow().as_ref().and_then(Weak::upgrade)
    }
    pub fn set_last_jump_object(&self, target: ObjectId) {
        self.last_jump_object.set(target);

        let mut r#type = ObjectType::None;
        SpaceObjects::get_type(target, &mut r#type);

        let player = self.owner();
        if let Some(player) = player
            && r#type == ObjectType::JumpHole
        {
            player.stats.visit_hole(target);

            let mut system = SystemId::none();
            let mut target_hole = ObjectId::none();
            SpaceObjects::get_jump_target(target, &mut system, &mut target_hole);
            player.stats.visit_hole(target_hole);
        }
    }
    pub fn update(&self, time: f32) {
        for threat in self.near_threats.borrow().iter() {
            threat.time_unseen.set(threat.time_unseen.get() + time);
        }

        let ship_system = self.required_system();
        let position = self.get_position();
        let ships = ship_system.ships.borrow().clone();
        for npc in &ships {
            let offset = npc.get_position() - position;
            if offset.magnitude_squared() > PlayerShip::THREAT_RANGE * PlayerShip::THREAT_RANGE {
                continue;
            }

            let known = self
                .near_threats
                .borrow()
                .iter()
                .find(|threat| {
                    threat.npc.as_ref().is_some_and(|threat_npc| {
                        std::ptr::addr_eq(Rc::as_ptr(threat_npc), Rc::as_ptr(npc))
                    })
                })
                .cloned();

            let mut attitude = 0.0f32;
            if let Some(known) = known {
                if GameApi::single_player() {
                    Reputations::get_attitude(
                        npc.required_reputation().get_reputation(),
                        self.required_reputation().get_reputation(),
                        &mut attitude,
                    );
                    if attitude > ReputationScale::HOSTILE {
                        continue;
                    }
                }
                known.time_unseen.set(0.0);
            } else {
                Reputations::get_attitude(
                    npc.required_reputation().get_reputation(),
                    self.required_reputation().get_reputation(),
                    &mut attitude,
                );
                if attitude <= ReputationScale::HOSTILE {
                    self.near_threats
                        .borrow_mut()
                        .push(PlayerThreat::new(npc.clone()));
                    self.threat_count
                        .set(self.threat_count.get().wrapping_add(1));
                }
            }
        }

        self.near_threats
            .borrow_mut()
            .retain(|threat| threat.time_unseen.get() == 0.0);

        if self.near_threats.borrow().is_empty() {
            if self.base.in_combat.get() {
                self.base.in_combat.set(false);
                self.peace_time.set(GameSupport::get_game_time());
                self.threat_count.set(0);

                if let Some(system) = self.get_system() {
                    system.set_ships_voices(true);
                }
            }
        } else if !self.base.in_combat.get() {
            self.base.in_combat.set(true);
            self.peace_time.set(ContentTime::NOT_SET as f64);

            if let Some(system) = self.get_system() {
                system.set_ships_voices(false);
            }
        }
    }
    pub fn reset_threats(&self) {
        self.base.in_combat.set(false);
        self.peace_time.set(ContentTime::NOT_SET as f64);
        self.threat_count.set(0);
    }
}

impl ControlledObject for PlayerShip {
    fn controlled_object_base(&self) -> &ControlledObjectBase {
        &self.base.base
    }
    fn controlled_object_rc(&self) -> Rc<dyn ControlledObject> {
        self.rc()
    }
    fn destruct(&self) {
        crate::content::npc_directives_destruct(self)
    }
}

impl NpcDirectives for PlayerShip {
    fn npc_directives_base(&self) -> &NpcDirectivesBase {
        &self.base
    }
    fn npc_directives_rc(&self) -> Rc<dyn NpcDirectives> {
        self.rc()
    }
}

impl ShipAiIDirectiveCallback for PlayerShip {
    fn directive_event(&self) {
        crate::content::npc_directives_directive_event(self)
    }
}
