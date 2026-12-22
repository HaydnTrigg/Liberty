use std::cell::RefCell;
use std::collections::HashSet;
use std::fmt::Write as _;
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::rc::Rc;

use liberty_engine::mathematics::{
    EulerAngles, FastMath, MathConstants, Matrix3, Quaternion, Transform, Vector,
};
use liberty_engine::meshes::{
    MeshBoundsComponent, MeshElement, SphereMeshData, TriangleMeshData, TriangleMeshItem,
    VMeshData, VMeshRef, VWireData,
};
use liberty_engine::scene::animation::{
    AnimationOptions, AnimationTime, ChannelObjectRef, FrameData, IAnimationEventHandler,
    ScriptInstanceRef, ScriptSet, ScriptStart, TargetType,
};
use liberty_engine::scene::{
    ArchetypeLease, EngineArchetypeRef, EngineInstanceRef, IEngineComponent, JointInfo, JointType,
    PartName, SceneEngine,
};
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::utf::{UtfArchive, UtfEntry};
use liberty_platform::{Log, LogSeverity};

type Output = Rc<RefCell<String>>;

const MODEL_EXTENSIONS: [&str; 4] = [".cmp", ".3db", ".dfm", ".sph"];
const MESH_EXTENSIONS: [&str; 6] = [".cmp", ".3db", ".dfm", ".sph", ".vms", ".utf"];
const ELEMENTS: [MeshElement; 8] = [
    MeshElement::Points,
    MeshElement::BlendWeights,
    MeshElement::Normals,
    MeshElement::Uv0,
    MeshElement::Uv1,
    MeshElement::Color0,
    MeshElement::Edges,
    MeshElement::EdgeAngles,
];

struct BoundsComponent {
    bounds: MeshBoundsComponent,
}

impl IEngineComponent for BoundsComponent {
    fn create_archetype(&self, archetype: &EngineArchetypeRef, root: &UtfEntry) {
        self.bounds.create_archetype(archetype, root);
    }

    fn destroy_archetype(&self, archetype: &EngineArchetypeRef) {
        self.bounds.destroy_archetype(archetype);
    }

    fn create_instance(&self, instance: &EngineInstanceRef) {
        self.bounds.create_instance(instance);
    }
}

struct LoopHandler {
    out: Output,
}

impl IAnimationEventHandler for LoopHandler {
    fn on_loop(&self, channel: &ChannelObjectRef, transform: &mut Transform) {
        let target = channel.target();
        let line = format!(
            "      LOOP {} {} {}\n",
            target_type(target.r#type),
            target
                .instance
                .as_ref()
                .map_or(-1, |instance| instance.id()),
            tr(transform)
        );
        self.out.borrow_mut().push_str(&line);
    }
}

struct Skeleton {
    path: String,
    lease: ArchetypeLease,
    joints: HashSet<(String, u32)>,
}

fn main() {
    let arguments: Vec<String> = std::env::args().collect();
    if arguments.len() != 3 {
        eprintln!("usage: liberty-engine-dump <data folder> <output>");
        std::process::exit(2);
    }
    let (data, output) = (&arguments[1], &arguments[2]);
    Log::set_max_severity(LogSeverity::Fatal);
    std::panic::set_hook(Box::new(|_| {}));

    let out: Output = Rc::new(RefCell::new(String::new()));
    dump_math(&out);

    DataFolder::open(data);
    let root = DataFolder::root();
    let mut files = Vec::new();
    collect(&root, "", &mut files);
    files.sort();

    let engine = SceneEngine::new();
    engine.add_component(Rc::new(BoundsComponent {
        bounds: MeshBoundsComponent::new(),
    }));
    let handler: Rc<dyn IAnimationEventHandler> = Rc::new(LoopHandler { out: out.clone() });

    let mut skeletons = Vec::new();
    for relative in files
        .iter()
        .filter(|relative| relative.to_ascii_lowercase().ends_with(".dfm"))
    {
        if let Some(archive) = UtfArchive::open(&DataFolder::path(relative))
            && let Some(lease) = engine.create_archetype(
                &PartName::from_name(&format!("skeleton:{relative}")),
                Some(&archive.root()),
            )
        {
            let mut joints = HashSet::new();
            for joint in lease.archetype().joints().iter() {
                joints.insert((
                    joint.child().name().to_string(),
                    PartName::from_name(joint.parent().name()).crc,
                ));
            }
            skeletons.push(Skeleton {
                path: relative.clone(),
                lease,
                joints,
            });
        }
    }
    writeln!(out.borrow_mut(), "SKELETONS {}", skeletons.len()).unwrap();

    for relative in &files {
        let lower = relative.to_ascii_lowercase();
        let model = MODEL_EXTENSIONS
            .iter()
            .any(|extension| lower.ends_with(extension));
        let mesh = MESH_EXTENSIONS
            .iter()
            .any(|extension| lower.ends_with(extension));
        let animation = lower.ends_with(".anm");
        if !model && !mesh && !animation {
            continue;
        }
        let Some(archive) = UtfArchive::open(&DataFolder::path(relative)) else {
            writeln!(out.borrow_mut(), "FILE {} unreadable", escape(relative)).unwrap();
            continue;
        };
        writeln!(out.borrow_mut(), "FILE {}", escape(relative)).unwrap();
        let archive_root = archive.root();
        if mesh {
            dump_meshes(&out, &archive_root, "");
        }
        let mut instance = None;
        let mut lease = None;
        if model {
            let result = catch_unwind(AssertUnwindSafe(|| {
                dump_model(&out, &engine, relative, &archive_root)
            }));
            match result {
                Ok(Some((created_lease, created))) => {
                    lease = Some(created_lease);
                    instance = created;
                }
                Ok(None) => {}
                Err(_) => out.borrow_mut().push_str("EXCEPTION\n"),
            }
        }
        if (model || animation)
            && let Some(set) = engine.animation().load_script_set(Some(&archive_root))
        {
            let result = catch_unwind(AssertUnwindSafe(|| {
                dump_scripts(
                    &out,
                    ScriptEnvironment {
                        engine: &engine,
                        skeletons: &skeletons,
                        handler: &handler,
                    },
                    &set,
                    &archive_root,
                    instance.as_ref(),
                    animation,
                )
            }));
            if result.is_err() {
                out.borrow_mut().push_str("EXCEPTION\n");
            }
        }
        if let Some(instance) = &instance {
            instance.destroy();
        }
        if let Some(mut lease) = lease {
            let archetype = lease.archetype().clone();
            lease.dispose();
            writeln!(
                out.borrow_mut(),
                "RELEASED refs={} freed={}",
                archetype.references(),
                archetype.is_freed() as i32
            )
            .unwrap();
        }
    }

    for skeleton in &mut skeletons {
        skeleton.lease.dispose();
    }

    if let Err(error) = FileSystem::write_all_bytes(output, out.borrow().as_bytes()) {
        eprintln!("{output}: {error}");
        std::process::exit(1);
    }
}

fn collect(folder: &str, prefix: &str, files: &mut Vec<String>) {
    for entry in FileSystem::enumerate_file_system_entries(folder, "*").unwrap_or_default() {
        let name = entry
            .rsplit(['\\', '/'])
            .next()
            .unwrap_or(&entry)
            .to_string();
        let relative = if prefix.is_empty() {
            name
        } else {
            format!("{prefix}\\{name}")
        };
        if FileSystem::directory_exists(&entry) {
            collect(&entry, &relative, files);
        } else {
            files.push(relative);
        }
    }
}

fn escape(text: &str) -> String {
    let mut result = String::new();
    for character in text.chars() {
        let code = character as u32;
        if (0x21..0x7F).contains(&code) && character != '\\' {
            result.push(character);
        } else if character == '\\' {
            result.push_str("\\\\");
        } else if code <= 0xFF {
            let _ = write!(result, "\\x{code:02X}");
        } else {
            let _ = write!(result, "\\u{code:04X}");
        }
    }
    result
}

fn h(value: f32) -> String {
    if value.is_nan() {
        "nan".to_string()
    } else {
        format!("{:08X}", value.to_bits())
    }
}

fn hs(values: &[f32]) -> String {
    values
        .iter()
        .map(|&value| h(value))
        .collect::<Vec<_>>()
        .join(",")
}

fn v(vector: &Vector) -> String {
    format!("{},{},{}", h(vector.x), h(vector.y), h(vector.z))
}

fn q(quaternion: &Quaternion) -> String {
    format!(
        "{},{},{},{}",
        h(quaternion.w),
        h(quaternion.x),
        h(quaternion.y),
        h(quaternion.z)
    )
}

fn m(matrix: &Matrix3) -> String {
    let mut floats = [0.0f32; 9];
    matrix.copy_to(&mut floats);
    hs(&floats)
}

fn tr(transform: &Transform) -> String {
    let mut floats = [0.0f32; 12];
    transform.copy_to(&mut floats);
    hs(&floats)
}

fn joint_type(r#type: JointType) -> i32 {
    r#type as i32
}

fn target_type(r#type: TargetType) -> i32 {
    match r#type {
        TargetType::Joint => 0,
        TargetType::Object => 1,
        TargetType::Event => 2,
    }
}

fn joint_text(info: &JointInfo) -> String {
    let mut floats = [0.0f32; JointInfo::FLOAT_COUNT as usize];
    info.copy_to(&mut floats);
    format!("{} {}", joint_type(info.r#type), hs(&floats))
}

fn fnv_u16(values: &[u16]) -> u64 {
    let mut hash = 0xCBF29CE484222325u64;
    for value in values {
        for byte in value.to_le_bytes() {
            hash = (hash ^ byte as u64).wrapping_mul(0x100000001B3);
        }
    }
    hash
}

fn fnv_bytes(values: &[u8]) -> u64 {
    let mut hash = 0xCBF29CE484222325u64;
    for &byte in values {
        hash = (hash ^ byte as u64).wrapping_mul(0x100000001B3);
    }
    hash
}

struct Random {
    state: u32,
}

impl Random {
    fn next(&mut self) -> u32 {
        self.state = self.state.wrapping_mul(1664525).wrapping_add(1013904223);
        self.state
    }

    fn float(&mut self, scale: f32) -> f32 {
        ((self.next() >> 8) as i32 - 0x800000) as f32 / 0x800000 as f32 * scale
    }

    fn vector(&mut self, scale: f32) -> Vector {
        let x = self.float(scale);
        let y = self.float(scale);
        let z = self.float(scale);
        Vector::new(x, y, z)
    }

    fn quaternion(&mut self) -> Quaternion {
        let w = self.float(1.0);
        let x = self.float(1.0);
        let y = self.float(1.0);
        let z = self.float(1.0);
        Quaternion::new(w, x, y, z)
    }
}

fn dump_math(out: &Output) {
    let mut o = out.borrow_mut();
    writeln!(
        o,
        "MATH {} {} {} {}",
        h(MathConstants::PI),
        h(MathConstants::HALF_PI),
        h(MathConstants::TWO_PI),
        h(MathConstants::DEGREES_TO_RADIANS)
    )
    .unwrap();
    let mut random = Random { state: 12345 };
    let specials = [0.0f32, 1.0, -1.0, 0.5, 1e-6, 1e6, 3.0, -0.0, 1e-30, 100.0];
    for &special in &specials {
        writeln!(
            o,
            "F {} {} {}",
            h(special),
            h(FastMath::inverse_square_root(special)),
            h(FastMath::length(Vector::new(
                special,
                special * 0.5,
                -special
            )))
        )
        .unwrap();
    }
    for case in 0..300 {
        let scale = if case % 3 == 0 {
            1.0
        } else if case % 3 == 1 {
            10.0
        } else {
            1000.0
        };
        let a = random.vector(scale);
        let b = random.vector(scale);
        let s = random.float(4.0);
        let mut normalized = a;
        normalized.normalize();
        let mut resized = a;
        resized.resize(s);
        writeln!(
            o,
            "V {} {} {} | {} {} {} {} {} {} {} {} {} {} {} {} {} {} {} {}",
            v(&a),
            v(&b),
            h(s),
            h(a.magnitude()),
            h(a.magnitude_squared()),
            v(&normalized),
            v(&resized),
            h(Vector::dot(a, b)),
            v(&Vector::cross(a, b)),
            v(&(a + b)),
            v(&(a - b)),
            v(&(a * s)),
            v(&(s * a)),
            v(&(a / s)),
            v(&-a),
            v(&Vector::lerp(a, b, s)),
            v(&Vector::reflection(normalized, b)),
            a.equal(b, s.abs() * scale) as i32,
            a.get_hash_code()
        )
        .unwrap();
        writeln!(
            o,
            "FM {} {}",
            h(FastMath::inverse_square_root(a.magnitude_squared())),
            h(FastMath::length(a))
        )
        .unwrap();

        let mut qa = random.quaternion();
        let qb = random.quaternion();
        let qc = random.quaternion();
        let qd = random.quaternion();
        let fraction = random.float(1.0).abs();
        let axis = random.vector(1.0);
        let angle = random.float(7.0);
        let axis_angle = Quaternion::from_axis_angle(axis, angle);
        writeln!(
            o,
            "Q {} {} {} | {} {} {} {} {} {} {} {} {} {} {} {} {} {}",
            q(&qa),
            q(&qb),
            h(fraction),
            h(qa.magnitude_squared()),
            q(&qa.conjugate()),
            q(&qa.inverse()),
            q(&qa.log()),
            q(&qa.exp()),
            q(&(qa + qb)),
            q(&(qa - qb)),
            q(&(qa * qb)),
            q(&(qa * fraction)),
            q(&Quaternion::slerp(qa, qb, fraction)),
            q(&Quaternion::slerp(qa, qa * -1.0, fraction)),
            q(&Quaternion::slerp(qa, qa, fraction)),
            q(&Quaternion::squad(qa, qb, qc, qd, fraction)),
            q(&Quaternion::spline_squad(qa, qb, qc, qd, fraction))
        )
        .unwrap();
        qa.normalize();
        let matrix = Matrix3::from_quaternion(qa);
        let back = Quaternion::from_matrix(matrix);
        let random_matrix = Matrix3::new(
            [random.float(2.0), random.float(2.0), random.float(2.0)],
            [random.float(2.0), random.float(2.0), random.float(2.0)],
            [random.float(2.0), random.float(2.0), random.float(2.0)],
        );
        writeln!(
            o,
            "M {} {} {} {} | {} {} {} {}",
            q(&qa),
            m(&matrix),
            q(&back),
            q(&axis_angle),
            m(&random_matrix),
            q(&Quaternion::from_matrix(random_matrix)),
            m(&(matrix * random_matrix)),
            v(&(random_matrix * a))
        )
        .unwrap();
        let (x0, y0, z0) = EulerAngles::from_matrix(matrix, false);
        let (x1, y1, z1) = EulerAngles::from_matrix(matrix, true);
        let (x2, y2, z2) = EulerAngles::from_matrix(random_matrix, false);
        writeln!(
            o,
            "E {} {} {} {} {} {} {} {} {}",
            h(x0),
            h(y0),
            h(z0),
            h(x1),
            h(y1),
            h(z1),
            h(x2),
            h(y2),
            h(z2)
        )
        .unwrap();

        let mut rotations = Vec::new();
        let mut work = random_matrix;
        work.set_x_rotation(angle);
        rotations.push(work);
        work.set_y_rotation(angle);
        rotations.push(work);
        work.set_z_rotation(angle);
        rotations.push(work);
        for axis in 0..4u32 {
            let mut composed = random_matrix;
            composed.compose_rotation(axis, angle * 57.0);
            rotations.push(composed);
        }
        let mut oriented = random_matrix;
        oriented.set_orientation(s * 30.0, angle * 20.0, fraction * 90.0);
        rotations.push(oriented);
        let mut rotated = random_matrix;
        rotated.x_rotate_left(angle);
        rotations.push(rotated);
        rotated.y_rotate_left(s);
        rotations.push(rotated);
        rotated.z_rotate_left(fraction);
        rotations.push(rotated);
        rotated.x_rotate_right(angle * 0.5);
        rotations.push(rotated);
        rotated.y_rotate_right(s * 0.5);
        rotations.push(rotated);
        rotated.scale(s);
        rotations.push(rotated);
        rotations.push(random_matrix.transpose());
        let mut text = String::new();
        for rotation in &rotations {
            text.push_str(&m(rotation));
            text.push(' ');
        }
        writeln!(
            o,
            "R {}{} {} {} {}",
            text,
            v(&Matrix3::transpose_multiply(random_matrix, b)),
            v(&random_matrix.get_i()),
            v(&random_matrix.get_j()),
            v(&random_matrix.get_k())
        )
        .unwrap();

        let transform = Transform::new(random_matrix, b);
        let other = Transform::new(matrix, a);
        writeln!(
            o,
            "T {} {} {} {} {} {} {} {}",
            tr(&transform.general_inverse()),
            tr(&transform.inverse()),
            v(&transform.inverse_rotate_translate(a)),
            v(&transform.rotate(a)),
            v(&transform.rotate_translate(a)),
            v(&(transform * a)),
            tr(&(transform * other)),
            tr(&Transform::from_translation(a).general_inverse())
        )
        .unwrap();
    }
}

fn dump_meshes(out: &Output, directory: &UtfEntry, path: &str) {
    let mut lines = String::new();
    if let Some(data) = VMeshData::read(directory) {
        let _ = write!(
            lines,
            "  VMESHDATA {} {} {} {} {} {} {}",
            data.has_group_indices() as i32,
            data.primitive_type().0,
            data.vertex_format().0,
            data.vertex_count(),
            data.indices().len(),
            data.vertex_offset(),
            format_args!("{:016X}", fnv_u16(data.indices()))
        );
        for group in data.groups() {
            let _ = write!(
                lines,
                " G{:08X},{},{},{}",
                group.material_crc, group.start_vertex, group.end_vertex, group.index_count
            );
        }
        for element in ELEMENTS {
            match data.get_element(element, 3) {
                Some((offset, size, stride)) => {
                    let _ = write!(lines, " E{offset},{size},{stride}");
                }
                None => lines.push_str(" E-"),
            }
            let _ = write!(
                lines,
                " O{},{}",
                VMeshData::element_offset(data.vertex_format(), element),
                VMeshData::element_size(element)
            );
        }
        lines.push('\n');
    }
    if directory.file(VMeshRef::FILE_NAME).is_some() {
        let reference = VMeshRef::read(directory);
        let _ = writeln!(
            lines,
            "  VMESHREF {:08X} {} {} {} {} {} {} {} {} {}",
            reference.mesh_crc,
            reference.start_vertex,
            reference.vertex_count,
            reference.start_index,
            reference.index_count,
            reference.start_group,
            reference.group_count,
            hs(&reference.bounding_box),
            v(&reference.center),
            h(reference.radius)
        );
    }
    if let Some(wire) = VWireData::read(directory) {
        let _ = writeln!(
            lines,
            "  VWIREDATA {:08X} {} {} {} {:016X}",
            wire.mesh_crc(),
            wire.start_vertex(),
            wire.vertex_count(),
            wire.indices().len(),
            fnv_u16(wire.indices())
        );
    }
    if let Some(sphere) = SphereMeshData::load(directory) {
        let mut bounding_box = [0.0f32; 6];
        sphere.get_bounding_box(&mut bounding_box);
        let (center, radius) = sphere.get_bounding_sphere();
        let ids: Vec<String> = sphere
            .side_material_ids()
            .iter()
            .map(|id| format!("{id:08X}"))
            .collect();
        sphere.set_atmosphere_scale(1.5);
        let mut scaled_box = [0.0f32; 6];
        sphere.get_bounding_box(&mut scaled_box);
        let (_, scaled_radius) = sphere.get_bounding_sphere();
        let _ = writeln!(
            lines,
            "  SPHERE {} {} {} {} {} {} {}",
            h(sphere.radius()),
            ids.join(","),
            hs(&bounding_box),
            v(&center),
            h(radius),
            hs(&scaled_box),
            h(scaled_radius)
        );
    }
    for tristrips in [true, false] {
        if let Some(mesh) = TriangleMeshData::load(directory, tristrips) {
            let _ = write!(
                lines,
                "  TRIMESH {} {} {} {} {} {} {} {} {}",
                tristrips as i32,
                mesh.has_geometry() as i32,
                mesh.has_face_groups() as i32,
                mesh.vertex_count(),
                item(mesh.points()),
                item(mesh.normals()),
                item(mesh.uv0()),
                item(mesh.uv1()),
                item(mesh.colors())
            );
            if let Some(animation) = mesh.animation() {
                let _ = write!(
                    lines,
                    " ANIM {} {} {} {} {} {}",
                    animation.lookup.len(),
                    animation.frame_count,
                    animation
                        .frames
                        .as_ref()
                        .map_or(-1, |frames| frames.len() as i64),
                    h(animation.fps),
                    animation.interpolate as i32,
                    h(animation.duration)
                );
            }
            let centroid_before = mesh.get_centroid();
            let mut bounding_box = [0.0f32; 6];
            mesh.get_bounding_box(&mut bounding_box);
            let (center, radius) = mesh.get_bounding_sphere();
            let centroid_after = mesh.get_centroid();
            let _ = writeln!(
                lines,
                " {} {} {} {} {}",
                v(&centroid_before),
                hs(&bounding_box),
                v(&center),
                h(radius),
                v(&centroid_after)
            );
            for group in mesh.face_groups() {
                let _ = writeln!(
                    lines,
                    "    GROUP {:08X} {} {} {} {} {} {} {}",
                    group.material_id,
                    group.strip as i32,
                    group
                        .face_indices
                        .as_ref()
                        .map_or("-".to_string(), |faces| format!(
                            "{}:{:016X}",
                            faces.len(),
                            fnv_u16(faces)
                        )),
                    group.min_vertex,
                    group.max_vertex,
                    group
                        .edge_indices
                        .as_ref()
                        .map_or("-".to_string(), |edges| format!(
                            "{}:{:016X}",
                            edges.len(),
                            fnv_u16(edges)
                        )),
                    group
                        .edge_angles
                        .as_ref()
                        .map_or(-1, |angles| angles.len() as i64),
                    group
                        .edge_angles
                        .as_ref()
                        .map_or("-".to_string(), |angles| angles
                            .iter()
                            .take(4)
                            .map(|&angle| h(angle))
                            .collect::<Vec<_>>()
                            .join(","))
                );
            }
        }
    }
    if !lines.is_empty() {
        let mut o = out.borrow_mut();
        let _ = writeln!(
            o,
            " D {}",
            escape(if path.is_empty() { "\\" } else { path })
        );
        o.push_str(&lines);
    }
    for child in directory.children() {
        if child.is_directory() {
            dump_meshes(out, &child, &format!("{path}\\{}", child.name()));
        }
    }
}

fn item(item: &TriangleMeshItem) -> String {
    format!(
        "{}/{}/{}/{}",
        item.data.as_ref().map_or("-".to_string(), |data| format!(
            "{}:{:016X}",
            data.len(),
            fnv_bytes(data)
        )),
        item.size,
        item.count,
        item.indices
            .as_ref()
            .map_or(-1, |indices| indices.len() as i64)
    )
}

fn archetype_text(archetype: &EngineArchetypeRef) -> String {
    format!(
        "{} {} {:08X} refs={} compound={} freed={}",
        archetype.id(),
        escape(archetype.name()),
        archetype.crc(),
        archetype.references(),
        archetype.is_compound() as i32,
        archetype.is_freed() as i32
    )
}

fn hardpoints_text(out: &mut String, archetype: &EngineArchetypeRef) {
    for name in archetype.hardpoint_names() {
        match archetype.try_get_hardpoint(&PartName::from_name(&name)) {
            Some(info) => {
                let _ = writeln!(
                    out,
                    "    HP {} {} {} {} {} {} {}",
                    escape(&name),
                    joint_type(info.r#type),
                    v(&info.point),
                    m(&info.orientation),
                    v(&info.axis),
                    h(info.min),
                    h(info.max)
                );
            }
            None => {
                let _ = writeln!(out, "    HP {} missing", escape(&name));
            }
        }
    }
}

fn tree(instance: &EngineInstanceRef) -> Vec<EngineInstanceRef> {
    let mut instances = vec![instance.clone()];
    instances.extend(instance.descendants());
    instances
}

fn depth(instance: &EngineInstanceRef) -> i32 {
    let mut depth = 0;
    let mut parent = instance.parent();
    while let Some(current) = parent {
        depth += 1;
        parent = current.parent();
    }
    depth
}

fn dump_instances(out: &Output, root: &EngineInstanceRef, label: &str) {
    let mut o = out.borrow_mut();
    for instance in tree(root) {
        let part_name = instance.part_name();
        let bounds = instance.handler().bounds();
        let (radius, center) = instance.get_bounding_sphere(true);
        let joint = instance
            .joint_info()
            .map_or("-".to_string(), |info| joint_text(&info));
        let mut state = [0.0f32; 7];
        let state_text = if instance.get_joint_state(&mut state) {
            hs(&state)
        } else {
            "-".to_string()
        };
        let _ = writeln!(
            o,
            "  {label} {} {} {} {:08X} {} {} {} {} {} {} {} {}",
            depth(&instance),
            instance.id(),
            escape(part_name.safe_name()),
            part_name.crc,
            escape(instance.archetype().name()),
            joint,
            tr(&instance.transform()),
            h(bounds.radius),
            v(&bounds.center),
            h(radius),
            v(&center),
            state_text
        );
    }
}

fn dump_model(
    out: &Output,
    engine: &Rc<SceneEngine>,
    relative: &str,
    root: &UtfEntry,
) -> Option<(ArchetypeLease, Option<EngineInstanceRef>)> {
    let lease = engine.create_archetype(&PartName::from_name(relative), Some(root));
    let Some(lease) = lease else {
        out.borrow_mut().push_str("ARCH none\n");
        return None;
    };
    let archetype = lease.archetype().clone();
    {
        let mut o = out.borrow_mut();
        let _ = writeln!(o, "ARCH {}", archetype_text(&archetype));
        hardpoints_text(&mut o, &archetype);
        for part in archetype.parts().iter() {
            let _ = writeln!(
                o,
                "  PART {} {:08X} {}",
                escape(part.name()),
                part.crc(),
                archetype_text(part.archetype())
            );
            hardpoints_text(&mut o, part.archetype());
        }
        for joint in archetype.joints().iter() {
            let _ = writeln!(
                o,
                "  JOINT {} {} {}",
                escape(joint.parent().name()),
                escape(joint.child().name()),
                joint_text(joint.info())
            );
        }
    }

    let instance = engine.create_instance(Some(&archetype), None);
    let Some(instance) = instance else {
        out.borrow_mut().push_str("  INSTANCE none\n");
        return Some((lease, None));
    };
    instance.update_joints();
    dump_instances(out, &instance, "I");

    for (index, current) in tree(&instance).iter().enumerate() {
        let Some(info) = current.joint_info() else {
            continue;
        };
        let phase = index as f32 * 0.37;
        let state: Vec<f32> = match info.r#type {
            JointType::Revolute | JointType::Prismatic => vec![phase - 1.0],
            JointType::Cylindrical => vec![phase, phase * 0.5],
            JointType::Spherical => {
                let mut rotation = Quaternion::new(1.0, phase * 0.1, -phase * 0.2, 0.3);
                rotation.normalize();
                vec![rotation.w, rotation.x, rotation.y, rotation.z]
            }
            JointType::Translational => vec![phase, 1.0, -phase],
            JointType::Loose => vec![phase, 1.0, -phase, 0.8, 0.6, 0.0, 0.0],
            _ => vec![0.0; 7],
        };
        let mut padded = [0.0f32; 7];
        padded[..state.len()].copy_from_slice(&state);
        current.set_joint_state(&padded);
    }
    instance.update_joints();
    dump_instances(out, &instance, "J");

    let names = instance.archetype().hardpoint_names();
    if let (Some(first), Some(last)) = (names.first(), names.last()) {
        let child = engine.create_instance(Some(instance.archetype()), None);
        let result = engine.hardpoints().connect(
            Some(&instance),
            &PartName::from_name(first),
            child.as_ref(),
            &PartName::from_name(last),
        );
        let mut o = out.borrow_mut();
        let _ = write!(
            o,
            "  CONNECT {} {} {:?}",
            escape(first),
            escape(last),
            result
        );
        if let Some(child) = &child {
            let _ = write!(
                o,
                " {} {}",
                tr(&child.transform()),
                child
                    .joint_info()
                    .map_or("-".to_string(), |info| joint_text(&info))
            );
            drop(o);
            child.set_joint_state(&[0.3, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]);
            instance.update_joints();
            let (radius, center) = instance.get_bounding_sphere(true);
            let mut o = out.borrow_mut();
            let _ = writeln!(
                o,
                " {} {} {}",
                tr(&child.transform()),
                h(radius),
                v(&center)
            );
            drop(o);
            let detached = child.detach();
            let mut o = out.borrow_mut();
            let _ = writeln!(
                o,
                "  DETACH {} {}",
                detached as i32,
                child.parent().is_some() as i32
            );
            drop(o);
            child.destroy();
        } else {
            o.push('\n');
        }
    }
    Some((lease, Some(instance)))
}

fn frame(frame: &FrameData) -> String {
    hs(frame)
}

struct ScriptEnvironment<'a> {
    engine: &'a Rc<SceneEngine>,
    skeletons: &'a [Skeleton],
    handler: &'a Rc<dyn IAnimationEventHandler>,
}

fn dump_scripts(
    out: &Output,
    ScriptEnvironment {
        engine,
        skeletons,
        handler,
    }: ScriptEnvironment,
    set: &ScriptSet,
    archive_root: &UtfEntry,
    instance: Option<&EngineInstanceRef>,
    animation_file: bool,
) {
    let mut enumerated = Vec::new();
    ScriptSet::enumerate_scripts(|name| enumerated.push(name.to_string()), Some(archive_root));
    writeln!(
        out.borrow_mut(),
        "SCRIPTS {} {}",
        set.scripts().len(),
        enumerated.len()
    )
    .unwrap();
    let names = set.names();
    for (crc, script) in set.scripts() {
        let archetype = script.borrow().clone();
        let name = archetype.name().to_string();
        {
            let mut o = out.borrow_mut();
            let start_height = set.try_get_start_height(Some(&name));
            let _ = writeln!(
                o,
                " SCRIPT {:08X} {} {} {} {} {} {}",
                crc,
                escape(&name),
                archetype.channels().len(),
                h(archetype.duration()),
                h(set.duration(Some(&name))),
                archetype.start_height_valid() as i32,
                start_height.map_or("-".to_string(), h)
            );
            for mapping in archetype.channels() {
                let _ = write!(
                    o,
                    "  MAP {} {:08X} {} {:08X}",
                    escape(mapping.parent_name()),
                    mapping.parent(),
                    escape(mapping.child_name()),
                    mapping.child()
                );
                let Some(channel) = mapping.archetype() else {
                    o.push_str(" -\n");
                    continue;
                };
                let duration = channel.duration();
                let _ = writeln!(o, " {} {}", channel.data_type().0, h(duration));
                for time in [
                    -0.1f32,
                    0.0,
                    0.1,
                    0.5,
                    1.0,
                    duration * 0.5,
                    duration,
                    duration + 0.5,
                ] {
                    match channel.get_timed_data_pair(time) {
                        Some(pair) => {
                            let _ = writeln!(
                                o,
                                "   P {} {} {} {} {} {}",
                                h(time),
                                frame(&pair.base_value),
                                frame(&pair.next_value),
                                h(pair.base_time),
                                h(pair.next_time),
                                h(pair.ratio)
                            );
                        }
                        None => {
                            let _ = writeln!(o, "   P {} -", h(time));
                        }
                    }
                }
                for end in [false, true] {
                    match channel.get_data_at_extreme(end) {
                        Some(value) => {
                            let _ = writeln!(o, "   X {} {}", end as i32, frame(&value));
                        }
                        None => {
                            let _ = writeln!(o, "   X {} -", end as i32);
                        }
                    }
                }
            }
        }

        let mut skeleton_instance = None;
        let root = if animation_file {
            let mut best: Option<&Skeleton> = None;
            let mut best_score = 0;
            for skeleton in skeletons {
                let score = archetype
                    .channels()
                    .iter()
                    .filter(|mapping| {
                        mapping.child() != 0
                            && skeleton
                                .joints
                                .contains(&(mapping.child_name().to_string(), mapping.parent()))
                    })
                    .count();
                if score > best_score {
                    best_score = score;
                    best = Some(skeleton);
                }
            }
            match best {
                Some(skeleton) => {
                    writeln!(
                        out.borrow_mut(),
                        "  SKELETON {} {}",
                        escape(&skeleton.path),
                        best_score
                    )
                    .unwrap();
                    skeleton_instance =
                        engine.create_instance(Some(skeleton.lease.archetype()), None);
                    if let Some(created) = &skeleton_instance {
                        created.update_joints();
                    }
                    skeleton_instance.clone()
                }
                None => {
                    out.borrow_mut().push_str("  SKELETON -\n");
                    None
                }
            }
        } else {
            instance.cloned()
        };

        let result = catch_unwind(AssertUnwindSafe(|| {
            run_script(out, engine, set, &name, root.as_ref(), handler)
        }));
        if result.is_err() {
            out.borrow_mut().push_str("  EXCEPTION\n");
        }
        if let Some(created) = &skeleton_instance {
            created.destroy();
        }
    }
    writeln!(
        out.borrow_mut(),
        " NAMES {}",
        names
            .iter()
            .map(|name| escape(name))
            .collect::<Vec<_>>()
            .join(",")
    )
    .unwrap();
}

fn sample(out: &Output, script: &ScriptInstanceRef, root: Option<&EngineInstanceRef>, time: f32) {
    let channels = script.channels();
    let mut o = out.borrow_mut();
    let _ = write!(
        o,
        "    T {} {} {}",
        h(time),
        h(script.current_time()),
        script.is_done() as i32
    );
    if let Some(root) = root {
        let _ = write!(o, " {}", tr(&root.transform()));
    }
    o.push('\n');
    let mut seen = HashSet::new();
    for channel in &channels {
        let target = channel.target();
        let Some(instance) = &target.instance else {
            continue;
        };
        if !seen.insert((target_type(target.r#type), instance.id())) {
            continue;
        }
        match target.r#type {
            TargetType::Joint => {
                let mut state = [0.0f32; 7];
                let size = instance
                    .joint_info()
                    .map_or(0, |info| info.state_vector_size()) as usize;
                instance.get_joint_state(&mut state);
                let _ = writeln!(o, "     J {} {}", instance.id(), hs(&state[..size]));
            }
            TargetType::Object => {
                let _ = writeln!(o, "     O {} {}", instance.id(), tr(&instance.transform()));
            }
            TargetType::Event => {}
        }
    }
}

fn run(
    out: &Output,
    engine: &Rc<SceneEngine>,
    script: &ScriptInstanceRef,
    root: Option<&EngineInstanceRef>,
    label: &str,
    started: i32,
) {
    let duration = script.duration();
    let mut times = vec![0.0f32, 0.1, 0.5, 1.0];
    if duration > 0.0 {
        times.push(duration);
        times.push(duration + 0.5);
    }
    times.sort_by(|left, right| left.partial_cmp(right).unwrap());
    times.dedup();
    writeln!(out.borrow_mut(), "   RUN {label} {started} {}", h(duration)).unwrap();
    let mut previous = 0.0f32;
    for time in times {
        let delta = time - previous;
        previous = time;
        engine.animation().update_instance(root, delta);
        if let Some(root) = root {
            root.update_joints();
        }
        sample(out, script, root, time);
    }
    let mut o = out.borrow_mut();
    match script.get_root_data() {
        Some((absolute, offset)) => {
            let _ = writeln!(o, "    ROOTDATA {} {}", v(&absolute), v(&offset));
        }
        None => o.push_str("    ROOTDATA -\n"),
    }
}

fn run_script(
    out: &Output,
    engine: &Rc<SceneEngine>,
    set: &ScriptSet,
    name: &str,
    root: Option<&EngineInstanceRef>,
    handler: &Rc<dyn IAnimationEventHandler>,
) {
    let Some(script) = set.create_instance(root, Some(name), Some(handler.clone())) else {
        out.borrow_mut().push_str("  INSTANCE -\n");
        return;
    };
    {
        let mut o = out.borrow_mut();
        let channels = script.channels();
        let _ = writeln!(
            o,
            "  INSTANCE {} {} {} {} {}",
            script.id(),
            escape(&script.name()),
            h(script.duration()),
            channels.len(),
            h(script.current_time())
        );
        for channel in &channels {
            let target = channel.target();
            let _ = writeln!(
                o,
                "   CH {} {} {} {}",
                target_type(target.r#type),
                target
                    .instance
                    .as_ref()
                    .map_or(-1, |instance| instance.id()),
                channel
                    .archetype()
                    .map_or(0, |archetype| archetype.data_type().0),
                channel
                    .archetype()
                    .map_or("-".to_string(), |archetype| h(archetype.duration()))
            );
        }
    }

    let started = script.start(ScriptStart::new(
        AnimationOptions::default(),
        AnimationTime::BEGIN,
    ));
    run(out, engine, &script, root, "A", started);

    let options = AnimationOptions {
        r#loop: true,
        translation_blend_y: true,
        ..AnimationOptions::default()
    };
    let started = script.start(ScriptStart {
        options,
        time: AnimationTime::CURRENT,
        scale: 1.5,
        transition_duration: 0.25,
        weight: 0.75,
        translation_scale: 1.0,
        transform: None,
    });
    script.change_position(Vector::new(1.0, 2.0, 3.0));
    let mut orientation = Matrix3::identity();
    orientation.set_y_rotation(0.5);
    script.change_orientation(orientation);
    script.adjust_start_position(Vector::new(-0.5, 0.25, 0.125));
    run(out, engine, &script, root, "B", started);

    let options = AnimationOptions {
        backwards: true,
        oscillate: true,
        ..AnimationOptions::default()
    };
    let started = script.start(ScriptStart {
        options,
        time: AnimationTime::END,
        scale: 1.0,
        transition_duration: 0.0,
        weight: 1.0,
        translation_scale: 2.0,
        transform: Some(Transform::from_translation(Vector::new(5.0, 0.0, -5.0))),
    });
    run(out, engine, &script, root, "C", started);

    let offset = script.get_root_offset(AnimationOptions::default(), 0.5, 1.0, 0.0, 1.0, 1.0);
    {
        let mut o = out.borrow_mut();
        let _ = writeln!(
            o,
            "   OFFSET {} {}",
            offset.map_or("-".to_string(), |offset| v(&offset)),
            script.try_get_start_height().map_or("-".to_string(), h)
        );
    }
    script.stop();
    let done = script.is_done();
    script.dispose();
    writeln!(
        out.borrow_mut(),
        "   END {} {} {}",
        done as i32,
        script.is_done() as i32,
        h(script.duration())
    )
    .unwrap();
}
