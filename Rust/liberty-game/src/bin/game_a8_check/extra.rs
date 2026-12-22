use liberty_game::GameRandom;
use liberty_game::common::Gender;
use liberty_game::common::Posture;
use liberty_game::content::ScriptSegment;
use liberty_game::content::bases::GenericScripts;
use liberty_game::content::systems::SystemInfo;
use liberty_game::content::systems::SystemPaths;
use liberty_game::server::ConnectionType;
use std::fmt::Write;

pub fn dump(out: &mut String, wanted: &dyn Fn(&str) -> bool) {
    if wanted("paths") {
        paths(out);
    }
    if wanted("scripts") {
        scripts(out);
    }
    super::extra_h1::dump(out, wanted);
    super::extra_h2::dump(out, wanted);
    super::extra_h3::dump(out, wanted);
    super::extra_a7::dump(out, wanted);
}

fn paths(out: &mut String) {
    out.push_str("[paths]\n");
    let systems: Vec<_> = SystemInfo::get_all().keys().copied().collect();
    for from in &systems {
        for to in &systems {
            for kind in 0..3 {
                let length = SystemPaths::get_path_length(*from, *to, ConnectionType(kind));
                let path: Vec<String> = SystemPaths::get_path(*from, *to, ConnectionType(kind))
                    .iter()
                    .map(|system| format!("{:08x}", system.value))
                    .collect();
                let _ = writeln!(
                    out,
                    "{:08x} {:08x} {} {} [{}]",
                    from.value,
                    to.value,
                    kind,
                    length,
                    path.join(" ")
                );
            }
        }
    }
}

fn scripts(out: &mut String) {
    out.push_str("[scripts]\n");
    GameRandom::seed(17);
    let mut voices = vec![0u32];
    voices.extend(GenericScripts::census_gcs_exclusions().keys().copied());
    for segment in 0..ScriptSegment::Count.0 {
        for gender in [Gender::Male, Gender::Female, Gender::None] {
            for posture in [Posture::Stand, Posture::SitLow] {
                for voice in &voices {
                    let script =
                        GenericScripts::get(ScriptSegment(segment), gender, posture, *voice);
                    let _ = writeln!(
                        out,
                        "{} {} {} {:08x} {}",
                        segment,
                        gender as i32,
                        posture as i32,
                        voice,
                        script.as_deref().unwrap_or("<null>")
                    );
                }
            }
        }
    }
    let _ = writeln!(out, "next {}", GameRandom::next(1000000));
}
