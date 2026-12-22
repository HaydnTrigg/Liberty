use crate::common::GoodId;
use crate::common::ObjectId;
use crate::content::NpcDirectives;
use crate::content::VoiceFlags;
use crate::content::comms::GcsLine;
use crate::content::comms::GcsLineBase;
use crate::content::comms::GcsLineParts;
use crate::content::comms::GcsSpeakers;
use crate::content::comms::NpcRoutes;
use crate::content::meta_behaviors::TradeBehavior;
use crate::content::systems::SystemInfo;
use std::any::Any;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GcsTradeCargo {
    pub this: Weak<Self>,
    pub base: GcsLineBase,
}

impl GcsTradeCargo {
    pub fn new(system: &Rc<SystemInfo>, sender: ObjectId, receiver: ObjectId) -> Rc<Self> {
        let this = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GcsLineBase::new(Some(system.clone()), sender, receiver),
        });
        this.build(system);
        this
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn build(&self, system: &Rc<SystemInfo>) {
        let line = self.gcs_line_rc();
        let base = &self.base;
        let npc = match system.find_npc_ship(base.sender.get()) {
            Some(npc)
                if npc.get_behavior().is_some()
                    && GcsLineParts::use_sender_voice(&line, VoiceFlags::HailHailee) =>
            {
                npc
            }
            _ => {
                base.system.replace(None);
                return;
            }
        };
        GcsLineBase::draw_single_variant();
        GcsLineParts::begin_line(&line, 4);
        let trade = (npc.behavior.required() as Rc<dyn Any>)
            .downcast::<TradeBehavior>()
            .unwrap_or_else(|_| panic!("Unable to cast object to type 'TradeBehavior'."));
        let good = trade.get_good();
        if good != GoodId::none() {
            line.add_line(&GcsLineParts::get_line_variant(
                &GcsLineParts::number_line(
                    "gcs_trade_carrying",
                    GcsSpeakers::in_group(&npc.npc_directives_rc()),
                    "",
                ),
                "+",
                base.voice.get(),
            ));
            line.add_line(&GcsLineParts::get_good_line(good));
        } else {
            let wanted_good = trade.get_wanted_good();
            if wanted_good == GoodId::none() {
                base.system.replace(None);
                return;
            }
            line.add_line(&GcsLineParts::get_line_variant(
                &GcsLineParts::number_line(
                    "gcs_trade_wanttoget",
                    GcsSpeakers::in_group(&npc.npc_directives_rc()),
                    "",
                ),
                "+",
                base.voice.get(),
            ));
            line.add_line(&GcsLineParts::get_good_line(wanted_good));
        }
        line.add_line(if good != GoodId::none() {
            "gcs_misc_to"
        } else {
            "gcs_misc_from"
        });
        let mut home = ObjectId::none();
        let mut destination = ObjectId::none();
        NpcRoutes::get_route(&npc, &mut home, &mut destination);
        line.add_line(&GcsLineParts::get_destination_line(destination));
    }
}

impl GcsLine for GcsTradeCargo {
    fn gcs_line_base(&self) -> &GcsLineBase {
        &self.base
    }
    fn gcs_line_rc(&self) -> Rc<dyn GcsLine> {
        self.rc()
    }
}
