use crate::common::Required;
use crate::flight::ClientGameObject;
use crate::flight::ClientSolar;
use crate::flight::CreateEffectFactory;
use crate::flight::JumpEffect;
use crate::flight::JumpGateEffectDescriptor;
use crate::flight::JumpGateGlow;
use liberty_engine::mathematics::Transform;
use liberty_engine::scene::HardpointInfo;
use liberty_game::common::Hierarchy;
use liberty_game::common::NicknameId;
use liberty_game::common::ReadOnlySpaceObject;
use liberty_game::common::SpaceObject;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct JumpGateEffect {
    pub this: Weak<Self>,
    pub descriptor: Option<Rc<JumpGateEffectDescriptor>>,
    pub solar: Option<Rc<ClientSolar>>,
    pub time_open: Cell<f32>,
    pub closed: Cell<bool>,
    pub glows: Vec<Rc<JumpGateGlow>>,
}

impl JumpGateEffect {
    pub fn new(gate: Option<Rc<ClientSolar>>) -> Rc<Self> {
        let glows: Vec<Rc<JumpGateGlow>> = (0..JumpGateEffectDescriptor::MAX_GLOWS)
            .map(|_| JumpGateGlow::new())
            .collect();
        let mut descriptor = None;
        if let Some(solar) = &gate {
            let mut name = solar.jump_effect.get();
            if name.is_empty() {
                name.id = NicknameId::create(Some("jump_effect_default"));
            }
            descriptor = JumpEffect::with_gate_effects(|gate_effects| {
                gate_effects
                    .borrow()
                    .iter()
                    .find(|candidate| name.id == candidate.nickname.get().id)
                    .cloned()
            });
            if descriptor.is_none() {
                Log::error(&format!("Missing jump effect: {}", name.get_string()));
            }
        } else {
            Log::error("null solar passed to JumpGateEffect constructor");
        }

        if let (Some(solar), Some(descriptor)) = (&gate, &descriptor) {
            let mut index = None;
            let mut hardpoint = HardpointInfo::default();
            let glow_count = descriptor.glow_count.get() as usize;
            for (glow, source) in glows[..glow_count]
                .iter()
                .zip(&descriptor.glows[..glow_count])
            {
                let name = source.hardpoint.borrow().clone();
                if Hierarchy::find_hardpoint_in_parent_space(
                    solar.get_instance().as_ref(),
                    Some(&name),
                    &mut index,
                    &mut hardpoint,
                ) {
                    glow.position.set(hardpoint.point);
                }
                glow.create_time.set(source.create_time.get());
            }
        }
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            descriptor,
            solar: gate,
            time_open: Cell::new(0.0),
            closed: Cell::new(false),
            glows,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        if let Some(descriptor) = &self.descriptor {
            for glow in self.glows.iter().take(descriptor.glow_count.get() as usize) {
                Required::require(self.solar.as_ref())
                    .client_game_object_base()
                    .effects
                    .remove(&glow.effect);
            }
        }
        for glow in self.glows.iter().rev() {
            glow.delete();
        }
    }
    pub fn update(&self, seconds: f32) {
        if !self.closed.get() {
            self.time_open.set(self.time_open.get() + seconds);
        }

        let Some(descriptor) = &self.descriptor else {
            return;
        };
        for glow_index in 0..descriptor.glow_count.get() as usize {
            let glow = &self.glows[glow_index];
            if !glow.created.get() && self.time_open.get() > glow.create_time.get() {
                glow.created.set(true);
                let effect = descriptor.glows[glow_index].effect.get();
                let solar = Required::require(self.solar.as_ref());
                let object: Rc<dyn SpaceObject> = solar.clone();
                if !CreateEffectFactory::basic().create_owner_engine_instance(
                    effect,
                    Some(&object),
                    solar.get_instance().as_ref(),
                    Transform::from_translation(glow.position.get()),
                    Some(&glow.effect),
                ) {
                    Log::warning(&format!(
                        "jump gate effect number ({glow_index}) named ({}) did not create.",
                        effect.get_string()
                    ));
                }
            }
        }
    }
    pub fn close(&self) {
        self.closed.set(true);
    }
}
