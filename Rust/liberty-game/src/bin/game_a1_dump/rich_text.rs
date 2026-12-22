use liberty_engine::cameras::IFxCamera;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::cameras::ViewPane;
use liberty_engine::cameras::Visibility;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::text::TextLibrary;
use liberty_game::common::AttributeStackNode;
use liberty_game::common::AttributeStackNodeOperation;
use liberty_game::common::BaseId;
use liberty_game::common::BinaryRdlReader;
use liberty_game::common::BinaryRdlWriter;
use liberty_game::common::ClipNode;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::FormattedTextNavigationMarker;
use liberty_game::common::GdiTextContext;
use liberty_game::common::GoodId;
use liberty_game::common::ImageNode;
use liberty_game::common::JustifyNode;
use liberty_game::common::ParagraphNode;
use liberty_game::common::PositionNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReader;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RdlWriter;
use liberty_game::common::RdlxReader;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::RichTextArea;
use liberty_game::common::RichTextLayout;
use liberty_game::common::ScreenProjection;
use liberty_game::common::ScreenRectangle;
use liberty_game::common::StringId;
use liberty_game::common::StyleCollection;
use liberty_game::common::StyleNode;
use liberty_game::common::SystemId;
use liberty_game::common::TextAttributesNode;
use liberty_game::common::TextConversions;
use liberty_game::common::TextJustify;
use liberty_game::common::TextNode;
use liberty_game::common::TextRenderAttributes;
use liberty_game::common::TextRenderContext;
use liberty_game::common::TextRenderContextBase;
use liberty_game::common::TextRenderContextFontDescription;
use liberty_game::common::TextRenderContextImage;
use liberty_game::common::TextRenderContextImageBase;
use liberty_game::common::TextSpanNode;
use liberty_game::common::TextStyle;
use liberty_game::common::VisualSize;
use liberty_platform::FloatConversion;
use liberty_platform::interop::Rect;
use liberty_platform::interop::gdi;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::fmt::Write;
use std::rc::Rc;
use std::rc::Weak;

const MODULE_COUNT: u32 = 7;

const FULL_LAYOUTS: usize = 40;

struct TestImage {
    this: Weak<Self>,
    base: TextRenderContextImageBase,
}

impl TestImage {
    fn new(width: f32, height: f32) -> Rc<Self> {
        let image = Rc::new_cyclic(|this| TestImage {
            this: this.clone(),
            base: TextRenderContextImageBase::new(),
        });
        image.base.width.set(width);
        image.base.height.set(height);
        image
    }
}

impl TextRenderContextImage for TestImage {
    fn text_render_context_image_base(&self) -> &TextRenderContextImageBase {
        &self.base
    }
    fn text_render_context_image_rc(&self) -> Rc<dyn TextRenderContextImage> {
        self.this.upgrade().expect("image")
    }
}

struct TestContext {
    this: Weak<Self>,
    base: TextRenderContextBase,
    clip: Cell<Rect>,
    log: RefCell<String>,
}

impl TestContext {
    fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| TestContext {
            this: this.clone(),
            base: TextRenderContextBase::new(),
            clip: Cell::new(Rect::default()),
            log: RefCell::new(String::new()),
        })
    }
    fn flags(&self) -> i32 {
        self.base.current_attributes.flags() as i32
    }
    fn unit_width(&self, unit: u16) -> i32 {
        let flags = self.flags();
        3 + (unit as i32 % 7) + ((flags >> 3) & 3) + (flags & 1)
    }
    fn cell(&self) -> i32 {
        12 + ((self.flags() >> 3) & 3) * 2
    }
    fn ascent(&self) -> i32 {
        self.cell() - 3 - ((self.flags() >> 3) & 1)
    }
    fn width(&self, text: &str, length: i32) -> i32 {
        text.encode_utf16()
            .take(length.max(0) as usize)
            .map(|unit| self.unit_width(unit))
            .sum()
    }
}

impl TextRenderContext for TestContext {
    fn text_render_context_base(&self) -> &TextRenderContextBase {
        &self.base
    }
    fn text_render_context_rc(&self) -> Rc<dyn TextRenderContext> {
        self.this.upgrade().expect("context")
    }
    fn get_cell_height(&self) -> i32 {
        self.cell()
    }
    fn get_text_visual_size(&self, text: Option<&str>, size: &Rc<VisualSize>, length: i32) {
        let Some(text) = text else {
            size.ascent.set(0);
            size.descent.set(0);
            return;
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        size.width.set(self.width(text, length));
        size.height.set(self.cell());
        size.ascent.set(self.ascent());
        size.descent.set(self.cell() - self.ascent());
    }
    fn get_font_metrics(&self, ascent: &mut i32, descent: &mut i32) {
        *ascent = self.ascent();
        *descent = self.cell() - self.ascent();
    }
    fn get_text_fit(&self, text: Option<&str>, width: i32, fit: &mut i32, length: i32) {
        let text = match text {
            Some(text) if length != 0 => text,
            _ => {
                *fit = 0;
                return;
            }
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        let mut used = 0;
        let mut count = 0;
        for unit in text.encode_utf16().take(length.max(0) as usize) {
            used += self.unit_width(unit);
            if used > width {
                break;
            }
            count += 1;
        }
        *fit = count;
    }
    fn execute_text(&self, text: Option<&str>, render: bool, length: i32) {
        let Some(text) = text else {
            return;
        };
        let length = if length == -1 {
            text.encode_utf16().count() as i32
        } else {
            length
        };
        if render {
            let units: Vec<u16> = text.encode_utf16().take(length.max(0) as usize).collect();
            let _ = write!(
                self.log.borrow_mut(),
                " X{},{}:{:06x}/{:02x}\"{}\"",
                self.base.position_x.get(),
                self.base.position_y.get(),
                self.base.current_attributes.color(),
                self.flags(),
                escape_units(&units)
            );
        }
        self.base
            .position_x
            .set(self.base.position_x.get() + self.width(text, length));
    }
    fn execute_image(&self, image: &Rc<dyn TextRenderContextImage>, render: bool) {
        let width = image.text_render_context_image_base().width.get();
        if render {
            let _ = write!(
                self.log.borrow_mut(),
                " G{},{}:{:08x}",
                self.base.position_x.get(),
                self.base.position_y.get(),
                width.to_bits()
            );
        }
        self.base.position_x.set(FloatConversion::float_to_int(
            self.base.position_x.get() as f32 + RichTextLayout::image_scale() * width,
        ));
    }
    fn set_clip_rectangle(&self, rectangle: Rect) {
        self.clip.set(rectangle);
    }
    fn get_clip_rectangle(&self, rectangle: &mut Rect) {
        *rectangle = self.clip.get();
    }
    fn create_image(&self, file_name: Option<&str>) -> Option<Rc<dyn TextRenderContextImage>> {
        let length = file_name.map_or(0, |name| name.encode_utf16().count());
        Some(TestImage::new(length as f32 * 2.5, 10.0))
    }
    fn destroy_image(&self, image: Option<&Rc<dyn TextRenderContextImage>>) {
        if let Some(image) = image {
            image.delete();
        }
    }
}

struct TestCamera {
    position: Vector,
    orientation: Matrix3,
    pane: ViewPane,
    z_near: f32,
    horizontal: f32,
    vertical: f32,
}

impl IFxCamera for TestCamera {
    fn position(&self) -> Vector {
        self.position
    }
    fn orientation(&self) -> Matrix3 {
        self.orientation
    }
    fn inverse_transform(&self) -> Transform {
        Transform::identity()
    }
}

impl IRenderCamera for TestCamera {
    fn pane(&self) -> ViewPane {
        self.pane
    }
    fn fov_x(&self) -> f32 {
        0.0
    }
    fn fov_y(&self) -> f32 {
        0.0
    }
    fn z_near(&self) -> f32 {
        self.z_near
    }
    fn z_far(&self) -> f32 {
        0.0
    }
    fn aspect(&self) -> f32 {
        0.0
    }
    fn horizontal_projection_constant(&self) -> f32 {
        self.horizontal
    }
    fn vertical_projection_constant(&self) -> f32 {
        self.vertical
    }
    fn object_visibility(&self, _view_position: Vector, _radius: f32) -> Visibility {
        Visibility::Undetermined
    }
    fn point_to_screen(
        &self,
        _screen_x: &mut f32,
        _screen_y: &mut f32,
        _depth: &mut f32,
        _world_vector: Vector,
    ) -> bool {
        false
    }
    fn screen_to_point(&self, _world_vector: &mut Vector, _screen_x: f32, _screen_y: f32) -> f32 {
        0.0
    }
}

fn escape_units(units: &[u16]) -> String {
    let mut out = String::new();
    for &unit in units {
        if (0x20..0x7F).contains(&unit) && unit != b'"' as u16 && unit != b'\\' as u16 {
            out.push(unit as u8 as char);
        } else {
            let _ = write!(out, "\\x{unit:04x}");
        }
    }
    out
}

fn escape(text: &str) -> String {
    escape_units(&text.encode_utf16().collect::<Vec<u16>>())
}

fn optional(text: Option<&str>) -> String {
    match text {
        Some(text) => format!("\"{}\"", escape(text)),
        None => "null".to_string(),
    }
}

fn fnv(text: &str) -> u64 {
    let mut hash: u64 = 0xcbf29ce484222325;
    for byte in text.bytes() {
        hash ^= byte as u64;
        hash = hash.wrapping_mul(0x100000001b3);
    }
    hash
}

fn fnv_bytes(bytes: &[u8]) -> u64 {
    let mut hash: u64 = 0xcbf29ce484222325;
    for &byte in bytes {
        hash ^= byte as u64;
        hash = hash.wrapping_mul(0x100000001b3);
    }
    hash
}

fn hex(bytes: &[u8]) -> String {
    bytes.iter().map(|byte| format!("{byte:02x}")).collect()
}

fn decode_case(text: &str) -> Vec<u16> {
    let units: Vec<u16> = text.encode_utf16().collect();
    let mut out = Vec::new();
    let mut index = 0;
    while index < units.len() {
        if units[index] == b'{' as u16
            && index + 8 <= units.len()
            && units[index + 1] == b'U' as u16
            && units[index + 2] == b'+' as u16
            && units[index + 7] == b'}' as u16
        {
            let digits = String::from_utf16_lossy(&units[index + 3..index + 7]);
            out.push(u16::from_str_radix(&digits, 16).expect("escape"));
            index += 8;
        } else {
            out.push(units[index]);
            index += 1;
        }
    }
    out
}

fn to_bytes(units: &[u16]) -> Vec<u8> {
    units.iter().flat_map(|unit| unit.to_le_bytes()).collect()
}

fn new_list() -> Rc<dyn RenderDisplayList> {
    RenderDisplayListBase::new_rc()
}

fn nodes(list: &Rc<dyn RenderDisplayList>) -> Vec<Rc<RdlEntry>> {
    list.render_display_list_base().nodes.borrow().clone()
}

fn add(list: &Rc<dyn RenderDisplayList>, node: Rc<dyn RdlNode>) {
    list.render_display_list_base()
        .nodes
        .borrow_mut()
        .push(RdlEntry::new(&node));
}

fn probe() -> Rc<TestContext> {
    thread_local! {
        static PROBE: Rc<TestContext> = TestContext::new();
    }
    PROBE.with(Clone::clone)
}

fn stack_operation(node: &Rc<dyn RdlNode>) -> i32 {
    let context = probe();
    let dynamic: Rc<dyn TextRenderContext> = context.clone();
    context.clear_default_attributes();
    context.push_default_attributes();
    context.push_default_attributes();
    node.execute(&dynamic, false);
    let count = context.base.default_attributes_stack.borrow().len();
    context.clear_default_attributes();
    match count {
        3 => 0,
        1 => 1,
        0 => 2,
        _ => 3,
    }
}

fn node_text(node: &Rc<dyn RdlNode>) -> String {
    if let Some(text) = node.to_text_node() {
        return format!("T\"{}\"", escape(&text.text.borrow()));
    }
    if let Some(span) = node.to_text_span_node() {
        return format!(
            "S{}\"{}\"",
            span.get_text_length(),
            escape(&span.get_text().unwrap_or_default())
        );
    }
    if let Some(attributes) = node.to_text_attributes_node() {
        return format!(
            "A{:08x}/{:08x}/{:08x}",
            attributes.attributes.value.get(),
            attributes.mask.get(),
            attributes.default_mask.get()
        );
    }
    if let Some(position) = node.to_position_node() {
        return format!(
            "P{:08x},{:08x},{}{}",
            position.get_position_x().to_bits(),
            position.get_position_y().to_bits(),
            position.is_relative_x() as i32,
            position.is_relative_y() as i32
        );
    }
    if node.to_paragraph_node().is_some() {
        return "R".to_string();
    }
    if let Some(justify) = node.to_justify_node() {
        return format!("J{}", justify.get_justify() as i32);
    }
    if let Some(style) = node.to_style_node() {
        return format!("Y{:04x}", style.get_style_id().0);
    }
    if let Some(reference) = node.to_rdl_reference_node() {
        return format!("F[{}]", tree(&reference.get_list()));
    }
    let any: Rc<dyn Any> = node.clone();
    if any.is::<AttributeStackNode>() {
        return format!("K{}", stack_operation(node));
    }
    if any.is::<ClipNode>() {
        let context = probe();
        let dynamic: Rc<dyn TextRenderContext> = context.clone();
        node.execute(&dynamic, false);
        let clip = context.clip.get();
        return format!("C{},{},{},{}", clip.left, clip.top, clip.right, clip.bottom);
    }
    if any.is::<ImageNode>() {
        let context = probe();
        let dynamic: Rc<dyn TextRenderContext> = context.clone();
        let mut elements = 0;
        node.get_element_size(&mut elements);
        let size = VisualSize::new();
        node.get_visual_size(&dynamic, &size);
        return format!("I{}/{}x{}", elements, size.width.get(), size.height.get());
    }
    "?".to_string()
}

fn tree(list: &Rc<dyn RenderDisplayList>) -> String {
    nodes(list)
        .iter()
        .map(|entry| node_text(&entry.required_node()))
        .collect::<Vec<String>>()
        .join(" ")
}

fn read_rdlx(units: &[u16], size: u32) -> (bool, Rc<dyn RenderDisplayList>) {
    let list = new_list();
    let bytes = to_bytes(units);
    let ok = RdlxReader::new().read_buffer(&list, &bytes, size);
    (ok, list)
}

fn write_binary(list: &Rc<dyn RenderDisplayList>, size: u32) -> (bool, u32, Vec<u8>) {
    let mut buffer = vec![0u8; size as usize];
    let mut written = 0;
    let ok = BinaryRdlWriter::new().write_buffer(list, &mut buffer, size, &mut written);
    (ok, written, buffer)
}

fn read_binary(bytes: &[u8], size: u32) -> (bool, Rc<dyn RenderDisplayList>) {
    let list = new_list();
    let ok = BinaryRdlReader::new().read_buffer(&list, bytes, size);
    (ok, list)
}

fn extract(bytes: &[u8], size: u32, max_length: u32) -> String {
    let mut text = "unchanged".to_string();
    BinaryRdlReader::new().extract_text_from_buffer(&mut text, max_length, bytes, size);
    escape(&text)
}

fn strip_bom(text: &str) -> Vec<u16> {
    let units: Vec<u16> = text.encode_utf16().collect();
    if units.first() == Some(&0xFEFF) {
        units[1..].to_vec()
    } else {
        units
    }
}

fn infocards() -> Vec<(u32, String)> {
    let mut cards = Vec::new();
    for module in 0..MODULE_COUNT {
        for id in 0..=u16::MAX as u32 {
            let ids = module << 16 | id;
            if let Some(text) = TextLibrary::try_find_infocard(ids) {
                cards.push((ids, text));
            }
        }
    }
    cards
}

pub fn dump_before_load(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT infocards");
    let mut previous: Option<Rc<dyn RenderDisplayList>> = None;
    let mut failures = 0;
    for (ids, text) in infocards() {
        let units = strip_bom(&text);
        let (ok, list) = read_rdlx(&units, units.len() as u32 * 2);
        if !ok {
            failures += 1;
        }
        let dumped = tree(&list);
        let _ = writeln!(
            out,
            "H {ids} ok={} n={} {}",
            ok as i32,
            nodes(&list).len(),
            dumped
        );
        let (written_ok, written, buffer) = write_binary(&list, 65536);
        let (read_ok, read) = read_binary(&buffer[..written as usize], written);
        let reread = tree(&read);
        let (rewritten_ok, rewritten, rebuffer) = write_binary(&read, 65536);
        let _ = writeln!(
            out,
            "  bin ok={} w={} h={:016x} back={} n={} same={} again={}/{} {}",
            written_ok as i32,
            written,
            fnv_bytes(&buffer[..written as usize]),
            read_ok as i32,
            nodes(&read).len(),
            (reread == dumped) as i32,
            rewritten_ok as i32,
            (rebuffer[..rewritten as usize] == buffer[..written as usize]) as i32,
            reread
        );
        let _ = writeln!(
            out,
            "  text64=\"{}\" text1=\"{}\"",
            extract(&buffer, written, 64),
            extract(&buffer, written, 1)
        );
        if let Some(previous) = &previous {
            let _ = writeln!(
                out,
                "  cmp={} icmp={}",
                RichTextLayout::compare_text(previous, &list, true),
                RichTextLayout::compare_text(previous, &list, false)
            );
        }
        previous = Some(list);
    }
    let _ = writeln!(out, "RICH TEXT infocard failures {failures}");
}

const RDLX_CASES: &[&str] = &[
    "",
    "<RDL/>",
    "<RDL></RDL>",
    "<?xml version=\"1.0\" encoding=\"UTF-16\"?><RDL><PUSH/><TEXT>a</TEXT><PARA/><POP/></RDL>",
    "<?xml version='1.0'?><RDL><TEXT>single quotes</TEXT></RDL>",
    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><RDL><TEXT>sa</TEXT></RDL>",
    "<?xml version=\"1.0\" standalone=\"no\"?><RDL/>",
    "<?xml version=\"1.1\"?><RDL/>",
    "<?xml encoding=\"UTF-16\"?><RDL/>",
    "<?xml version=\"1.0\" standalone=\"maybe\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"9bad\"?><RDL/>",
    "<?xml version=\"1.0\"  ?><RDL/>",
    "<?xml  version = \"1.0\" ?><RDL/>",
    "<?xml version=\"1.0\"?><?xml version=\"1.0\"?><RDL/>",
    " <?xml version=\"1.0\"?><RDL/>",
    "<?XML version=\"1.0\"?><RDL/>",
    "<?xml-stylesheet href=\"a\"?><RDL><TEXT>pi</TEXT></RDL>",
    "<RDL><?target data?><TEXT>a<?pi?>b</TEXT></RDL>",
    "<RDL><?a:b data?></RDL>",
    "<RDL><TEXT>a</TEXT><?xml version=\"1.0\"?></RDL>",
    "<RDL><TEXT>a &amp; b &lt;c&gt; &quot;d&quot; &apos;e&apos;</TEXT></RDL>",
    "<RDL><TEXT>&#65;&#x42;&#x43;&#0067;&#x00000044;</TEXT></RDL>",
    "<RDL><TEXT>&#x1F600; &#128512;</TEXT></RDL>",
    "<RDL><TEXT>&#X41;</TEXT></RDL>",
    "<RDL><TEXT>&#0;</TEXT></RDL>",
    "<RDL><TEXT>&#xD800;</TEXT></RDL>",
    "<RDL><TEXT>&#x110000;</TEXT></RDL>",
    "<RDL><TEXT>&#99999999999;</TEXT></RDL>",
    "<RDL><TEXT>&#;</TEXT></RDL>",
    "<RDL><TEXT>&#x;</TEXT></RDL>",
    "<RDL><TEXT>&#12a;</TEXT></RDL>",
    "<RDL><TEXT>&#9;&#10;&#13;</TEXT></RDL>",
    "<RDL><TEXT>before</TEXT><TEXT>a &nbsp; b</TEXT></RDL>",
    "<RDL><TEXT>before</TEXT><TEXT>a & b</TEXT></RDL>",
    "<RDL><TEXT>before</TEXT><TEXT>a &amp b</TEXT></RDL>",
    "<RDL><TEXT>before</TEXT><TEXT>a ]]> b</TEXT></RDL>",
    "<RDL><TEXT>a ]] > b ] ]></TEXT></RDL>",
    "<RDL><TEXT>a > b</TEXT></RDL>",
    "<RDL><TEXT><![CDATA[<cdata> & ]]]]><![CDATA[>]]></TEXT></RDL>",
    "<RDL><TEXT>x<![CDATA[]]>y</TEXT></RDL>",
    "<![CDATA[x]]><RDL/>",
    "<RDL/><![CDATA[x]]>",
    "<RDL><TEXT>a<!-- comment -->b</TEXT></RDL>",
    "<RDL><TEXT>a<!---->b</TEXT></RDL>",
    "<RDL><TEXT>a<!-- x -- y -->b</TEXT></RDL>",
    "<RDL><TEXT>a<!-- x --->b</TEXT></RDL>",
    "<!-- before --><RDL/><!-- after -->",
    "<RDL><TEXT>line1\r\nline2\rline3\nline4\r\r\n</TEXT></RDL>",
    "<RDL><TEXT>tab\there</TEXT></RDL>",
    "<RDL>\r\n  <TEXT>  spaced  </TEXT>\r\n  <TEXT>\t</TEXT>\n</RDL>\r\n",
    "<RDL><TEXT>one<TEXT>nested</TEXT>after</TEXT>tail<TEXT>two</TEXT></RDL>",
    "<RDL><TEXT>a<PARA/>b</TEXT></RDL>",
    "<RDL><TEXT/><TEXT></TEXT><TEXT>x</TEXT></RDL>",
    "<RDL>outside<TEXT>in</TEXT>outside</RDL>",
    "<TEXT>root text</TEXT>",
    "<RDL><text>lower</text><Text>mixed</Text></RDL>",
    "<RDL><UNKNOWN attr=\"1\"><TEXT>inside unknown</TEXT></UNKNOWN></RDL>",
    "<RDL><TRA data=\"1\" mask=\"1\" def=\"1\"/><TRA data=\"0x12345678\" mask=\"0xFFFFFFFF\" def=\"0x0\"/></RDL>",
    "<RDL><TRA color=\"red\"/><TRA color=\"gray\"/><TRA color=\"blue\"/><TRA color=\"green\"/><TRA color=\"aqua\"/><TRA color=\"fuchsia\"/><TRA color=\"yellow\"/><TRA color=\"white\"/></RDL>",
    "<RDL><TRA color=\"Red\"/><TRA color=\"purple\"/><TRA color=\"\"/><TRA color=\"default\"/></RDL>",
    "<RDL><TRA color=\"#FF8000\"/><TRA color=\"#ff8000\"/><TRA color=\"#12345\"/><TRA color=\"#1234567\"/><TRA color=\"#GGHHII\"/><TRA color=\"#\"/></RDL>",
    "<RDL><TRA color=\"16777216\"/><TRA color=\"0\"/><TRA color=\"1\"/><TRA color=\"0x10\"/><TRA color=\"99999999999\"/></RDL>",
    "<RDL><TRA font=\"1\"/><TRA font=\"2\"/><TRA font=\"0\"/><TRA font=\"33\"/><TRA font=\"default\"/><TRA font=\"x\"/></RDL>",
    "<RDL><TRA bold=\"true\"/><TRA bold=\"false\"/><TRA bold=\"default\"/><TRA bold=\"TRUE\"/><TRA bold=\"1\"/></RDL>",
    "<RDL><TRA italic=\"true\" underline=\"true\"/><TRA italic=\"default\" underline=\"false\"/><TRA underline=\"default\"/></RDL>",
    "<RDL><TRA bold=\"true\" color=\"red\" font=\"3\" italic=\"false\" underline=\"default\" mask=\"7\" def=\"2\"/></RDL>",
    "<RDL><TRA mask=\"0xFF\" color=\"red\"/><TRA color=\"#000000\" mask=\"0\"/><TRA data=\"0xFFFFFFFF\" bold=\"false\"/></RDL>",
    "<RDL><TRA unknown=\"5\"/><TRA/></RDL>",
    "<RDL><TRA data=\"-1\" mask=\"-1\"/><TRA data=\" 12\" mask=\"+5\"/><TRA data=\"0X10\" mask=\"0x\"/><TRA data=\"0xZZ\"/></RDL>",
    "<RDL><POS h=\"10\" v=\"20\"/><POS h=\"-5\" v=\"0\" relH=\"true\" relV=\"false\"/><POS relH=\"true\" relV=\"true\"/></RDL>",
    "<RDL><POS h=\"99999999999\" v=\"-99999999999\"/><POS h=\"abc\" v=\"1.5\"/><POS relH=\"yes\"/></RDL>",
    "<RDL><STYLE id=\"0x76EC\"/><STYLE id=\"30444\"/><STYLE id=\"0x123456\"/><STYLE/><STYLE id=\"x\"/></RDL>",
    "<RDL><JUST loc=\"r\"/><JUST loc=\"Right\"/><JUST loc=\"c\"/><JUST loc=\"center\"/><JUST loc=\"left\"/><JUST loc=\"\"/><JUST/><JUST loc=\"x\"/></RDL>",
    "<RDL><PUSH/><POP/><PUSH></PUSH><POP>text</POP></RDL>",
    "<RDL><PARA/><PARA></PARA></RDL>",
    "<RDL><TRA color=\"a&amp;b\"/><TRA color=\"&#114;ed\"/></RDL>",
    "<RDL><POS h=\" 7 \" v=\"\t8\n\"/><TRA data=\"&#9;3\" mask=\"\r\n4\"/></RDL>",
    "<RDL><TRA data=\"1\" data=\"2\"/></RDL>",
    "<RDL><TRA data=\"1\"mask=\"2\"/></RDL>",
    "<RDL><TRA data=1/></RDL>",
    "<RDL><TRA data=\"1/></RDL>",
    "<RDL><TRA data=\"a<b\"/></RDL>",
    "<RDL><TRA data=\"a>b\" mask=\"3\"/></RDL>",
    "<RDL><TRA data/></RDL>",
    "<RDL><TRA =\"1\"/></RDL>",
    "<RDL><TRA data = \"5\" mask\t=\t'6' /></RDL>",
    "<RDL><TEXT>a</TEXT><TRA data=\"1\" / ></RDL>",
    "<RDL><TEXT>a</TEXT><1TEXT/></RDL>",
    "<RDL><TEXT>a</TEXT>< TEXT/></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT</RDL>",
    "<RDL><TEXT>a</TEXT><></RDL>",
    "<RDL><TEXT>a</TEXT></ TEXT></RDL>",
    "<RDL><TEXT>a</TEXT ></RDL >",
    "<RDL><TEXT>a</TEXTX></RDL>",
    "<RDL><TEXT>a</TEXT></RDL></RDL>",
    "<RDL><TEXT>a</TEXT></RDL><RDL/>",
    "<RDL><TEXT>a</TEXT></RDL>junk",
    "<RDL><TEXT>a</TEXT></RDL>&amp;",
    "junk<RDL/>",
    "<RDL><TEXT>unclosed",
    "<RDL><TEXT>unclosed</TEXT>",
    "<RDL><TEXT>a</TEXT><!-- unclosed",
    "<RDL><TEXT>a</TEXT><![CDATA[unclosed",
    "<RDL><TEXT>a</TEXT><?pi unclosed",
    "<RDL><TEXT>a</TEXT><!x></RDL>",
    "   \r\n  ",
    "<!-- only a comment -->",
    "<RDL xmlns=\"urn:a\"><TEXT>default ns</TEXT></RDL>",
    "<RDL xmlns:r=\"urn:r\"><r:TEXT>prefixed</r:TEXT><r:PARA/></RDL>",
    "<r:RDL xmlns:r=\"urn:r\"><TEXT r:attr=\"1\">x</TEXT></r:RDL>",
    "<RDL><TEXT>a</TEXT><r:TEXT>undeclared</r:TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TRA r:data=\"1\"/></RDL>",
    "<RDL xmlns:r=\"\"><TEXT>a</TEXT></RDL>",
    "<RDL xmlns=\"\"><TEXT>empty default</TEXT></RDL>",
    "<RDL xmlns:a=\"urn:x\" xmlns:b=\"urn:x\"><TRA a:data=\"1\" b:data=\"2\"/></RDL>",
    "<RDL xmlns:a=\"urn:x\" xmlns:b=\"urn:y\"><TRA a:data=\"1\" b:data=\"2\" data=\"3\" mask=\"7\"/></RDL>",
    "<RDL xml:lang=\"en\" xml:space=\"preserve\"><TEXT xml:space=\"default\">x</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT xml:space=\"other\">x</TEXT></RDL>",
    "<RDL xmlns:xml=\"http://www.w3.org/XML/1998/namespace\"><TEXT>xml ok</TEXT></RDL>",
    "<RDL xmlns:xml=\"urn:wrong\"><TEXT>x</TEXT></RDL>",
    "<RDL xmlns:xmlns=\"urn:x\"><TEXT>x</TEXT></RDL>",
    "<RDL xmlns:p=\"http://www.w3.org/XML/1998/namespace\"><TEXT>x</TEXT></RDL>",
    "<RDL xmlns=\"http://www.w3.org/2000/xmlns/\"><TEXT>x</TEXT></RDL>",
    "<xmlns:RDL><TEXT>x</TEXT></xmlns:RDL>",
    "<RDL><a:b:c/></RDL>",
    "<RDL><:a/></RDL>",
    "<RDL><a:/></RDL>",
    "<RDL xmlns:r=\"urn:r\"><r:TEXT>x</TEXT></RDL>",
    "<RDL><TEXT xmlns:q=\"urn:q\" q:x=\"1\">a</TEXT><TEXT q:x=\"1\">b</TEXT></RDL>",
    "<RDL xmlns:a=\"urn:a\" xmlns:a=\"urn:b\"/>",
    "<!DOCTYPE RDL><RDL><TEXT>doctype</TEXT></RDL>",
    "<?xml version=\"1.0\"?><!DOCTYPE RDL SYSTEM \"rdl.dtd\"><RDL><TEXT>system</TEXT></RDL>",
    "<!DOCTYPE RDL PUBLIC \"-//X//Y\" \"rdl.dtd\"><RDL><TEXT>public</TEXT></RDL>",
    "<!DOCTYPE RDL []><RDL><TEXT>empty subset</TEXT></RDL>",
    "<!doctype RDL><RDL/>",
    "<!DOCTYPE RDL><!DOCTYPE RDL><RDL/>",
    "<RDL/><!DOCTYPE RDL>",
    "<RDL><TEXT>a</TEXT><!DOCTYPE RDL></RDL>",
    "<RDL><TEXT>nul{U+0000}char</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>control{U+0001}char</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>bad{U+FFFE}char</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>lone{U+D800}high</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>lone{U+DC00}low</TEXT></RDL>",
    "<RDL><TEXT>pair{U+D83D}{U+DE00}ok</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><!-- {U+0001} --></RDL>",
    "<RDL><TEXT>a</TEXT><TRA data=\"{U+0001}\"/></RDL>",
    "{U+FEFF}<RDL><TEXT>bom</TEXT></RDL>",
    "<RDL><TEXT>accents \u{e9}\u{e8}\u{a0}nbsp \u{2019}quote \u{2014}dash</TEXT></RDL>",
    "<RDL><TEXT>\u{e9}</TEXT><\u{e9}l\u{e9}ment/><TEXT>after</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT\u{b7}x/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT>\u{a0}<TEXT>b</TEXT></RDL>",
    "<RDL\n><TEXT\t>tabbed tag</TEXT\n></RDL\r\n>",
    "<RDL><TEXT>a</TEXT></RDL>\n\n",
    "\n<RDL><TEXT>leading newline</TEXT></RDL>",
    "<?xml version=\"1.0\" encoding=\"\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a b\"?><RDL/>",
    "<?xml version=\"1.0\"encoding=\"UTF-8\"?><RDL/>",
    "<?xml version=\"1.0\" foo=\"bar\"?><RDL/>",
    "<?xml version=\"1.0\" standalone=\"yes\" encoding=\"UTF-8\"?><RDL/>",
    "<?xml version=\"1.0'?><RDL/>",
    "<?xml version=\"1.0 \"?><RDL/>",
    "<?xml version=\"1.\"?><RDL/>",
    "<?xml version=\"2.0\"?><RDL/>",
    "<?xml version=\"1.0\" version=\"1.0\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"UTF-8\" encoding=\"UTF-8\"?><RDL/>",
    "<?xml?><RDL/>",
    "<?xml ?><RDL/>",
    "<?xml version=\"1.0\" standalone=\"Yes\"?><RDL/>",
    "<RDL><?xml-foo?><TEXT>a</TEXT><?XmL?><TEXT>b</TEXT></RDL>",
    "<?pi?><RDL><TEXT>a</TEXT></RDL><?pi after?>",
    "<RDL><?pi  spaced data ?><TEXT>a</TEXT></RDL>",
    "<RDL><??><TEXT>a</TEXT></RDL>",
    "<RDL><TRA data=\"&#60;\" mask=\"&#x0D;5\"/><TRA a=\"1\" A=\"2\" mask=\"9\"/></RDL>",
    "<RDL><TEXT>&lt;!-- not a comment --&gt;</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a{U+D800}{U+DC00}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><{U+D800}{U+DC00}a/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a<!--->b</TEXT></RDL>",
    "<RDL><TEXT>a<!-- a- -->b</TEXT></RDL>",
    "<RDL><TEXT>a<!-- x --!>b--></TEXT></RDL>",
    "<RDL><TEXT><![CDATA[a]]b]] ]]]></TEXT></RDL>",
    "<RDL><TEXT><![cdata[x]]></TEXT></RDL>",
    "<RDL><TEXT>a</TEXT></RDL><!-- trailing --><?pi?> \n",
    "<xml:RDL><TEXT>xml prefix</TEXT></xml:RDL>",
    "<RDL xmlns:x=\"urn:x\"><x:TEXT x:mask=\"1\">x</x:TEXT></RDL>",
    "<RDL><TEXT xmlns=\"urn:a\" xmlns:b=\"urn:b\">ns</TEXT><TEXT xmlns=\"\">reset</TEXT></RDL>",
    "<RDL xmlns:a=\"urn:x\"><TRA a:data=\"1\" xmlns:b=\"urn:x\" b:data=\"2\"/></RDL>",
    "<RDL><TRA xmlns:a=\"urn:x\" a:data=\"1\" a:data=\"2\"/></RDL>",
    "<RDL><TRA xml:data=\"1\" data=\"2\"/></RDL>",
    "<RDL xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xmlns:p=\"urn:p\"/>",
    "<RDL><TEXT>a</TEXT><TEXT xmlns:p=\"http://www.w3.org/2000/xmlns/\">x</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT xmlns=\"http://www.w3.org/XML/1998/namespace\">x</TEXT></RDL>",
    "<!DOCTYPE RDL SYSTEM 'a.dtd' ><RDL/>",
    "<!DOCTYPE RDL SYSTEM><RDL/>",
    "<!DOCTYPE RDL PUBLIC \"x\"><RDL/>",
    "<!DOCTYPE RDL  [ ] ><RDL><TEXT>spaced subset</TEXT></RDL>",
    "<!DOCTYPE RDL[]><RDL/>",
    "<!DOCTYPE><RDL/>",
    "<!DOCTYPE 1RDL><RDL/>",
    "<!DOCTYPE RDL x><RDL/>",
    "<!DOCTYPE OTHER><RDL><TEXT>other name</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>{U+FFFF}</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><TEXT>{U+000B}</TEXT></RDL>",
    "<RDL><TEXT>{U+0085}{U+2028}{U+FFFD}</TEXT></RDL>",
    "<RDL><TEXT>a&#x85;&#x2028;&#xFFFE;</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT>{U+0000}</RDL>",
    "<RDL><TEXT>a</TEXT></RDL>{U+0000}",
    "<RDL><TEXT>trailing nul</TEXT></RDL>{U+0000}{U+0000}",
    "<RDL attr=\"1\"/>",
    "<RDL/>\n\n<!---->",
    "<RDL><TEXT>a</TEXT><TEXT>b</TEXT >",
    "<RDL><TEXT>&amp;amp;</TEXT><TEXT>&#38;#65;</TEXT></RDL>",
    "<RDL><TEXT>&#x26;lt;</TEXT></RDL>",
    "<?xml version=\"1.0x\"?><RDL/>",
    "<?xml version=\"1.00\"?><RDL/>",
    "<?xml version=\" 1.0\"?><RDL/>",
    "<?xml version=\"1.0\t\"?><RDL/>",
    "<?xml version=\"1.0  \"?><RDL/>",
    "<?xml version=\"1.0.0\"?><RDL/>",
    "<?xml version=\"1.9\"?><RDL/>",
    "<?xml version=\"\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"UTF-8 \"?><RDL/>",
    "<?xml version=\"1.0\" standalone=\"yes \"?><RDL/>",
    "<?xml version=\"1.0\" standalone=\" yes\"?><RDL/>",
    "<RDL><TEXT>a</TEXT><\u{2070}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{ff10}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a\u{2070}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{e2f}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{3005}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{4e00}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{37f}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a\u{300}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{300}a/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{200c}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a\u{203f}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{fdd0}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{f900}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{2c00}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{1fff}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{d7}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{2ff}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a\u{b7}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{1f00}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{2180}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{3021}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{ac00}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{d7a4}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><\u{e000}/><TEXT>b</TEXT></RDL>",
    "<RDL><TEXT>a</TEXT><a\u{e000}/><TEXT>b</TEXT></RDL>",
    "<?xml version=\"1.0\" encoding=\"a&amp;b\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a&b\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a<b\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a\nb\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a>b\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"a?b\"?><RDL/>",
    "<?xml version=\"1.0\" encoding=\"\u{e9}\"?><RDL/>",
    "<?xml version=\"1.0\" encoding='a\"b'?><RDL/>",
    "<?xml version=\"1.0\"\n?><RDL/>",
    "<?xml\tversion=\"1.0\"?><RDL/>",
    "<?xml version=\"1.0\" ?>\n<RDL/>",
];

fn dump_rdlx_cases(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT rdlx cases");
    for (index, case) in RDLX_CASES.iter().enumerate() {
        let units = decode_case(case);
        let (ok, list) = read_rdlx(&units, units.len() as u32 * 2);
        let _ = writeln!(
            out,
            "X {index} \"{}\" ok={} n={} {}",
            escape_units(&units),
            ok as i32,
            nodes(&list).len(),
            tree(&list)
        );
    }
    let sample = decode_case("<RDL><TEXT>truncated text</TEXT></RDL>");
    for size in [0u32, 1, 2, 3, 20, 21, 40, 41, 60, 61, 74, 75, 76, 77] {
        let (ok, list) = read_rdlx(&sample, size);
        let _ = writeln!(
            out,
            "Z size={size} ok={} n={} {}",
            ok as i32,
            nodes(&list).len(),
            tree(&list)
        );
    }
}

fn chunk(kind: u32, length: u32, payload: &[u8]) -> Vec<u8> {
    let mut bytes = Vec::new();
    bytes.extend_from_slice(&kind.to_le_bytes());
    bytes.extend_from_slice(&length.to_le_bytes());
    bytes.extend_from_slice(payload);
    bytes
}

fn text_payload(text: &str, terminator: bool) -> Vec<u8> {
    let mut units: Vec<u16> = text.encode_utf16().collect();
    if terminator {
        units.push(0);
    }
    to_bytes(&units)
}

fn position_payload(flags: u8, y: f32, x: f32) -> Vec<u8> {
    let mut bytes = vec![flags];
    bytes.extend_from_slice(&y.to_le_bytes());
    bytes.extend_from_slice(&x.to_le_bytes());
    bytes
}

fn binary_cases() -> Vec<(String, Vec<u8>)> {
    let mut cases: Vec<(String, Vec<u8>)> = Vec::new();
    let attributes = [0x12345678u32.to_le_bytes(), 0xFFu32.to_le_bytes()].concat();
    let text = text_payload("Hello", true);
    cases.push(("empty".to_string(), Vec::new()));
    cases.push(("attributes".to_string(), chunk(1, 8, &attributes)));
    cases.push((
        "attributes short".to_string(),
        [
            chunk(1, 4, &attributes[..4]),
            chunk(5, 0, &[]),
            chunk(5, 1, &[0]),
        ]
        .concat(),
    ));
    cases.push((
        "attributes long".to_string(),
        chunk(1, 12, &[attributes.clone(), vec![1, 2, 3, 4]].concat()),
    ));
    cases.push(("text".to_string(), chunk(2, text.len() as u32, &text)));
    cases.push(("text no terminator".to_string(), chunk(2, 10, &text[..10])));
    cases.push(("text odd".to_string(), chunk(2, 11, &text[..11])));
    cases.push((
        "text inner nul".to_string(),
        chunk(2, 12, &text_payload("ab\u{0}cd\u{0}", false)),
    ));
    cases.push(("text empty".to_string(), chunk(2, 2, &[0, 0])));
    cases.push(("text one byte".to_string(), chunk(2, 1, &[65])));
    cases.push((
        "skipped".to_string(),
        [chunk(3, 4, &[1, 2, 3, 4]), chunk(5, 0, &[])].concat(),
    ));
    cases.push((
        "position".to_string(),
        [
            chunk(4, 9, &position_payload(0, 1.5, -2.25)),
            chunk(4, 9, &position_payload(3, 100.0, 7.0)),
            chunk(4, 9, &position_payload(0xFE, 0.0, 0.0)),
        ]
        .concat(),
    ));
    cases.push((
        "position short".to_string(),
        [
            chunk(4, 8, &position_payload(1, 1.0, 2.0)[..8]),
            chunk(5, 0, &[]),
        ]
        .concat(),
    ));
    cases.push((
        "paragraph".to_string(),
        [chunk(5, 0, &[]), chunk(5, 3, &[9, 9, 9])].concat(),
    ));
    cases.push((
        "style".to_string(),
        [
            chunk(6, 2, &0x76ECu16.to_le_bytes()),
            chunk(6, 4, &[0x0A, 0x3D, 1, 2]),
            chunk(6, 1, &[1]),
        ]
        .concat(),
    ));
    cases.push((
        "unknown".to_string(),
        [chunk(7, 2, &[1, 2]), chunk(0, 1, &[1]), chunk(5, 0, &[])].concat(),
    ));
    cases.push((
        "zero length unknown".to_string(),
        [chunk(99, 0, &[]), chunk(5, 0, &[])].concat(),
    ));
    cases.push((
        "overlong".to_string(),
        [chunk(5, 0, &[]), chunk(2, 100, &text)].concat(),
    ));
    cases.push(("header only".to_string(), chunk(2, 0, &[])[..8].to_vec()));
    cases.push((
        "partial header".to_string(),
        [chunk(5, 0, &[]), vec![2, 0, 0]].concat(),
    ));
    cases.push((
        "mixed".to_string(),
        [
            chunk(1, 8, &attributes),
            chunk(4, 9, &position_payload(1, 4.0, 8.0)),
            chunk(2, text.len() as u32, &text),
            chunk(5, 0, &[]),
            chunk(6, 2, &0x5724u16.to_le_bytes()),
            chunk(2, 6, &text_payload("ab", true)),
        ]
        .concat(),
    ));
    cases
}

fn dump_binary_cases(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT binary cases");
    for (name, bytes) in binary_cases() {
        let (ok, list) = read_binary(&bytes, bytes.len() as u32);
        let _ = writeln!(
            out,
            "B {name} ok={} n={} {}",
            ok as i32,
            nodes(&list).len(),
            tree(&list)
        );
        let _ = writeln!(
            out,
            "  extract1=\"{}\" extract4=\"{}\" extract100=\"{}\" extract0=\"{}\"",
            extract(&bytes, bytes.len() as u32, 1),
            extract(&bytes, bytes.len() as u32, 4),
            extract(&bytes, bytes.len() as u32, 100),
            extract(&bytes, bytes.len() as u32, 0)
        );
        let (written_ok, written, buffer) = write_binary(&list, 4096);
        let _ = writeln!(
            out,
            "  write ok={} w={} {}",
            written_ok as i32,
            written,
            hex(&buffer[..written as usize])
        );
    }

    let list = new_list();
    let attributes =
        TextRenderAttributes::new_bool_bool_bool_u8_u32(true, false, true, 5, 0x123456);
    add(
        &list,
        TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
            &attributes,
            0xF0F0F0F0,
            0x0F,
        ),
    );
    let position = PositionNode::new();
    position.set_position(3.5, -1.0);
    position.set_relative_x(true);
    add(&list, position);
    add(
        &list,
        TextNode::new_new_text_length("text \u{e9}\u{2014}", -1),
    );
    add(&list, TextSpanNode::new("span text", 4));
    add(&list, TextSpanNode::new("full span", -1));
    add(&list, ParagraphNode::new());
    add(&list, StyleNode::new_new_style_id(TextStyle::Highlight));
    add(&list, JustifyNode::new(TextJustify::Center));
    add(
        &list,
        AttributeStackNode::new_operation(AttributeStackNode::PUSH_DEFAULTS),
    );
    add(&list, AttributeStackNode::new());
    add(
        &list,
        ClipNode::new_clip(Rect {
            left: 1,
            top: 2,
            right: 30,
            bottom: 40,
        }),
    );
    let inner = new_list();
    add(&inner, TextNode::new_new_text_length("inner", -1));
    add(&inner, ParagraphNode::new());
    add(&list, RdlReferenceNode::new(inner.clone()));
    add(&list, TextNode::new_new_text_length("end", -1));
    let _ = writeln!(out, "W tree {}", tree(&list));
    let (_, full, _) = write_binary(&list, 4096);
    for size in 0..=full + 1 {
        let (ok, written, buffer) = write_binary(&list, size);
        let _ = writeln!(
            out,
            "W size={size} ok={} w={} {}",
            ok as i32,
            written,
            hex(&buffer[..written.min(size) as usize])
        );
    }
    let (_, written, buffer) = write_binary(&list, 4096);
    let (ok, read) = read_binary(&buffer, written);
    let _ = writeln!(out, "W back ok={} {}", ok as i32, tree(&read));
    for max_length in [0u32, 1, 2, 5, 9, 12, 30, 200] {
        let _ = writeln!(
            out,
            "W extract{max_length}=\"{}\"",
            extract(&buffer, written, max_length)
        );
    }
    let copy = new_list();
    copy.copy_from(&list);
    let _ = writeln!(out, "W copy {}", tree(&copy));
    let _ = writeln!(
        out,
        "W elements={} copy={}",
        list.get_element_count(),
        copy.get_element_count()
    );
}

fn marker(system: u32, ids: u32, x: f32, y: f32, z: f32) -> Rc<FormattedTextNavigationMarker> {
    let marker = FormattedTextNavigationMarker::new();
    marker.system.set(SystemId::new(system));
    marker.ids_name.set(StringId(ids));
    marker.position.set(Vector::new(x, y, z));
    marker
}

fn formatted_dump(text: &Rc<FormattedText>) -> String {
    let mut parts = vec![format!(
        "id={} counts={},{},{},{},{},{},{},{},{},{},{},{}",
        text.string_id.get().0,
        text.navigation_markers.get(),
        text.systems.get(),
        text.bases.get(),
        text.strings.get(),
        text.goods.get(),
        text.ints.get(),
        text.reputation_instances.get(),
        text.reputation_groups.get(),
        text.zones.get(),
        text.formatted_texts.get(),
        text.installations.get(),
        text.loots.get()
    )];
    let mut argument = text.arguments.borrow().clone();
    while let Some(current) = argument {
        let kind = current.r#type.get();
        let detail = if kind == FormattedArgumentType::Text {
            format!("({})", formatted_dump(&current.required_text()))
        } else if kind == FormattedArgumentType::NavigationMarker {
            let marker = current.required_marker();
            let position = marker.position.get();
            format!(
                "<{},{},{:08x},{:08x},{:08x}>",
                marker.system.get().value,
                marker.ids_name.get().0,
                position.x.to_bits(),
                position.y.to_bits(),
                position.z.to_bits()
            )
        } else {
            format!("{}", current.number.get())
        };
        parts.push(format!(
            "{}{}:{}",
            kind.0 as u8 as char,
            current.index.get(),
            detail
        ));
        argument = current.next.borrow().clone();
    }
    parts.join(" ")
}

fn flatten(text: &Rc<FormattedText>, size: u32) -> (i32, Vec<u8>) {
    let mut buffer = vec![0u8; size as usize + 64];
    let written = text.flatten(&mut buffer, size);
    buffer.truncate(written.max(0) as usize);
    (written, buffer)
}

fn string_of(id: StringId) -> String {
    match TextLibrary::try_find_string(id.0) {
        Some(text) => format!("\"{}\"", escape(&text)),
        None => "none".to_string(),
    }
}

fn dump_formatted_text(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT formatted text");
    let ids = [
        FormattedStringIds::IDS_FACTION_FIRST,
        FormattedStringIds::IDS_FACTION_VARIANTS,
        FormattedStringIds::IDS_ZONE_FIRST,
        FormattedStringIds::IDS_ZONE_VARIANTS,
        FormattedStringIds::IDS_SECTOR_VARIANTS,
        FormattedStringIds::IDS_MISSION_TITLE,
        FormattedStringIds::IDS_SECTOR,
        FormattedStringIds::IDS_GRID_LETTERS,
        FormattedStringIds::IDS_DIGITS,
        FormattedStringIds::IDS_INSTALLATIONS,
        FormattedStringIds::IDS_LOOT,
        FormattedStringIds::IDS_SPACE,
        FormattedStringIds::IDS_NONE,
        FormattedStringIds::IDS_NUMBER_PREFIX,
    ];
    for id in ids {
        let _ = writeln!(out, "I {} {}", id.0, string_of(id));
    }
    let _ = writeln!(
        out,
        "I counts {} {} {} {}",
        FormattedStringIds::FACTION_COUNT,
        FormattedStringIds::ZONE_COUNT,
        FormattedStringIds::MAP_GRID_CELLS,
        FormattedStringIds::DESCRIPTION_COUNT
    );

    let nested = FormattedText::new();
    nested.begin_mad_lib(FormattedStringIds::IDS_SECTOR);
    nested.append_int(7);
    nested.append_string(FormattedStringIds::IDS_GRID_LETTERS);

    let text = FormattedText::new();
    text.begin_mad_lib(FormattedStringIds::IDS_MISSION_TITLE);
    text.append_system(SystemId::new(0x1234));
    text.append_base(BaseId::new(0x8000_0001));
    text.append_string(FormattedStringIds::IDS_NONE);
    text.append_good(GoodId::new(42));
    text.append_int(0xFFFF_FFFF);
    text.append_int(5);
    text.append_reputation_instance(-3);
    text.append_reputation_group(ReputationGroupId::new(77));
    text.append_zone_id(9);
    text.append_formatted_text(&nested);
    text.append_installation(FormattedStringIds::IDS_INSTALLATIONS.0 as i32);
    text.append_loot(-1);
    text.append_navigation_marker(&marker(3, FormattedStringIds::IDS_SPACE.0, 1.5, -2.0, 1e30));
    text.append(None);
    let _ = writeln!(out, "F text {}", formatted_dump(&text));
    let size = text.get_flattened_size();
    let (written, bytes) = flatten(&text, size);
    let _ = writeln!(out, "F size={size} written={written} {}", hex(&bytes));
    let (small, _) = flatten(&text, size - 1);
    let _ = writeln!(out, "F small={small}");
    for length in 0..=bytes.len() as u32 {
        let _ = writeln!(
            out,
            "F prefix {length} {}",
            FormattedText::flattened_size(&bytes, length, 0)
        );
    }
    let back = FormattedText::new();
    let read = back.unflatten(&bytes, bytes.len() as u32);
    let _ = writeln!(
        out,
        "F back read={read} equal={} {}",
        back.equal(&text) as i32,
        formatted_dump(&back)
    );
    let read = back.unflatten(&bytes, 0);
    let _ = writeln!(
        out,
        "F back0 read={read} equal={}",
        back.equal(&text) as i32
    );
    let truncated = FormattedText::new();
    let read = truncated.unflatten(&bytes[..20], 20);
    let _ = writeln!(
        out,
        "F truncated read={read} {}",
        formatted_dump(&truncated)
    );
    let empty = FormattedText::new();
    let read = empty.unflatten(&[], 0);
    let _ = writeln!(out, "F empty read={read} {}", formatted_dump(&empty));

    let copy = FormattedText::duplicate(&text);
    let _ = writeln!(
        out,
        "F clone equal={} {}",
        copy.equal(&text) as i32,
        formatted_dump(&copy)
    );
    copy.append_int(1);
    let _ = writeln!(
        out,
        "F changed equal={} reverse={}",
        copy.equal(&text) as i32,
        text.equal(&copy) as i32
    );
    let other = FormattedText::new();
    other.copy_from(&text);
    let _ = writeln!(out, "F copy_from equal={}", other.equal(&text) as i32);
    let different = FormattedText::duplicate(&text);
    different
        .find_argument(0, FormattedArgumentType::NavigationMarker)
        .expect("marker")
        .required_marker()
        .position
        .set(Vector::new(1.55, -2.0, 1e30));
    let _ = writeln!(out, "F near marker equal={}", different.equal(&text) as i32);
    different
        .find_argument(0, FormattedArgumentType::NavigationMarker)
        .expect("marker")
        .required_marker()
        .position
        .set(Vector::new(1.7, -2.0, 1e30));
    let _ = writeln!(out, "F far marker equal={}", different.equal(&text) as i32);
    for (index, kind) in [
        (0u8, FormattedArgumentType::Int),
        (1, FormattedArgumentType::Int),
        (2, FormattedArgumentType::Int),
        (0, FormattedArgumentType::Text),
        (0, FormattedArgumentType::Zone),
        (0, FormattedArgumentType::NavigationMarkerName),
    ] {
        let found = text.find_argument(index, kind);
        let _ = writeln!(
            out,
            "F find {}{} {}",
            kind.0 as u8 as char,
            index,
            found.map_or("none".to_string(), |argument| format!(
                "{}",
                argument.number.get()
            ))
        );
    }
    let argument = text
        .find_argument(0, FormattedArgumentType::String)
        .expect("string");
    let _ = writeln!(
        out,
        "F string_id {} flattened={}",
        argument.string_id().0,
        argument.get_flattened_size()
    );
    argument.set_string_id(FormattedStringIds::IDS_DIGITS);
    let _ = writeln!(
        out,
        "F set_string_id {} {}",
        argument.number.get(),
        string_of(argument.string_id())
    );

    let deep = FormattedText::new();
    deep.begin_mad_lib(StringId(1));
    for level in 0..10 {
        let outer = FormattedText::new();
        outer.begin_mad_lib(StringId(100 + level));
        outer.append_formatted_text(&deep);
        deep.copy_from(&outer);
        let size = deep.get_flattened_size();
        let (written, bytes) = flatten(&deep, size);
        let checked = FormattedText::flattened_size(&bytes, bytes.len() as u32, 0);
        let back = FormattedText::new();
        let read = back.unflatten(&bytes, bytes.len() as u32);
        let _ = writeln!(
            out,
            "F deep {level} size={size} written={written} checked={checked} read={read} equal={} {}",
            back.equal(&deep) as i32,
            hex(&bytes)
        );
    }

    let mut corrupt = bytes.clone();
    corrupt[4] = 200;
    let back = FormattedText::new();
    let read = back.unflatten(&corrupt, corrupt.len() as u32);
    let _ = writeln!(out, "F corrupt count read={read} {}", formatted_dump(&back));
    text.clear();
    let _ = writeln!(
        out,
        "F cleared {} size={}",
        formatted_dump(&text),
        text.get_flattened_size()
    );
}

fn layout_dump(
    context: &Rc<TestContext>,
    source: &Rc<dyn RenderDisplayList>,
    width: i32,
    x: i32,
    y: i32,
    single_line: bool,
    wrap: bool,
) -> String {
    let dynamic: Rc<dyn TextRenderContext> = context.clone();
    context.reset_to_default();
    context.set_position(0, 0);
    let destination = new_list();
    let height = RichTextLayout::layout(
        &dynamic,
        source,
        &destination,
        RichTextArea { x, y, width },
        single_line,
        wrap,
    );
    let layout = tree(&destination);
    context.reset_to_default();
    context.set_position(0, 0);
    context.log.borrow_mut().clear();
    destination.execute(&dynamic, true);
    let rendered = context.log.borrow().clone();
    format!(
        "h={height} n={} pos={},{} | {layout} |{rendered}",
        nodes(&destination).len(),
        context.get_position_x(),
        context.get_position_y()
    )
}

fn dump_layout(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT layout");
    RichTextLayout::initialize(900);
    let _ = writeln!(
        out,
        "L scales {:08x} {:08x}",
        RichTextLayout::text_scale().to_bits(),
        RichTextLayout::image_scale().to_bits()
    );
    let context = TestContext::new();
    let configurations: [(i32, bool, bool); 5] = [
        (200, false, true),
        (450, false, true),
        (60, false, true),
        (300, true, true),
        (200, false, false),
    ];
    for (count, (ids, text)) in infocards().into_iter().enumerate() {
        let units = strip_bom(&text);
        let (_, list) = read_rdlx(&units, units.len() as u32 * 2);
        for (width, single_line, wrap) in configurations {
            let dumped = layout_dump(&context, &list, width, 5, 7, single_line, wrap);
            if count < FULL_LAYOUTS {
                let _ = writeln!(
                    out,
                    "L {ids} {width} {} {} {dumped}",
                    single_line as i32, wrap as i32
                );
            } else {
                let _ = writeln!(
                    out,
                    "L {ids} {width} {} {} {:016x}",
                    single_line as i32,
                    wrap as i32,
                    fnv(&dumped)
                );
            }
        }
    }

    let style = new_list();
    add(
        &style,
        TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
            &TextRenderAttributes::new_new_flags_new_color(0x09, 0x00FF00),
            0xFFFFFFFF,
            0,
        ),
    );
    StyleCollection::set_style(TextStyle::Heading, &style);
    StyleCollection::set_style_attributes(
        TextStyle::Label,
        &TextRenderAttributes::new_new_flags_new_color(0x18, 0x0000FF),
    );
    let _ = writeln!(
        out,
        "L style heading {} label {} none {}",
        tree(&StyleCollection::get_style(TextStyle::Heading)),
        tree(&StyleCollection::get_style(TextStyle::Label)),
        tree(&StyleCollection::get_style(TextStyle::Body))
    );

    let dynamic: Rc<dyn TextRenderContext> = context.clone();
    let image = dynamic.create_image(Some("image.bmp")).expect("image");
    let inner = new_list();
    add(
        &inner,
        TextNode::new_new_text_length("Referenced words inside a list", -1),
    );
    let lists: Vec<(&str, Rc<dyn RenderDisplayList>)> = vec![
        ("plain", {
            let list = new_list();
            add(
                &list,
                TextNode::new_new_text_length(
                    "The quick brown fox jumps over the lazy dog again and again.",
                    -1,
                ),
            );
            list
        }),
        ("styles", {
            let list = new_list();
            add(&list, StyleNode::new_new_style_id(TextStyle::Heading));
            add(&list, TextNode::new_new_text_length("Heading text", -1));
            add(&list, ParagraphNode::new());
            add(&list, StyleNode::new_new_style_id(TextStyle::Label));
            add(&list, TextNode::new_new_text_length("Label words here", -1));
            add(&list, StyleNode::new_new_style_id(TextStyle::Body));
            add(&list, TextNode::new_new_text_length("unstyled", -1));
            list
        }),
        ("justify", {
            let list = new_list();
            add(&list, JustifyNode::new(TextJustify::Center));
            add(
                &list,
                TextNode::new_new_text_length("centered line of text that wraps around", -1),
            );
            add(&list, ParagraphNode::new());
            add(&list, JustifyNode::new(TextJustify::Right));
            add(&list, TextNode::new_new_text_length("right aligned", -1));
            add(&list, ParagraphNode::new());
            add(&list, JustifyNode::new(TextJustify::Left));
            add(&list, TextNode::new_new_text_length("left", -1));
            list
        }),
        ("mixed", {
            let list = new_list();
            add(
                &list,
                AttributeStackNode::new_operation(AttributeStackNode::PUSH_DEFAULTS),
            );
            add(
                &list,
                TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                    &TextRenderAttributes::new_new_flags_new_color(0x01, 0x112233),
                    0xFFFFFFFF,
                    0,
                ),
            );
            add(&list, TextNode::new_new_text_length("Bold", -1));
            add(
                &list,
                TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
                    &TextRenderAttributes::new_new_flags_new_color(0x00, 0),
                    0x01,
                    0x01,
                ),
            );
            add(&list, TextNode::new_new_text_length(" defaulted", -1));
            add(
                &list,
                AttributeStackNode::new_operation(AttributeStackNode::POP_DEFAULTS),
            );
            let position = PositionNode::new();
            position.set_position(40.0, 3.0);
            position.set_relative_y(true);
            add(&list, position);
            add(&list, ImageNode::new_new_image(Some(image.clone())));
            add(&list, TextSpanNode::new("span of text", 7));
            add(&list, RdlReferenceNode::new(inner.clone()));
            add(
                &list,
                ClipNode::new_clip(Rect {
                    left: 0,
                    top: 0,
                    right: 50,
                    bottom: 50,
                }),
            );
            add(
                &list,
                TextNode::new_new_text_length("Supercalifragilisticexpialidocious", -1),
            );
            add(
                &list,
                AttributeStackNode::new_operation(AttributeStackNodeOperation::Clear),
            );
            list
        }),
        ("empty", new_list()),
    ];
    for (name, list) in &lists {
        for (width, single_line, wrap) in [
            (200, false, true),
            (90, false, true),
            (25, false, true),
            (5, false, true),
            (120, true, true),
            (10, true, true),
            (100, false, false),
            (100, true, false),
        ] {
            let _ = writeln!(
                out,
                "L {name} {width} {} {} {}",
                single_line as i32,
                wrap as i32,
                layout_dump(&context, list, width, 0, 0, single_line, wrap)
            );
        }
    }

    for (name, list) in &lists {
        for element in [-1, 0, 1, 3, 10, 40, 1000] {
            context.reset_to_default();
            context.set_position(0, 0);
            let (mut x, mut y, mut height) = (0.0f32, 0.0f32, 0.0f32);
            let ok = list.get_element_position(&dynamic, element, &mut x, &mut y, &mut height);
            let _ = writeln!(
                out,
                "E {name} {element} ok={} {:08x} {:08x} {:08x} count={}",
                ok as i32,
                x.to_bits(),
                y.to_bits(),
                height.to_bits(),
                list.get_element_count()
            );
        }
    }
    let reference: Rc<dyn RdlNode> = RdlReferenceNode::new(lists[0].1.clone());
    for element in [0, 5, 100] {
        context.reset_to_default();
        context.set_position(0, 0);
        let mut position = -1;
        reference.get_element_position(element, &dynamic, &mut position);
        let mut size = 0;
        reference.get_element_size(&mut size);
        let _ = writeln!(out, "E reference {element} {position} {size}");
    }

    for (first, second) in [
        ("abc", "abd"),
        ("ABC", "abc"),
        ("ab", "abc"),
        ("abc", "ab"),
        ("", ""),
        ("x", ""),
        ("", "x"),
        ("Zeta", "alpha"),
    ] {
        let left = new_list();
        let right = new_list();
        if !first.is_empty() {
            add(&left, TextNode::new_new_text_length(first, -1));
        }
        if !second.is_empty() {
            add(&right, TextNode::new_new_text_length(second, -1));
            add(&right, ParagraphNode::new());
            add(&right, TextNode::new_new_text_length("tail", -1));
        }
        let _ = writeln!(
            out,
            "C \"{first}\" \"{second}\" {} {}",
            RichTextLayout::compare_text(&left, &right, true),
            RichTextLayout::compare_text(&left, &right, false)
        );
    }

    context.reset_to_default();
    context.push_default_attributes();
    context.set_current_attributes(&TextRenderAttributes::new_new_flags_new_color(3, 0xABCDEF));
    context.push_default_attributes();
    let defaults = context.get_default_attributes();
    context.pop_default_attributes();
    let after = context.get_default_attributes();
    context.pop_default_attributes();
    context.pop_default_attributes();
    let last = context.get_default_attributes();
    let _ = writeln!(
        out,
        "S defaults {:08x} {:08x} {:08x} current {:08x}",
        defaults.value.get(),
        after.value.get(),
        last.value.get(),
        context.base.current_attributes.value.get()
    );
    context.set_position(11, 22);
    context.set_clip_rectangle(Rect {
        left: 1,
        top: 2,
        right: 3,
        bottom: 4,
    });
    context.push_state();
    context.set_position(5, 6);
    context.set_current_attributes(&TextRenderAttributes::new());
    context.set_clip_rectangle(Rect::default());
    context.pop_state();
    let clip = context.clip.get();
    let _ = writeln!(
        out,
        "S state {},{} {:08x} clip {},{},{},{}",
        context.get_position_x(),
        context.get_position_y(),
        context.base.current_attributes.value.get(),
        clip.left,
        clip.top,
        clip.right,
        clip.bottom
    );

    let attributes =
        TextRenderAttributes::new_bool_bool_bool_u8_u32(true, true, false, 0x1F, 0xFFFFFFFF);
    let _ = writeln!(
        out,
        "A {:08x} flags={:02x} color={:06x} b={} i={} u={} face={} rgb={},{},{}",
        attributes.value.get(),
        attributes.flags(),
        attributes.color(),
        attributes.bold(),
        attributes.italic(),
        attributes.underline(),
        attributes.face(),
        attributes.r(),
        attributes.g(),
        attributes.b()
    );
    attributes.set_r(1);
    attributes.set_g(2);
    attributes.set_b(3);
    attributes.set_bold_bool(false);
    attributes.set_italic_bool(false);
    attributes.set_underline_bool(true);
    attributes.set_face(0x22);
    attributes.set_flags(0xC5);
    let _ = writeln!(
        out,
        "A {:08x} initial={:08x}",
        attributes.value.get(),
        TextRenderAttributes::initial().value.get()
    );

    let description = TextRenderContextFontDescription::new();
    *description.name.borrow_mut() = Some("Face".to_string());
    description.height.set(17);
    description.italic.set(true);
    RichTextLayout::set_standard_font(5, &description);
    let font = RichTextLayout::with_standard_fonts(|fonts| fonts.borrow()[5].clone());
    let first = RichTextLayout::with_standard_fonts(|fonts| fonts.borrow()[0].clone());
    let _ = writeln!(
        out,
        "A font {} {} {} {} {} {} first {} {}",
        optional(font.name.borrow().as_deref()),
        optional(font.description.name.borrow().as_deref()),
        font.description.height.get(),
        font.description.bold.get() as i32,
        font.description.italic.get() as i32,
        font.description.underline.get() as i32,
        optional(first.name.borrow().as_deref()),
        first.description.height.get()
    );
}

fn dump_conversions(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT conversions");
    for text in ["", "A", "Hello", "\u{e9}\u{2014}\u{1F600}", "ab\u{0}cd"] {
        let mut hex = "unchanged".to_string();
        TextConversions::to_hex(text, &mut hex);
        let mut back = "unchanged".to_string();
        TextConversions::from_hex(&hex, &mut back);
        let _ = writeln!(out, "H \"{}\" {hex} \"{}\"", escape(text), escape(&back));
    }
    for hex in [
        "",
        "0041",
        "00410042004",
        "41",
        "zz",
        "0041 0042",
        "00410000004200",
        "ffff",
        "0x41",
    ] {
        let mut text = "unchanged".to_string();
        TextConversions::from_hex(hex, &mut text);
        let _ = writeln!(out, "H from \"{hex}\" \"{}\"", escape(&text));
    }
    for (text, size) in [
        (Some("hello"), 10u32),
        (Some("hello"), 5),
        (Some("hello"), 3),
        (Some("hello"), 1),
        (None, 4),
        (Some(""), 2),
    ] {
        let mut buffer = "unchanged".to_string();
        TextConversions::copy_truncated(&mut buffer, size, text);
        let _ = writeln!(out, "T {} {size} \"{}\"", optional(text), escape(&buffer));
    }
    for time in [
        0i64,
        1,
        116444736000000000,
        132000000000000000,
        133500000123456789,
    ] {
        let _ = writeln!(
            out,
            "D {time} \"{}\"",
            escape(&TextConversions::file_time_to_text(time))
        );
    }

    let rectangles = [
        ScreenRectangle::new(),
        ScreenRectangle::new_i32_i32_i32_i32(10, 20, 30, 40),
        ScreenRectangle::new_i32_i32_i32_i32(10, 20, 0, 40),
        ScreenRectangle::new_i32_i32_i32_i32(5, 5, 0, 0),
        ScreenRectangle::new_i32_i32_i32_i32(-5, -7, -3, 4),
        ScreenRectangle::new_i32_i32_i32_i32(-4, -7, -3, 4),
        ScreenRectangle::new_i32_i32_i32_i32(0, 0, 1, 1),
    ];
    for (index, rectangle) in rectangles.iter().enumerate() {
        let (center_x, center_y) = rectangle.get_center();
        let pane = ScreenRectangle::to_view_pane(*rectangle);
        let inside: Vec<String> = [(0, 0), (10, 20), (39, 59), (40, 60), (-6, -5)]
            .iter()
            .map(|&(x, y)| (rectangle.point_is_inside(x, y) as i32).to_string())
            .collect();
        let equal: Vec<String> = rectangles
            .iter()
            .map(|other| {
                format!(
                    "{}{}",
                    (rectangle == other) as i32,
                    (rectangle != other) as i32
                )
            })
            .collect();
        let _ = writeln!(
            out,
            "Q {index} {},{},{},{} r={} b={} e={} a={} c={},{} pane={},{},{},{} in={} eq={}",
            rectangle.leftmost(),
            rectangle.topmost(),
            rectangle.get_width(),
            rectangle.get_height(),
            rectangle.rightmost(),
            rectangle.bottommost(),
            rectangle.is_empty() as i32,
            rectangle.has_area() as i32,
            center_x,
            center_y,
            pane.left,
            pane.top,
            pane.right,
            pane.bottom,
            inside.join(""),
            equal.join(",")
        );
    }
    let mut rectangle = ScreenRectangle::new();
    rectangle.initialize(1, 2, 3, 4);
    let _ = writeln!(
        out,
        "Q init {},{},{},{}",
        rectangle.x, rectangle.y, rectangle.width, rectangle.height
    );

    let cameras: Vec<Rc<dyn IRenderCamera>> = vec![
        Rc::new(TestCamera {
            position: Vector::new(0.0, 0.0, 0.0),
            orientation: Matrix3::identity(),
            pane: ViewPane {
                left: 0,
                top: 0,
                right: 1023,
                bottom: 767,
            },
            z_near: 1.0,
            horizontal: 886.8,
            vertical: -886.8,
        }),
        Rc::new(TestCamera {
            position: Vector::new(100.0, -50.0, 25.0),
            orientation: Matrix3::new([0.8, 0.0, -0.6], [0.0, 1.0, 0.0], [0.6, 0.0, 0.8]),
            pane: ViewPane {
                left: 100,
                top: 50,
                right: 899,
                bottom: 649,
            },
            z_near: 2.5,
            horizontal: 300.0,
            vertical: -280.0,
        }),
    ];
    for (camera_index, camera) in cameras.iter().enumerate() {
        for (center, radius) in [
            (Vector::new(0.0, 0.0, -100.0), 10.0f32),
            (Vector::new(30.0, -20.0, -50.0), 5.0),
            (Vector::new(0.0, 0.0, 100.0), 10.0),
            (Vector::new(1.0, 1.0, -0.5), 3.0),
            (Vector::new(500.0, 0.0, -10.0), 1.0),
            (Vector::new(120.0, -40.0, -200.0), 400.0),
            (Vector::new(0.0, 0.0, -1.0), 0.0),
        ] {
            let (mut x, mut y, mut screen_radius) = (0.0f32, 0.0f32, 0.0f32);
            let visible = ScreenProjection::get_bounding_circle(
                camera,
                center,
                radius,
                &mut x,
                &mut y,
                &mut screen_radius,
            );
            let mut pane = ViewPane {
                left: -1,
                top: -1,
                right: -1,
                bottom: -1,
            };
            let bounded =
                ScreenProjection::get_bounding_rectangle(camera, center, radius, &mut pane);
            let _ = writeln!(
                out,
                "P {camera_index} {} {:08x} {:08x} {:08x} {} {},{},{},{}",
                visible as i32,
                x.to_bits(),
                y.to_bits(),
                screen_radius.to_bits(),
                bounded as i32,
                pane.left,
                pane.top,
                pane.right,
                pane.bottom
            );
        }
    }
}

fn dump_gdi(out: &mut String) {
    let _ = writeln!(out, "RICH TEXT gdi");
    #[cfg(not(target_arch = "wasm32"))]
    gdi::set_font_folder(&liberty_files::DataFolder::path("FONTS"));
    RichTextLayout::initialize(768);
    let faces = [
        ("Arial Unicode MS", 22),
        ("Agency FB", 26),
        ("Arial Unicode MS", 16),
        ("Agency FB", 18),
    ];
    for index in 0..RichTextLayout::STANDARD_FONT_COUNT {
        let (face, height) = faces[(index % 4) as usize];
        let description = TextRenderContextFontDescription::new();
        *description.name.borrow_mut() = Some(face.to_string());
        description.height.set(height);
        RichTextLayout::set_standard_font(index, &description);
    }
    RichTextLayout::reinitialize_fonts();
    let context = GdiTextContext::new();
    let device = gdi::create_compatible_dc(0);
    context.bind_to_dc(device);
    let dynamic: Rc<dyn TextRenderContext> = context.clone();
    for flags in [0u8, 1, 2, 4, 8, 9, 0x10, 0x18, 0x19, 0x20] {
        context.set_current_attributes(&TextRenderAttributes::new_new_flags_new_color(
            flags, 0xFFFFFF,
        ));
        let (mut ascent, mut descent) = (0, 0);
        dynamic.get_font_metrics(&mut ascent, &mut descent);
        let mut extents = Vec::new();
        for sample in ["The quick brown fox", "W", "i", "\u{e9}\u{2014}\u{a0}"] {
            let size = VisualSize::new();
            dynamic.get_text_visual_size(Some(sample), &size, -1);
            let mut fit = 0;
            dynamic.get_text_fit(Some(sample), 40, &mut fit, -1);
            extents.push(format!(
                "{}x{}/{}",
                size.width.get(),
                size.height.get(),
                fit
            ));
        }
        let _ = writeln!(
            out,
            "G font {flags:02x} cell={} {ascent}/{descent} {}",
            dynamic.get_cell_height(),
            extents.join(" ")
        );
    }
    context.set_current_attributes(&TextRenderAttributes::initial());
    for (ids, text) in infocards().into_iter().take(300) {
        let units = strip_bom(&text);
        let (_, list) = read_rdlx(&units, units.len() as u32 * 2);
        for width in [300, 600] {
            context.reset_to_default();
            context.set_position(0, 0);
            let destination = new_list();
            let height = RichTextLayout::layout(
                &dynamic,
                &list,
                &destination,
                RichTextArea { x: 0, y: 0, width },
                false,
                true,
            );
            let _ = writeln!(
                out,
                "G {ids} {width} h={height} n={} {}",
                nodes(&destination).len(),
                tree(&destination)
            );
        }
    }
    gdi::delete_dc(device);
}

pub fn dump(out: &mut String) {
    dump_rdlx_cases(out);
    dump_binary_cases(out);
    dump_formatted_text(out);
    dump_layout(out);
    dump_conversions(out);
    if std::env::var("LIBERTY_A1_GDI").is_ok_and(|value| value == "1") {
        dump_gdi(out);
    }
}
