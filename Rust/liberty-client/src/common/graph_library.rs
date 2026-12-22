use crate::common::Graph;
use crate::common::GraphBase;
use crate::common::GraphCurveData;
use crate::common::GraphElementType;
use crate::common::GraphPoint;
use crate::common::GraphRange;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IniReaderExtensionsTrait;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::MessageBox;
use liberty_platform::MessageBoxStyle;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GRAPH_LIBRARY_GRAPHS: RefCell<Vec<Rc<GraphLibraryLibraryGraph>>> = RefCell::new(Default::default());
}

pub struct GraphLibrary;

impl GraphLibrary {
    pub const MAX_POINTS: i32 = 1024;
    pub fn with_graphs<R>(f: impl FnOnce(&RefCell<Vec<Rc<GraphLibraryLibraryGraph>>>) -> R) -> R {
        GRAPH_LIBRARY_GRAPHS.with(f)
    }
    pub fn find(nickname: Option<&str>) -> Option<Rc<dyn Graph>> {
        let graph = Self::find_graph(nickname);
        if let Some(graph) = &graph {
            graph.add_ref();
        } else {
            Log::warning(&format!(
                "GraphLibrary: failed to find '{}'",
                nickname.unwrap_or("")
            ));
        }

        graph.map(|graph| graph as Rc<dyn Graph>)
    }
    pub fn load(file: &str) {
        let mut points = vec![GraphPoint::default(); Self::MAX_POINTS as usize];

        let mut ini = IniReader::new();
        if !ini.open(file) {
            Self::report_error(Some(file), Some("Error: unable to open IGraph file"));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("IGraph") {
                continue;
            }

            let mut nickname = String::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    nickname = ini.value();
                    continue;
                }

                if !ini.is_value("type") {
                    continue;
                }

                let r#type = Self::parse_element_type(Some(&ini.value()));
                if r#type == GraphElementType::None {
                    Self::report_error(Some(&ini.value()), Some("Error: invalid IGraph type"));
                    continue;
                }

                let mut count = 0i32;
                while ini.read_value() {
                    if ini.is_value("point") {
                        if count == Self::MAX_POINTS {
                            Log::warning(&format!(
                                "GraphLibrary: '{}' has more than {} points",
                                nickname,
                                Self::MAX_POINTS
                            ));
                            continue;
                        }

                        let point = &mut points[count as usize];
                        point.input = ini.get_float(0);
                        if r#type == GraphElementType::Float {
                            point.set_value(ini.get_float(1));
                        } else {
                            point.set_packed(ini.get_number(1) as i64 as u32);
                        }

                        count += 1;
                    } else {
                        Self::report_error(
                            Some(&ini.line()),
                            Some("Error: unknown IGraph parameter"),
                        );
                    }
                }

                if count == 0 {
                    Self::report_error(Some(&nickname), Some("Error: IGraph without points"));
                    continue;
                }

                if let Some(graph) = Self::create_graph(&nickname) {
                    let curve = GraphCurveData::new();
                    curve.r#type.set(r#type);
                    curve.count.set(count as u32);
                    *curve.points.borrow_mut() = Some(std::mem::take(&mut points));
                    graph.set_curve(&curve);
                    points = curve
                        .points
                        .borrow_mut()
                        .take()
                        .expect("The curve has no points.");
                } else {
                    Self::report_error(
                        Some(&nickname),
                        Some("Error: unable to create IGraph object (duplicate?)"),
                    );
                }
            }
        }
    }
    pub fn shutdown() {
        while let Some(graph) = Self::with_graphs(|graphs| graphs.borrow().first().cloned()) {
            graph.release();
        }
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.graph"));
        let mut index = 0i32;
        let graphs = Self::with_graphs(|graphs| graphs.borrow().clone());
        for graph in &graphs {
            let _scope = CensusScope::new(census.clone(), &format!("graph[{}]", index));
            index += 1;
            census.text(Some("nickname"), Some(&graph.nickname.borrow()));
            census.integer(Some("type"), graph.curve.r#type.get() as i64);
            census.flag(Some("range.clamp"), graph.input_range.clamp);
            census.real(Some("range.low"), graph.input_range.low.get());
            census.real(Some("range.high"), graph.input_range.high.get());
            census.integer(Some("point.count"), i64::from(graph.curve.count.get()));
            for point_index in 0..graph.curve.count.get() {
                let point = graph.point(point_index as i32);
                let _element = CensusScope::new(census.clone(), &format!("point[{}]", point_index));
                census.real(Some("t"), point.input);
                if graph.curve.r#type.get() == GraphElementType::Float {
                    census.real(Some("value"), point.value());
                } else {
                    census.hex(Some("value"), point.packed());
                }
            }
        }
        let _count_scope = CensusScope::new(census.clone(), "graph");
        census.integer(Some("count"), i64::from(index));
    }
    pub fn report_error(text: Option<&str>, caption: Option<&str>) {
        MessageBox::show(0, text, caption, MessageBoxStyle::Ok);
    }
    pub fn parse_element_type(value: Option<&str>) -> GraphElementType {
        let Some(value) = value else {
            return GraphElementType::None;
        };

        if eq_ignore_case(value, "FLOAT") {
            return GraphElementType::Float;
        }

        if eq_ignore_case(value, "COLOR") {
            return GraphElementType::Color;
        }

        if eq_ignore_case(value, "INTEGER") {
            return GraphElementType::Integer;
        }

        GraphElementType::None
    }
    pub fn find_graph(nickname: Option<&str>) -> Option<Rc<GraphLibraryLibraryGraph>> {
        let nickname = nickname?;
        let graphs = Self::with_graphs(|graphs| graphs.borrow().clone());
        graphs
            .into_iter()
            .find(|graph| eq_ignore_case(&graph.get_name(), nickname))
    }
    pub fn create_graph(nickname: &str) -> Option<Rc<GraphLibraryLibraryGraph>> {
        if Self::find_graph(Some(nickname)).is_some() {
            return None;
        }

        let graph = GraphLibraryLibraryGraph::new();
        Self::with_graphs(|graphs| graphs.borrow_mut().push(graph.clone()));
        if graph.init(nickname.to_string()) {
            return Some(graph);
        }

        Self::with_graphs(|graphs| graphs.borrow_mut().pop());
        graph.delete();
        None
    }
}

pub struct GraphLibraryLibraryGraph {
    pub this: Weak<Self>,
    pub base: GraphBase,
    pub nickname: RefCell<String>,
    pub curve: Rc<GraphCurveData>,
    pub input_range: Rc<GraphRange>,
    pub reference_count: Cell<i32>,
}

impl GraphLibraryLibraryGraph {
    pub fn new() -> Rc<Self> {
        let graph = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GraphBase::new(),
            nickname: RefCell::new(String::new()),
            curve: GraphCurveData::new(),
            input_range: GraphRange::new(false, 0.0, 0.0),
            reference_count: Cell::new(0),
        });
        graph.curve.r#type.set(GraphElementType::None);
        graph.curve.count.set(0);
        *graph.curve.points.borrow_mut() = None;
        graph
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.free_points();
    }
    pub fn init(&self, nickname: String) -> bool {
        if self.reference_count.get() == 0 && self.curve.points.borrow().is_none() {
            *self.nickname.borrow_mut() = nickname;
            self.add_ref();
            return true;
        }

        false
    }
    pub fn free_points(&self) {
        let mut points = self.curve.points.borrow_mut();
        if points.is_some() {
            *points = None;
        }
    }
    pub fn allocate(&self, count: u32) {
        if self.curve.points.borrow().is_none() || count != self.curve.count.get() {
            self.curve
                .points
                .borrow_mut()
                .get_or_insert_with(Vec::new)
                .resize(count as usize, GraphPoint::default());
            self.curve.count.set(count);
        }
    }
    fn point(&self, index: i32) -> GraphPoint {
        self.curve
            .points
            .borrow()
            .as_ref()
            .expect("The curve has no points.")[index as usize]
    }
    pub fn locate(
        &self,
        input: f32,
        source_range: Option<&Rc<GraphRange>>,
        lower_index: &mut i32,
        upper_index: &mut i32,
    ) -> f32 {
        let position = if let Some(source_range) = source_range {
            source_range.normalize(source_range.wrap(input))
                * (self.input_range.high.get() - self.input_range.low.get())
                + self.input_range.low.get()
        } else {
            self.input_range.wrap(input)
        };

        let mut lower = 0i32;
        let mut upper = self.curve.count.get() as i32 - 1;
        if position <= self.point(0).input {
            upper = 0;
        } else if position >= self.point(upper).input {
            lower = upper;
        } else {
            while upper - lower > 1 {
                let middle = (lower + upper) / 2;
                if position < self.point(middle).input {
                    upper = middle;
                } else {
                    lower = middle;
                }
            }
        }

        *lower_index = lower;
        *upper_index = upper;
        position
    }
}

impl Graph for GraphLibraryLibraryGraph {
    fn graph_base(&self) -> &GraphBase {
        &self.base
    }
    fn graph_rc(&self) -> Rc<dyn Graph> {
        self.rc()
    }
    fn get_name(&self) -> String {
        self.nickname.borrow().clone()
    }
    fn set_curve(&self, curve: &Rc<GraphCurveData>) {
        self.curve.r#type.set(curve.r#type.get());

        let same = (Rc::ptr_eq(curve, &self.curve)
            || (curve.points.borrow().is_none() && self.curve.points.borrow().is_none()))
            && curve.count.get() <= self.curve.count.get();
        if curve.count.get() != self.curve.count.get() {
            if curve.count.get() > 0 {
                self.allocate(curve.count.get());
            } else {
                self.free_points();
            }
        }

        if !same {
            let source = curve.points.borrow();
            let source =
                &source.as_ref().expect("The curve has no points.")[..curve.count.get() as usize];
            let mut target = self.curve.points.borrow_mut();
            let target = target.as_mut().expect("The curve has no points.");
            target[..source.len()].copy_from_slice(source);
        }

        let first = self.point(0).input;
        self.input_range.low.set(first);
        self.input_range.high.set(first);
        for point_index in 1..self.curve.count.get() {
            let input = self.point(point_index as i32).input;
            self.input_range
                .low
                .set(if input < self.input_range.low.get() {
                    input
                } else {
                    self.input_range.low.get()
                });
            self.input_range
                .high
                .set(if self.input_range.high.get() < input {
                    input
                } else {
                    self.input_range.high.get()
                });
        }
    }
    fn get_value(&self, input: f32, range: Option<&Rc<GraphRange>>) -> f32 {
        let mut lower_index = 0i32;
        let mut upper_index = 0i32;
        let position = self.locate(input, range, &mut lower_index, &mut upper_index);
        let lower = self.point(lower_index);
        let upper = self.point(upper_index);

        let span = upper.input - lower.input;
        let lower_share = if span > 0.0 {
            (upper.input - position) / span
        } else {
            1.0
        };
        (1.0 - lower_share) * upper.value() + lower.value() * lower_share
    }
    fn get_packed(&self, input: f32, range: Option<&Rc<GraphRange>>) -> u32 {
        let mut lower_index = 0i32;
        let mut upper_index = 0i32;
        let position = self.locate(input, range, &mut lower_index, &mut upper_index);
        let lower = self.point(lower_index);
        let upper = self.point(upper_index);

        let span = upper.input - lower.input;
        let upper_share = if span > 0.0 {
            (position - lower.input) / span
        } else {
            1.0
        };
        let lower_share = 1.0 - upper_share;

        let lower_color = lower.packed();
        let upper_color = upper.packed();
        let red = FloatConversion::float_to_int(
            ((lower_color >> 16) & 0xFF) as f32 * lower_share
                + ((upper_color >> 16) & 0xFF) as f32 * upper_share,
        ) as u32;
        let alpha = FloatConversion::float_to_int(
            (lower_color >> 24) as f32 * lower_share + (upper_color >> 24) as f32 * upper_share,
        ) as u32;
        let green = FloatConversion::float_to_int(
            ((lower_color >> 8) & 0xFF) as f32 * lower_share
                + ((upper_color >> 8) & 0xFF) as f32 * upper_share,
        ) as u32;
        let blue = FloatConversion::float_to_int(
            (lower_color & 0xFF) as f32 * lower_share + (upper_color & 0xFF) as f32 * upper_share,
        ) as u32;
        ((alpha & 0xFF) << 24) | ((red & 0xFF) << 16) | ((green & 0xFF) << 8) | (blue & 0xFF)
    }
    fn add_ref(&self) {
        self.reference_count
            .set(self.reference_count.get().wrapping_add(1));
    }
    fn release(&self) {
        self.reference_count
            .set(self.reference_count.get().wrapping_sub(1));
        if self.reference_count.get() != 0 {
            return;
        }

        let index = GraphLibrary::with_graphs(|graphs| {
            graphs
                .borrow()
                .iter()
                .position(|graph| std::ptr::eq(Rc::as_ptr(graph), self))
        });
        if let Some(index) = index {
            GraphLibrary::with_graphs(|graphs| graphs.borrow_mut().remove(index));
            self.delete();
        }
    }
}
