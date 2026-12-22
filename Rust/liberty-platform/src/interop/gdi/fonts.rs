use std::cell::RefCell;
use std::collections::HashMap;
use std::rc::Rc;

use skrifa::font::name::{NameId, Names};
use skrifa::raw::tables::os2::SelectionFlags;
use skrifa::raw::{FontRef, TableProvider};
use skrifa::{Font, Tag};

use crate::{Log, LogSeverity, eq_ignore_case};

const FACE_FILES: [(&str, [&[&str]; 4]); 3] = [
    ("agency fb", [&["AGENCYR.TTF"], &["AGENCYB.TTF"], &[], &[]]),
    (
        "arial",
        [
            &["arial.ttf", "ARIALUNI.TTF"],
            &["arialbd.ttf"],
            &["ariali.ttf"],
            &["arialbi.ttf"],
        ],
    ),
    ("arial unicode ms", [&["ARIALUNI.TTF"], &[], &[], &[]]),
];

const FALLBACK_FAMILIES: [&str; 2] = ["arial", "agency fb"];

pub type FontList = Box<dyn Fn() -> Vec<String>>;

pub type FontReader = Box<dyn Fn(&str) -> Option<Vec<u8>>>;

#[derive(Clone, Copy)]
pub struct Line {
    pub position: i32,
    pub thickness: i32,
}

#[derive(Clone, Copy)]
pub struct VerticalMetrics {
    pub pixels_per_em: i32,
    pub ascent: i32,
    pub descent: i32,
}

pub struct FaceData {
    pub font: Font,
    pub family: String,
    pub units_per_em: i32,
    pub ascent: i32,
    pub descent: i32,
    pub external_leading: i32,
    pub average_char_width: i32,
    pub max_char_width: i32,
    pub underline: Line,
    pub strikeout: Line,
    pub vertical_metrics: Vec<VerticalMetrics>,
    pub linear_thresholds: Vec<u8>,
}

pub struct Selection {
    pub face: Rc<FaceData>,
    pub synthetic_bold: bool,
    pub synthetic_italic: bool,
}

struct Entry {
    family: String,
    bold: bool,
    italic: bool,
    file: String,
    index: u32,
}

struct Source {
    list: FontList,
    read: FontReader,
}

#[derive(Default)]
struct Registry {
    source: Option<Source>,
    entries: Vec<Entry>,
    scanned: Vec<String>,
    all_scanned: bool,
    loaded: HashMap<(String, u32), Option<Rc<FaceData>>>,
}

thread_local! {
    static REGISTRY: RefCell<Registry> = RefCell::new(Registry::default());
}

pub fn set_font_source(list: FontList, read: FontReader) {
    REGISTRY.with(|registry| {
        *registry.borrow_mut() = Registry {
            source: Some(Source { list, read }),
            ..Registry::default()
        }
    });
}

/** Finds the folder on a case-sensitive file system, as the game asks for `..\Data\FONTS` but the folder is `DATA`. */
#[cfg(not(target_arch = "wasm32"))]
fn resolve_ignoring_case(path: &str) -> std::path::PathBuf {
    let mut current = std::path::PathBuf::new();
    for component in std::path::Path::new(path).components() {
        let name = component.as_os_str();
        let exact = current.join(name);
        if exact.exists() {
            current = exact;
            continue;
        }
        let folder = if current.as_os_str().is_empty() {
            std::path::Path::new(".")
        } else {
            current.as_path()
        };
        let found = std::fs::read_dir(folder).ok().and_then(|entries| {
            entries
                .flatten()
                .map(|entry| entry.file_name())
                .find(|entry| eq_ignore_case(&entry.to_string_lossy(), &name.to_string_lossy()))
        });
        current.push(found.as_deref().unwrap_or(name));
    }
    current
}

#[cfg(not(target_arch = "wasm32"))]
pub fn set_font_folder(path: &str) {
    let folder = resolve_ignoring_case(&path.replace('\\', std::path::MAIN_SEPARATOR_STR));
    let listed = folder.clone();
    set_font_source(
        Box::new(move || {
            let Ok(entries) = std::fs::read_dir(&listed) else {
                return Vec::new();
            };
            let mut names: Vec<String> = entries
                .flatten()
                .filter(|entry| entry.path().is_file())
                .map(|entry| entry.file_name().to_string_lossy().into_owned())
                .collect();
            names.sort();
            names
        }),
        Box::new(move |name| std::fs::read(folder.join(name)).ok()),
    );
}

fn list() -> Vec<String> {
    REGISTRY.with(|registry| {
        registry
            .borrow()
            .source
            .as_ref()
            .map(|source| (source.list)())
            .unwrap_or_default()
    })
}

fn read(name: &str) -> Option<Vec<u8>> {
    REGISTRY.with(|registry| {
        registry
            .borrow()
            .source
            .as_ref()
            .and_then(|source| (source.read)(name))
    })
}

fn is_font_file(name: &str) -> bool {
    let lower = name.to_lowercase();
    lower.ends_with(".ttf") || lower.ends_with(".otf") || lower.ends_with(".ttc")
}

pub fn select(face_name: &str, bold: bool, italic: bool) -> Option<Selection> {
    let requested = face_name.trim().to_lowercase();
    if let Some(selection) = select_family(&requested, bold, italic) {
        return Some(selection);
    }
    let mut fallbacks: Vec<String> = FALLBACK_FAMILIES
        .iter()
        .map(|family| family.to_string())
        .collect();
    scan_all();
    fallbacks.extend(REGISTRY.with(|registry| {
        registry
            .borrow()
            .entries
            .iter()
            .map(|entry| entry.family.clone())
            .collect::<Vec<_>>()
    }));
    for family in fallbacks {
        if family == requested {
            continue;
        }
        if let Some(selection) = select_family(&family, bold, italic) {
            Log::once(
                LogSeverity::Warning,
                &format!("font:{requested}"),
                &format!(
                    "The font '{face_name}' is not in DATA/FONTS; using '{}' in its place",
                    selection.face.family
                ),
            );
            return Some(selection);
        }
    }
    Log::once(
        LogSeverity::Error,
        "font:none",
        "No font could be found in DATA/FONTS; put AgencyB.TTF, AgencyR.TTF and arial.ttf there",
    );
    None
}

fn select_family(family: &str, bold: bool, italic: bool) -> Option<Selection> {
    ensure_family(family);
    let candidates: Vec<(bool, bool, String, u32)> = REGISTRY.with(|registry| {
        registry
            .borrow()
            .entries
            .iter()
            .filter(|entry| entry.family == family)
            .map(|entry| (entry.bold, entry.italic, entry.file.clone(), entry.index))
            .collect()
    });
    let preferences = [
        (bold, italic),
        (bold, !italic),
        (!bold, italic),
        (!bold, !italic),
    ];
    for (want_bold, want_italic) in preferences {
        for (entry_bold, entry_italic, file, index) in &candidates {
            if *entry_bold == want_bold
                && *entry_italic == want_italic
                && let Some(face) = load(file, *index)
            {
                return Some(Selection {
                    face,
                    synthetic_bold: bold && !entry_bold,
                    synthetic_italic: italic && !entry_italic,
                });
            }
        }
    }
    None
}

fn load(file: &str, index: u32) -> Option<Rc<FaceData>> {
    let key = (file.to_string(), index);
    if let Some(loaded) = REGISTRY.with(|registry| registry.borrow().loaded.get(&key).cloned()) {
        return loaded;
    }
    let face = read(file)
        .and_then(|bytes| parse(bytes, index))
        .map(Rc::new);
    if face.is_none() {
        Log::once(
            LogSeverity::Warning,
            &format!("fontload:{file}#{index}"),
            &format!("The font DATA/FONTS/{file} could not be read"),
        );
    }
    REGISTRY.with(|registry| registry.borrow_mut().loaded.insert(key, face.clone()));
    face
}

fn parse(bytes: Vec<u8>, index: u32) -> Option<FaceData> {
    let tables = FontRef::from_index(&bytes, index).ok()?;
    let hhea = tables.hhea().ok()?;
    let head = tables.head().ok()?;
    let units_per_em = head.units_per_em() as i32;
    let ascender = hhea.ascender().to_i16() as i32;
    let descender = hhea.descender().to_i16() as i32;
    let os2 = tables.os2().ok();
    let (ascent, descent) = os2
        .as_ref()
        .map(|os2| {
            (
                os2.us_win_ascent() as i32,
                (os2.us_win_descent() as i16 as i32).abs(),
            )
        })
        .filter(|&(ascent, descent)| ascent + descent != 0)
        .unwrap_or((ascender, -descender));
    let default_line = Line {
        position: units_per_em / 4,
        thickness: units_per_em / 20,
    };
    Some(FaceData {
        family: family_name(&tables).unwrap_or_default(),
        units_per_em,
        ascent,
        descent,
        external_leading: hhea.line_gap().to_i16() as i32
            - (ascent + descent - (ascender - descender)),
        average_char_width: os2
            .as_ref()
            .map_or(units_per_em / 2, |os2| os2.x_avg_char_width() as i32),
        max_char_width: head.x_max() as i32 - head.x_min() as i32,
        underline: tables.post().ok().map_or(
            Line {
                position: -units_per_em / 10,
                ..default_line
            },
            |post| Line {
                position: post.underline_position().to_i16() as i32,
                thickness: post.underline_thickness().to_i16() as i32,
            },
        ),
        strikeout: os2.as_ref().map_or(default_line, |os2| Line {
            position: os2.y_strikeout_position() as i32,
            thickness: os2.y_strikeout_size() as i32,
        }),
        vertical_metrics: tables
            .table_data(Tag::new(b"VDMX"))
            .and_then(|table| vertical_metrics(table.as_bytes()))
            .unwrap_or_default(),
        linear_thresholds: tables
            .table_data(Tag::new(b"LTSH"))
            .and_then(|table| table.as_bytes().get(4..))
            .unwrap_or_default()
            .to_vec(),
        font: Font::new(bytes, index)?,
    })
}

fn vertical_metrics(table: &[u8]) -> Option<Vec<VerticalMetrics>> {
    let word = |offset: usize| {
        Some(u16::from_be_bytes(table.get(offset..offset + 2)?.try_into().ok()?) as usize)
    };
    let ratios = word(4)?;
    let square = (0..ratios).find(|index| {
        matches!(
            table.get(7 + 4 * index..10 + 4 * index),
            Some([0, 0, 0] | [1, 0..=1, 1..=255])
        )
    })?;
    let group = word(6 + 4 * ratios + 2 * square)?;
    let record = |index| {
        let offset = group + 4 + 6 * index;
        Some(VerticalMetrics {
            pixels_per_em: word(offset)? as i32,
            ascent: word(offset + 2)? as i16 as i32,
            descent: -(word(offset + 4)? as i16 as i32),
        })
    };
    (0..word(group)?).map(record).collect()
}

fn family_name<'a>(tables: &impl TableProvider<'a>) -> Option<String> {
    Some(
        Names::from_sfnt(tables)
            .get(NameId::FAMILY_NAME)?
            .english_or_first()?
            .name()
            .chars()
            .collect(),
    )
}

fn ensure_family(family: &str) {
    let scanned = REGISTRY.with(|registry| {
        let mut registry = registry.borrow_mut();
        if registry.all_scanned || registry.scanned.iter().any(|scanned| scanned == family) {
            return true;
        }
        registry.scanned.push(family.to_string());
        false
    });
    if scanned {
        return;
    }
    let Some((_, styles)) = FACE_FILES.iter().find(|(known, _)| *known == family) else {
        scan_all();
        return;
    };
    let files = list();
    let mut found = Vec::new();
    for (style, names) in styles.iter().enumerate() {
        if let Some(file) = names
            .iter()
            .find_map(|name| files.iter().find(|file| eq_ignore_case(file, name)))
        {
            found.push(Entry {
                family: family.to_string(),
                bold: style & 1 != 0,
                italic: style & 2 != 0,
                file: file.clone(),
                index: 0,
            });
        }
    }
    REGISTRY.with(|registry| registry.borrow_mut().entries.extend(found));
}

fn scan_all() {
    let done =
        REGISTRY.with(|registry| std::mem::replace(&mut registry.borrow_mut().all_scanned, true));
    if done {
        return;
    }
    let mut found = Vec::new();
    for file in list().into_iter().filter(|file| is_font_file(file)) {
        let Some(bytes) = read(&file) else {
            continue;
        };
        for (index, font) in
            (0..).map_while(|index| Some((index, FontRef::from_index(&bytes, index).ok()?)))
        {
            if let Some(name) = family_name(&font) {
                let style = font.os2().map(|os2| os2.fs_selection()).unwrap_or_default();
                found.push(Entry {
                    family: name.to_lowercase(),
                    bold: style.contains(SelectionFlags::BOLD),
                    italic: style.contains(SelectionFlags::ITALIC),
                    file: file.clone(),
                    index,
                });
            }
        }
    }
    REGISTRY.with(|registry| {
        let mut registry = registry.borrow_mut();
        found.retain(|entry| {
            !registry
                .entries
                .iter()
                .any(|known| known.file == entry.file && known.index == entry.index)
        });
        registry.entries.extend(found);
    });
}
