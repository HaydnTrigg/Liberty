use indexmap::IndexMap;
use liberty_files::text::AsciiLowerCaseKey;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;

thread_local! {
    static STRING_CACHE_EMPTY_STRING: RefCell<String> = RefCell::new("".to_string());
    static STRING_CACHE_POOL_BOTTOM: Cell<u32> = const { Cell::new(1) };
    static STRING_CACHE_POOL_TOP: Cell<u32> = const { Cell::new(1572864) };
    static STRING_CACHE_STRINGS: RefCell<Option<IndexMap<AsciiLowerCaseKey, String>>> = RefCell::new(Default::default());
}

pub struct StringCache;

impl StringCache {
    pub fn with_empty_string<R>(f: impl FnOnce(&RefCell<String>) -> R) -> R {
        STRING_CACHE_EMPTY_STRING.with(f)
    }
    pub const POOL_SIZE: u32 = 1572864;
    pub fn pool_bottom() -> u32 {
        STRING_CACHE_POOL_BOTTOM.with(Cell::get)
    }
    pub fn set_pool_bottom(value: u32) {
        STRING_CACHE_POOL_BOTTOM.with(|cell| cell.set(value));
    }
    pub fn pool_top() -> u32 {
        STRING_CACHE_POOL_TOP.with(Cell::get)
    }
    pub fn set_pool_top(value: u32) {
        STRING_CACHE_POOL_TOP.with(|cell| cell.set(value));
    }
    pub fn with_strings<R>(
        f: impl FnOnce(&RefCell<Option<IndexMap<AsciiLowerCaseKey, String>>>) -> R,
    ) -> R {
        STRING_CACHE_STRINGS.with(f)
    }
    pub fn allocate(text: Option<&str>, unique: bool) -> String {
        let text = match text {
            Some(text) if !text.is_empty() => text,
            _ => return STRING_CACHE_EMPTY_STRING.with(|empty| empty.borrow().clone()),
        };
        let length = text.encode_utf16().count() as i32;
        if unique {
            if !StringCache::fits(length) {
                return STRING_CACHE_EMPTY_STRING.with(|empty| empty.borrow().clone());
            }
            StringCache::set_pool_top(StringCache::pool_top().wrapping_sub((length + 1) as u32));
            return text.to_string();
        }
        let key = AsciiLowerCaseKey::new(text);
        let found = STRING_CACHE_STRINGS.with(|strings| {
            strings
                .borrow_mut()
                .get_or_insert_with(IndexMap::new)
                .get(&key)
                .cloned()
        });
        if let Some(found) = found {
            return found;
        }
        if !StringCache::fits(length) {
            return STRING_CACHE_EMPTY_STRING.with(|empty| empty.borrow().clone());
        }
        let cached = text.to_string();
        STRING_CACHE_STRINGS.with(|strings| {
            strings
                .borrow_mut()
                .get_or_insert_with(IndexMap::new)
                .insert(key, cached.clone());
        });
        StringCache::set_pool_bottom(StringCache::pool_bottom().wrapping_add((length + 1) as u32));
        cached
    }
    pub fn shutdown() {
        STRING_CACHE_STRINGS.with(|strings| *strings.borrow_mut() = None);
    }
    pub fn fits(length: i32) -> bool {
        if (length as u32).wrapping_add(1)
            > StringCache::pool_top().wrapping_sub(StringCache::pool_bottom())
        {
            Log::error(&format!(
                "StringCache overflow! ({} KB)",
                (StringCache::POOL_SIZE / 1024) as i32
            ));
            return false;
        }
        true
    }
}
