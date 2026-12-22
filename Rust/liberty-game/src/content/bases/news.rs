use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use crate::common::BaseId;
use crate::common::CacheString;
use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::FormattedText;
use crate::common::IniFields;
use crate::common::NewsIcon;
use crate::common::StringId;
use crate::content::BaseVisit;
use crate::content::ContentCensus;
use crate::content::ContentModule;
use crate::content::StoryStates;
use crate::content::bases::NewsItem;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static NEWS_NEWS_ICONS: RefCell<Vec<Rc<ArchetypeNameValue<NewsIcon>>>> = RefCell::new(initial_news_icons());
    static NEWS_NEWS_FIELDS: Rc<IniFields<Rc<NewsItem>>> = News::initial_news_fields();
}

fn initial_news_icons() -> Vec<Rc<ArchetypeNameValue<NewsIcon>>> {
    vec![
        ArchetypeNameValue::new_value(Some("critical"), NewsIcon::Critical),
        ArchetypeNameValue::new_value(Some("world"), NewsIcon::World),
        ArchetypeNameValue::new_value(Some("mission"), NewsIcon::Mission),
        ArchetypeNameValue::new_value(Some("system"), NewsIcon::System),
        ArchetypeNameValue::new_value(Some("faction"), NewsIcon::Faction),
        ArchetypeNameValue::new_value(Some("universe"), NewsIcon::Universe),
    ]
}

pub struct News;

impl News {
    pub fn with_news_icons<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<NewsIcon>>>>) -> R,
    ) -> R {
        NEWS_NEWS_ICONS.with(f)
    }
    fn initial_news_fields() -> Rc<IniFields<Rc<NewsItem>>> {
        IniFields::new()
            .with("base", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                let mut base = BaseId::none();
                GameApi::get_base_id(&mut base, Some(&ini.value()));
                news.bases.add_unique(&base);
            })
            .with("rank", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                let mut first = news.first_story_state.get();
                StoryStates::find(&ini.get_string(0), &mut first);
                news.first_story_state.set(first);
                let mut last = news.last_story_state.get();
                StoryStates::find(&ini.get_string(1), &mut last);
                news.last_story_state.set(last);
            })
            .with("breaking", |news: &Rc<NewsItem>, _ini: &mut IniReader| {
                news.description.breaking.set(true)
            })
            .with("autoselect", |news: &Rc<NewsItem>, _ini: &mut IniReader| {
                news.description.autoselect.set(true)
            })
            .with("icon", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                let mut icon = news.description.icon.get();
                News::with_news_icons(|icons| {
                    Archetype::find_name(&icons.borrow(), Some(&ini.value()), &mut icon)
                });
                news.description.icon.set(icon);
            })
            .with("category", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                News::read_mad_lib(ini, &news.description.category)
            })
            .with("headline", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                News::read_mad_lib(ini, &news.description.headline)
            })
            .with("text", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                news.description
                    .text
                    .begin_mad_lib(StringId(ini.get_int(0) as u32));
                let mut value_index = 1;
                while !ini.is_empty(value_index) {
                    news.description
                        .text
                        .append_string(StringId(ini.get_int(value_index) as u32));
                    value_index += 1;
                }
            })
            .with("logo", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                *news.description.logo.borrow_mut() =
                    Some(CacheString::new_text(Some(&ini.value())).get_string())
            })
            .with("audio", |news: &Rc<NewsItem>, ini: &mut IniReader| {
                *news.description.audio.borrow_mut() =
                    Some(CacheString::new_text(Some(&ini.value())).get_string())
            })
    }
    fn news_fields() -> Rc<IniFields<Rc<NewsItem>>> {
        NEWS_NEWS_FIELDS.with(Clone::clone)
    }
    pub fn load(ini: &mut IniReader) {
        let module = ContentModule::current();
        let old = module.news.borrow().clone();
        for item in &old {
            item.delete();
        }
        module.news.borrow_mut().clear();
        while ini.read_header() {
            if ini.is_header("NewsItem") {
                let item = NewsItem::new();
                News::read_news_item(ini, &item);
                module.news.borrow_mut().push(item);
            }
        }
    }
    pub fn add_base_news(visit: &Rc<BaseVisit>, base: BaseId, player: &Rc<ContentPlayer>) {
        let news_items = ContentModule::current().news.borrow().clone();
        for news in &news_items {
            if news.bases.base.borrow().contains(&base)
                && player.story_state.get() >= news.first_story_state.get()
                && player.story_state.get() <= news.last_story_state.get()
            {
                news.description.base_2.set(base);
                let id = Gameflow::news_broadcast_create(&news.description);
                visit.news.borrow_mut().push(id);
            }
        }
    }
    pub fn census(census: &Rc<CensusWriter>) {
        let news = ContentModule::current().news.borrow().clone();
        for (news_index, item) in news.iter().enumerate() {
            let _scope = CensusScope::new(census.clone(), &format!("news[{}]", news_index as u32));
            {
                let _bases = CensusScope::new(census.clone(), "base");
                let bases = item.bases.base.borrow().clone();
                census.integer(Some("count"), bases.len() as i64);
                for (base_index, base) in bases.iter().enumerate() {
                    let key = format!("[{}]", base_index);
                    census.hex(Some(&key), base.value);
                }
            }
            census.integer(Some("min_rank"), item.first_story_state.get().0 as i64);
            census.integer(Some("max_rank"), item.last_story_state.get().0 as i64);
            census.hex(Some("desc.base"), item.description.base_2.get().value);
            census.flag(Some("desc.breaking"), item.description.breaking.get());
            census.flag(Some("desc.autoselect"), item.description.autoselect.get());
            census.integer(Some("desc.icon"), item.description.icon.get().0 as i64);
            ContentCensus::write_formatted_text(
                census,
                "desc.category",
                &item.description.category,
            );
            ContentCensus::write_formatted_text(
                census,
                "desc.headline",
                &item.description.headline,
            );
            ContentCensus::write_formatted_text(census, "desc.text", &item.description.text);
            census.text(Some("desc.logo"), item.description.logo.borrow().as_deref());
            census.text(
                Some("desc.audio"),
                item.description.audio.borrow().as_deref(),
            );
        }
        let _news_scope = CensusScope::new(census.clone(), "news");
        census.integer(Some("count"), news.len() as i64);
    }
    pub fn read_mad_lib(ini: &mut IniReader, text: &Rc<FormattedText>) {
        text.begin_mad_lib(StringId(ini.get_int(0) as u32));
    }
    pub fn read_news_item(ini: &mut IniReader, news: &Rc<NewsItem>) {
        let fields = News::news_fields();
        while ini.read_value() {
            fields.read(ini, news);
        }
    }
}
