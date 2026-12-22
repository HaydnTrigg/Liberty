use crate::common::BehaviorStateGraph;
use crate::common::DataFiles;
use crate::common::ai::BehaviorTypes;
use crate::common::ai::StateGraphList;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;

thread_local! {
    static STATE_GRAPHS_STATE_GRAPH_FILE: RefCell<Option<String>> = RefCell::new(Some("AI\\state_graph.db".to_string()));
}

pub struct StateGraphs;

impl StateGraphs {
    pub fn with_state_graph_file<R>(f: impl FnOnce(&RefCell<Option<String>>) -> R) -> R {
        STATE_GRAPHS_STATE_GRAPH_FILE.with(f)
    }
    pub fn get_state_graph(name: Option<&str>, r#type: StateGraphsGraphType) -> i32 {
        let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
        for graph_index in 0..loaded.count.get() {
            let graph = loaded.graphs.borrow()[graph_index as usize].clone();
            if name.is_some_and(|name| eq_ignore_case(&graph.name.borrow(), name))
                && graph.kind.get() == r#type
            {
                return graph.id.get();
            }
        }
        -1
    }
    pub fn get_state_graph_id(id: i32, r#type: StateGraphsGraphType) -> i32 {
        match Self::find_state_graph(id) {
            None => -1,
            Some(graph) => {
                let name = graph.name.borrow().clone();
                Self::get_state_graph(Some(&name), r#type)
            }
        }
    }
    pub fn find_state_graph(id: i32) -> Option<Rc<BehaviorStateGraph>> {
        let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
        for graph_index in 0..loaded.count.get() {
            let graph = loaded.graphs.borrow()[graph_index as usize].clone();
            if graph.id.get() == id {
                return Some(graph);
            }
        }
        None
    }
    pub fn load_state_graphs(file: Option<&str>) {
        let mut content = String::new();
        if !DataFiles::read(file, &mut content) {
            Log::error("StateGraphs: unable to load state graph definitions");
            return;
        }

        let text = match content.find('\0') {
            Some(terminator) => &content[..terminator],
            None => &content[..],
        };
        let words: Vec<&str> = text.split_whitespace().collect();
        let mut word_index = 0usize;
        let mut next_word = || {
            if word_index < words.len() {
                word_index += 1;
                words[word_index - 1]
            } else {
                ""
            }
        };

        next_word();
        let graph_count = Numbers::parse_clamped_int(next_word());
        next_word();
        let behavior_count = Numbers::parse_clamped_int(next_word());
        if behavior_count != BehaviorTypes::COUNT {
            Log::error(
                "StateGraphs: state graph definitions don't sync with current behavior list, need to re-save state_graph.ini",
            );
            return;
        }

        let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
        loaded.allocate(graph_count);
        for graph_index in 0..graph_count {
            let graph = loaded.graphs.borrow()[graph_index as usize].clone();
            *graph.name.borrow_mut() = next_word().to_string();
            graph.kind.set(if next_word().contains("ESCORT") {
                StateGraphsGraphType::Escort
            } else {
                StateGraphsGraphType::Leader
            });
            for current_behavior in 0..BehaviorTypes::COUNT {
                for next_behavior in 0..BehaviorTypes::COUNT {
                    let weight = Numbers::parse_double(next_word()) as f32;
                    graph.weights.borrow_mut()[current_behavior as usize][next_behavior as usize] =
                        weight;
                }
            }
            graph.id.set(graph_index);
        }
    }
    pub fn free_state_graphs() {
        let loaded = StateGraphList::with_loaded(|cell| cell.borrow().clone());
        loaded.clear();
    }
}

#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum StateGraphsGraphType {
    #[default]
    Leader = 0,
    Escort = 1,
}
