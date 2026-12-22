use crate::ClientConfig;
use crate::PerformanceOptions;
use crate::common::ArchetypeClientIniSound;
use crate::common::ClientArchetypeCensus;
use crate::common::EffectArchetype;
use crate::common::Font;
use crate::common::GraphLibrary;
use crate::common::Mouse;
use crate::common::ShapeMap;
use crate::common::Sound;
use crate::common::VisualEffectArchetype;
use crate::common::VoiceProfile;
use crate::flight::DebrisType;
use crate::flight::EffectSystem;
use crate::flight::EffectTypes;
use crate::flight::GateTunnel;
use crate::flight::Hud;
use crate::flight::JumpEffect;
use crate::flight::LightAnimations;
use crate::interface::ButtonIcons;
use crate::interface::Intro;
use crate::interface::KeyMap;
use crate::interface::UIPage;
use crate::interface::UIScrollBase;
use crate::screens::InfocardMap;
use crate::screens::KnowledgeMap;
use crate::screens::NeuroNetHelp;
use crate::screens::NeuroNetPreferences;
use crate::screens::Rollover;
use liberty_files::DataFolder;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::CommonCensus;
use liberty_platform::starts_with_ignore_case;
use std::rc::Rc;

pub struct ClientCensus;

impl ClientCensus {
    pub fn write(path: &str) -> bool {
        let Some(census) = CensusWriter::create(path) else {
            return false;
        };

        CommonCensus::write(&census);
        ClientConfig::write_census(&census);
        PerformanceOptions::write_census(&census);
        Font::census_fonts(&census);
        ArchetypeClientIniSound::write_census(&census);
        Sound::write_config_census(&census);
        VoiceProfile::write_census(&census);
        EffectTypes::write_census(&census);
        VisualEffectArchetype::write_census(&census);
        EffectArchetype::write_census(&census);
        EffectSystem::write_census(&census);
        DebrisType::write_census(&census);
        GraphLibrary::write_census(&census);
        ClientArchetypeCensus::write(&census);
        Intro::write_census(&census);
        Mouse::census_cursors(&census);
        ButtonIcons::write_census(&census);
        UIScrollBase::write_census(&census);
        UIPage::write_census(&census);
        KeyMap::write_census(&census);
        NeuroNetPreferences::write_census(&census);
        Rollover::write_census(&census);
        InfocardMap::write_census(&census);
        KnowledgeMap::write_census(&census);
        NeuroNetHelp::write_census(&census);
        JumpEffect::write_census(&census);
        GateTunnel::write_census(&census);
        LightAnimations::census_animations(&census);
        Hud::write_census(&census);

        census.close()
    }
    pub fn write_shape_map(census: &Rc<CensusWriter>, key: &str, shapes: &Rc<dyn ShapeMap>) {
        let _scope = CensusScope::new(census.clone(), key);
        census.integer(Some("count"), shapes.count() as i64);
        for (name, shape) in shapes.get_enumerator() {
            let _element = CensusScope::new(census.clone(), &name);
            census.real(Some("u0"), shape.u0.get());
            census.real(Some("v0"), shape.v0.get());
            census.real(Some("u1"), shape.u1.get());
            census.real(Some("v1"), shape.v1.get());
            census.integer(Some("width"), shape.width.get() as i64);
            census.integer(Some("height"), shape.height.get() as i64);
        }
    }
    pub fn data_path(path: Option<&str>) -> Option<String> {
        let path = path?;
        let directory = DataFolder::root();
        if directory.is_empty() || !starts_with_ignore_case(path, &directory) {
            return Some(path.to_string());
        }
        Some(
            path[directory.len()..]
                .trim_start_matches(['\\', '/'])
                .to_string(),
        )
    }
}
