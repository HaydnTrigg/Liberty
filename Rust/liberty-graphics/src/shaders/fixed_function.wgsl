const STAGES: u32 = 8u;
const LIGHTS: u32 = 8u;

const FVF_POSITION: u32 = 0xEu;
const FVF_XYZRHW: u32 = 0x4u;
const FVF_DIFFUSE: u32 = 0x40u;
const FVF_SPECULAR: u32 = 0x80u;

const ARGUMENT_DIFFUSE: u32 = 0u;
const ARGUMENT_CURRENT: u32 = 1u;
const ARGUMENT_TEXTURE: u32 = 2u;
const ARGUMENT_TFACTOR: u32 = 3u;
const ARGUMENT_SPECULAR: u32 = 4u;
const ARGUMENT_TEMP: u32 = 5u;
const ARGUMENT_COMPLEMENT: u32 = 0x10u;
const ARGUMENT_ALPHAREPLICATE: u32 = 0x20u;

const TCI_CAMERASPACENORMAL: u32 = 1u;
const TCI_CAMERASPACEPOSITION: u32 = 2u;
const TCI_CAMERASPACEREFLECTIONVECTOR: u32 = 3u;

const LIGHTING_ENABLE: u32 = 1u;
const LIGHTING_SPECULAR: u32 = 2u;
const LIGHTING_LOCAL_VIEWER: u32 = 4u;
const LIGHTING_NORMALIZE_NORMALS: u32 = 8u;
const LIGHTING_COLOR_VERTEX: u32 = 16u;

const MATERIAL_SOURCE_COLOR1: u32 = 1u;
const MATERIAL_SOURCE_COLOR2: u32 = 2u;

const LIGHT_SPOT: u32 = 2u;
const LIGHT_DIRECTIONAL: u32 = 3u;

const FOG_EXP: u32 = 1u;
const FOG_EXP2: u32 = 2u;
const FOG_LINEAR: u32 = 3u;

const POINT_MAGNIFICATION: u32 = 1u;
const POINT_MINIFICATION: u32 = 2u;
const TEXEL_FRACTIONS: f32 = 256.0;

const TEXTURE_2D: u32 = 1u;
const TEXTURE_CUBE: u32 = 2u;

const TRANSFORM_COUNT_MASK: u32 = 0xFFu;
const TRANSFORM_PROJECTED: u32 = 0x100u;

const TOP_DISABLE: u32 = 1u;
const TOP_SELECTARG1: u32 = 2u;
const TOP_SELECTARG2: u32 = 3u;
const TOP_MODULATE: u32 = 4u;
const TOP_MODULATE2X: u32 = 5u;
const TOP_MODULATE4X: u32 = 6u;
const TOP_ADD: u32 = 7u;
const TOP_ADDSIGNED: u32 = 8u;
const TOP_ADDSIGNED2X: u32 = 9u;
const TOP_SUBTRACT: u32 = 10u;
const TOP_ADDSMOOTH: u32 = 11u;
const TOP_BLENDDIFFUSEALPHA: u32 = 12u;
const TOP_BLENDTEXTUREALPHA: u32 = 13u;
const TOP_BLENDFACTORALPHA: u32 = 14u;
const TOP_BLENDTEXTUREALPHAPM: u32 = 15u;
const TOP_BLENDCURRENTALPHA: u32 = 16u;
const TOP_MODULATEALPHA_ADDCOLOR: u32 = 18u;
const TOP_MODULATECOLOR_ADDALPHA: u32 = 19u;
const TOP_MODULATEINVALPHA_ADDCOLOR: u32 = 20u;
const TOP_MODULATEINVCOLOR_ADDALPHA: u32 = 21u;
const TOP_DOTPRODUCT3: u32 = 24u;
const TOP_MULTIPLYADD: u32 = 25u;
const TOP_LERP: u32 = 26u;

const CMP_NEVER: u32 = 1u;
const CMP_LESS: u32 = 2u;
const CMP_EQUAL: u32 = 3u;
const CMP_LESSEQUAL: u32 = 4u;
const CMP_GREATER: u32 = 5u;
const CMP_NOTEQUAL: u32 = 6u;
const CMP_GREATEREQUAL: u32 = 7u;

struct WorldTransform {
    world_view: mat4x4<f32>,
    normal: mat4x4<f32>,
};

struct Transforms {
    projection: mat4x4<f32>,
    world: WorldTransform,
};

struct LightData {
    position: vec4<f32>,
    direction: vec4<f32>,
    diffuse: vec4<f32>,
    specular: vec4<f32>,
    ambient: vec4<f32>,
    attenuation: vec4<f32>,
    spot: vec4<f32>,
};

struct Lighting {
    lights: array<LightData, 8>,
    material_diffuse: vec4<f32>,
    material_ambient: vec4<f32>,
    material_specular: vec4<f32>,
    material_emissive: vec4<f32>,
    global_ambient: vec4<f32>,
    material_power: f32,
    light_count: u32,
    lighting_flags: u32,
    material_sources: u32,
};

struct StageData {
    color_operation: u32,
    color_argument1: u32,
    color_argument2: u32,
    color_argument0: u32,
    alpha_operation: u32,
    alpha_argument1: u32,
    alpha_argument2: u32,
    alpha_argument0: u32,
    result_argument: u32,
    coordinate_index: u32,
    transform_flags: u32,
    texture_kind: u32,
    transform: mat4x4<f32>,
};

struct Stages {
    stages: array<StageData, 8>,
    texture_factor: vec4<f32>,
    fog_color: vec4<f32>,
    fog_parameters: vec4<f32>,
    fog_enable: u32,
    fog_table_mode: u32,
    fog_vertex_mode: u32,
    range_fog: u32,
    alpha_test: u32,
    alpha_function: u32,
    alpha_reference: u32,
    specular_enable: u32,
    no_texture: vec4<f32>,
    point_filters: array<vec4<u32>, 2>,
};

struct Draw {
    texture_sizes: array<vec4<u32>, 2>,
    screen: vec4<f32>,
    clip: vec4<f32>,
    vertex_format: u32,
    fog_from_w: u32,
};

@group(0) @binding(0) var<uniform> transforms: Transforms;
@group(0) @binding(1) var<uniform> lighting: Lighting;
@group(0) @binding(2) var<uniform> pixel: Stages;
@group(0) @binding(3) var<uniform> draw: Draw;

@group(1) @binding(0) var texture2d0: texture_2d<f32>;
@group(1) @binding(1) var texture2d1: texture_2d<f32>;
@group(1) @binding(2) var texture2d2: texture_2d<f32>;
@group(1) @binding(3) var texture2d3: texture_2d<f32>;
@group(1) @binding(4) var texture2d4: texture_2d<f32>;
@group(1) @binding(5) var texture2d5: texture_2d<f32>;
@group(1) @binding(6) var texture2d6: texture_2d<f32>;
@group(1) @binding(7) var texture2d7: texture_2d<f32>;
@group(1) @binding(8) var textureCube0: texture_cube<f32>;
@group(1) @binding(9) var textureCube1: texture_cube<f32>;
@group(1) @binding(10) var textureCube2: texture_cube<f32>;
@group(1) @binding(11) var textureCube3: texture_cube<f32>;
@group(1) @binding(12) var textureCube4: texture_cube<f32>;
@group(1) @binding(13) var textureCube5: texture_cube<f32>;
@group(1) @binding(14) var textureCube6: texture_cube<f32>;
@group(1) @binding(15) var textureCube7: texture_cube<f32>;
@group(1) @binding(16) var sampler0: sampler;
@group(1) @binding(17) var sampler1: sampler;
@group(1) @binding(18) var sampler2: sampler;
@group(1) @binding(19) var sampler3: sampler;
@group(1) @binding(20) var sampler4: sampler;
@group(1) @binding(21) var sampler5: sampler;
@group(1) @binding(22) var sampler6: sampler;
@group(1) @binding(23) var sampler7: sampler;

struct VertexInput {
    @location(0) position: vec4<f32>,
    @location(1) normal: vec3<f32>,
    @location(2) diffuse: vec4<f32>,
    @location(3) specular: vec4<f32>,
    @location(4) texture0: vec4<f32>,
    @location(5) texture1: vec4<f32>,
    @location(6) texture2: vec4<f32>,
    @location(7) texture3: vec4<f32>,
    @location(8) texture4: vec4<f32>,
    @location(9) texture5: vec4<f32>,
    @location(10) texture6: vec4<f32>,
    @location(11) texture7: vec4<f32>,
    // The alpha is in w.
    @location(12) instance_position: vec4<f32>,
    @location(13) instance_rotation: vec4<f32>,
};

struct PixelInput {
    @builtin(position) position: vec4<f32>,
    @location(0) diffuse: vec4<f32>,
    @location(1) specular: vec4<f32>,
    @location(2) texture0: vec4<f32>,
    @location(3) texture1: vec4<f32>,
    @location(4) texture2: vec4<f32>,
    @location(5) texture3: vec4<f32>,
    @location(6) texture4: vec4<f32>,
    @location(7) texture5: vec4<f32>,
    @location(8) texture6: vec4<f32>,
    @location(9) texture7: vec4<f32>,
    @location(10) fog: vec2<f32>,
};

fn saturate1(value: f32) -> f32 {
    return clamp(value, 0.0, 1.0);
}

fn saturate3(value: vec3<f32>) -> vec3<f32> {
    return clamp(value, vec3<f32>(0.0), vec3<f32>(1.0));
}

fn saturate4(value: vec4<f32>) -> vec4<f32> {
    return clamp(value, vec4<f32>(0.0), vec4<f32>(1.0));
}

fn lerp3(low: vec3<f32>, high: vec3<f32>, amount: f32) -> vec3<f32> {
    return low + amount * (high - low);
}

fn lerp4(low: vec4<f32>, high: vec4<f32>, amount: vec4<f32>) -> vec4<f32> {
    return low + amount * (high - low);
}

fn fit_viewport(position: vec4<f32>) -> vec4<f32> {
    return vec4<f32>(position.xy * draw.clip.xy + draw.clip.zw * position.w, position.zw);
}

fn texture_size(coordinate_set: u32) -> u32 {
    return draw.texture_sizes[coordinate_set >> 2u][coordinate_set & 3u];
}

fn extend(value: vec4<f32>, size: u32) -> vec4<f32> {
    if (size == 1u) {
        return vec4<f32>(value.x, 1.0, 0.0, 0.0);
    }
    if (size == 2u) {
        return vec4<f32>(value.xy, 1.0, 0.0);
    }
    if (size == 3u) {
        return vec4<f32>(value.xyz, 1.0);
    }
    return value;
}

fn material_color(source: u32, material: vec4<f32>, diffuse: vec4<f32>, specular: vec4<f32>, fvf: u32) -> vec4<f32> {
    if ((lighting.lighting_flags & LIGHTING_COLOR_VERTEX) != 0u) {
        if (source == MATERIAL_SOURCE_COLOR1 && (fvf & FVF_DIFFUSE) != 0u) {
            return diffuse;
        }
        if (source == MATERIAL_SOURCE_COLOR2 && (fvf & FVF_SPECULAR) != 0u) {
            return specular;
        }
    }
    return material;
}

fn fog_factor(mode: u32, depth: f32) -> f32 {
    if (mode == FOG_LINEAR) {
        return saturate1((pixel.fog_parameters.y - depth) / (pixel.fog_parameters.y - pixel.fog_parameters.x));
    }
    if (mode == FOG_EXP) {
        return saturate1(exp(-pixel.fog_parameters.z * depth));
    }
    if (mode == FOG_EXP2) {
        let value = pixel.fog_parameters.z * depth;
        return saturate1(exp(-value * value));
    }
    return 1.0;
}

fn set_texture(output: ptr<function, PixelInput>, stage: u32, value: vec4<f32>) {
    switch stage {
        case 0u: { (*output).texture0 = value; }
        case 1u: { (*output).texture1 = value; }
        case 2u: { (*output).texture2 = value; }
        case 3u: { (*output).texture3 = value; }
        case 4u: { (*output).texture4 = value; }
        case 5u: { (*output).texture5 = value; }
        case 6u: { (*output).texture6 = value; }
        default: { (*output).texture7 = value; }
    }
}

fn rotate(rotation: vec4<f32>, value: vec3<f32>) -> vec3<f32> {
    let twice = cross(rotation.xyz, value) * 2.0;
    return value + rotation.w * twice + cross(rotation.xyz, twice);
}

@vertex
fn vertex_main(input: VertexInput) -> PixelInput {
    var output: PixelInput;
    output.position = vec4<f32>(0.0);
    output.diffuse = vec4<f32>(0.0);
    output.specular = vec4<f32>(0.0);
    output.fog = vec2<f32>(0.0);
    var textures = array<vec4<f32>, 8>(input.texture0, input.texture1, input.texture2, input.texture3, input.texture4, input.texture5, input.texture6, input.texture7);
    let fvf = draw.vertex_format;
    var diffuse = select(vec4<f32>(1.0, 1.0, 1.0, 1.0), input.diffuse.bgra, (fvf & FVF_DIFFUSE) != 0u);
    var specular = select(vec4<f32>(0.0, 0.0, 0.0, 0.0), input.specular.bgra, (fvf & FVF_SPECULAR) != 0u);
    var position = vec3<f32>(0.0);
    var normal = vec3<f32>(0.0);

    if ((fvf & FVF_POSITION) == FVF_XYZRHW) {
        let screen_position = input.position;
        let w = select(1.0, 1.0 / screen_position.w, screen_position.w != 0.0);
        let x = (screen_position.x - draw.screen.x) / draw.screen.z * 2.0 - 1.0;
        let y = 1.0 - (screen_position.y - draw.screen.y) / draw.screen.w * 2.0;
        let z = screen_position.z;
        output.position = fit_viewport(vec4<f32>(x * w, y * w, z * w, w));
        output.diffuse = diffuse;
        output.specular = specular;
        output.fog.x = select(1.0, specular.a, pixel.fog_enable != 0u && pixel.fog_table_mode == 0u);
        output.fog.y = select(z, w, draw.fog_from_w != 0u);
        for (var passed = 0u; passed < STAGES; passed++) {
            set_texture(&output, passed, extend(textures[passed], texture_size(passed)));
        }
        return output;
    }

    let instance_position = rotate(input.instance_rotation, input.position.xyz) + input.instance_position.xyz;
    position = (transforms.world.world_view * vec4<f32>(instance_position, 1.0)).xyz;
    let normal_matrix = mat3x3<f32>(transforms.world.normal[0].xyz, transforms.world.normal[1].xyz, transforms.world.normal[2].xyz);
    normal = normal_matrix * rotate(input.instance_rotation, input.normal);
    if ((lighting.lighting_flags & LIGHTING_NORMALIZE_NORMALS) != 0u && dot(normal, normal) > 0.0) {
        normal = normalize(normal);
    }

    let clip = transforms.projection * vec4<f32>(position, 1.0);
    output.position = fit_viewport(clip);

    if ((lighting.lighting_flags & LIGHTING_ENABLE) != 0u) {
        let source_diffuse = material_color(lighting.material_sources & 3u, lighting.material_diffuse, diffuse, specular, fvf);
        let source_ambient = material_color((lighting.material_sources >> 2u) & 3u, lighting.material_ambient, diffuse, specular, fvf);
        let source_specular = material_color((lighting.material_sources >> 4u) & 3u, lighting.material_specular, diffuse, specular, fvf);
        let source_emissive = material_color((lighting.material_sources >> 6u) & 3u, lighting.material_emissive, diffuse, specular, fvf);
        var ambient_sum = vec3<f32>(0.0);
        var diffuse_sum = vec3<f32>(0.0);
        var specular_sum = vec3<f32>(0.0);
        let eye = select(vec3<f32>(0.0, 0.0, -1.0), -normalize(position), (lighting.lighting_flags & LIGHTING_LOCAL_VIEWER) != 0u);

        for (var index = 0u; index < lighting.light_count; index++) {
            let light = lighting.lights[index];
            let kind = u32(light.position.w);
            var to_light: vec3<f32>;
            var attenuation = 1.0;
            if (kind == LIGHT_DIRECTIONAL) {
                to_light = -light.direction.xyz;
            } else {
                let offset = light.position.xyz - position;
                let distance = length(offset);
                if (distance > light.direction.w) {
                    continue;
                }
                to_light = select(vec3<f32>(0.0, 0.0, 0.0), offset / distance, distance > 0.0);
                let divisor = light.attenuation.x + light.attenuation.y * distance + light.attenuation.z * distance * distance;
                attenuation = select(1.0, 1.0 / divisor, divisor > 0.0);
                if (kind == LIGHT_SPOT) {
                    let rho = dot(-light.direction.xyz, to_light);
                    if (rho <= light.spot.y) {
                        attenuation = 0.0;
                    } else if (rho <= light.spot.x) {
                        attenuation *= pow(abs((rho - light.spot.y) / (light.spot.x - light.spot.y)), light.attenuation.w);
                    }
                }
            }

            let lambert = dot(normal, to_light);
            ambient_sum += light.ambient.rgb * attenuation;
            if (lambert > 0.0) {
                diffuse_sum += light.diffuse.rgb * lambert * attenuation;
                if ((lighting.lighting_flags & LIGHTING_SPECULAR) != 0u) {
                    let halfway = normalize(to_light + eye);
                    let highlight = dot(normal, halfway);
                    if (highlight > 0.0) {
                        specular_sum += light.specular.rgb * pow(abs(highlight), lighting.material_power) * attenuation;
                    }
                }
            }
        }

        diffuse = vec4<f32>(
            saturate3(source_emissive.rgb + source_ambient.rgb * (lighting.global_ambient.rgb + ambient_sum) + source_diffuse.rgb * diffuse_sum),
            saturate1(source_diffuse.a));
        specular = vec4<f32>(saturate3(source_specular.rgb * specular_sum), saturate1(source_specular.a));
    }
    diffuse.a *= input.instance_position.w;
    output.diffuse = diffuse;
    output.specular = specular;

    output.fog.x = 1.0;
    if (pixel.fog_enable != 0u && pixel.fog_table_mode == 0u && pixel.fog_vertex_mode != 0u) {
        output.fog.x = fog_factor(pixel.fog_vertex_mode, select(abs(position.z), length(position), pixel.range_fog != 0u));
    }
    output.fog.y = select(clip.z / clip.w, clip.w, draw.fog_from_w != 0u);

    let reflected = reflect(select(vec3<f32>(0.0, 0.0, 1.0), normalize(position), (lighting.lighting_flags & LIGHTING_LOCAL_VIEWER) != 0u), normal);
    for (var stage = 0u; stage < STAGES; stage++) {
        let index = pixel.stages[stage].coordinate_index;
        let generation = index >> 16u;
        let coordinate_set = min(index & 0xFFFFu, STAGES - 1u);
        var coordinates: vec4<f32>;
        if (generation == TCI_CAMERASPACENORMAL) {
            coordinates = vec4<f32>(normal, 1.0);
        } else if (generation == TCI_CAMERASPACEPOSITION) {
            coordinates = vec4<f32>(position, 1.0);
        } else if (generation == TCI_CAMERASPACEREFLECTIONVECTOR) {
            coordinates = vec4<f32>(reflected, 1.0);
        } else {
            coordinates = extend(textures[coordinate_set], texture_size(coordinate_set));
        }
        let count = pixel.stages[stage].transform_flags & TRANSFORM_COUNT_MASK;
        if (count != 0u) {
            coordinates = pixel.stages[stage].transform * coordinates;
        }
        set_texture(&output, stage, coordinates);
    }
    return output;
}

fn argument(value_argument: u32, current: vec4<f32>, diffuse: vec4<f32>, specular: vec4<f32>, texel: vec4<f32>, temp: vec4<f32>) -> vec4<f32> {
    var value: vec4<f32>;
    switch value_argument & 0xFu {
        case 0u: { value = diffuse; }
        case 1u: { value = current; }
        case 2u: { value = texel; }
        case 3u: { value = pixel.texture_factor; }
        case 4u: { value = specular; }
        case 5u: { value = temp; }
        default: { value = vec4<f32>(1.0, 1.0, 1.0, 1.0); }
    }
    if ((value_argument & ARGUMENT_COMPLEMENT) != 0u) {
        value = 1.0 - value;
    }
    if ((value_argument & ARGUMENT_ALPHAREPLICATE) != 0u) {
        value = value.aaaa;
    }
    return value;
}

fn operation(kind: u32, argument0: vec4<f32>, argument1: vec4<f32>, argument2: vec4<f32>, current: vec4<f32>, diffuse: vec4<f32>, texel: vec4<f32>) -> vec4<f32> {
    switch kind {
        case 2u: { return argument1; }
        case 3u: { return argument2; }
        case 4u: { return argument1 * argument2; }
        case 5u: { return argument1 * argument2 * 2.0; }
        case 6u: { return argument1 * argument2 * 4.0; }
        case 7u: { return argument1 + argument2; }
        case 8u: { return argument1 + argument2 - 0.5; }
        case 9u: { return (argument1 + argument2 - 0.5) * 2.0; }
        case 10u: { return argument1 - argument2; }
        case 11u: { return argument1 + argument2 - argument1 * argument2; }
        case 12u: { return lerp4(argument2, argument1, vec4<f32>(diffuse.a)); }
        case 13u: { return lerp4(argument2, argument1, vec4<f32>(texel.a)); }
        case 14u: { return lerp4(argument2, argument1, vec4<f32>(pixel.texture_factor.a)); }
        case 15u: { return argument1 + argument2 * (1.0 - texel.a); }
        case 16u: { return lerp4(argument2, argument1, vec4<f32>(current.a)); }
        case 18u: { return argument1 + argument1.a * argument2; }
        case 19u: { return argument1 * argument2 + argument1.a; }
        case 20u: { return (1.0 - argument1.a) * argument2 + argument1; }
        case 21u: { return (1.0 - argument1) * argument2 + argument1.a; }
        case 24u: { return vec4<f32>(saturate1(dot((argument1.rgb - 0.5) * 2.0, (argument2.rgb - 0.5) * 2.0))); }
        case 25u: { return argument0 + argument1 * argument2; }
        case 26u: { return lerp4(argument2, argument1, argument0); }
        default: { return argument1; }
    }
}

fn alpha_passes(comparison: u32, alpha: u32, reference: u32) -> bool {
    switch comparison {
        case 1u: { return false; }
        case 2u: { return alpha < reference; }
        case 3u: { return alpha == reference; }
        case 4u: { return alpha <= reference; }
        case 5u: { return alpha > reference; }
        case 6u: { return alpha != reference; }
        case 7u: { return alpha >= reference; }
        default: { return true; }
    }
}

fn stage_coordinates(data: StageData, value: vec4<f32>) -> vec4<f32> {
    var coordinates = value;
    if ((data.transform_flags & TRANSFORM_PROJECTED) != 0u) {
        let count = clamp(data.transform_flags & TRANSFORM_COUNT_MASK, 1u, 4u);
        coordinates /= coordinates[count - 1u];
    }
    return coordinates;
}

fn stage_texel(stage: u32, data: StageData, value: vec4<f32>, plane: texture_2d<f32>, cube: texture_cube<f32>, stage_sampler: sampler) -> vec4<f32> {
    if (data.color_operation == TOP_DISABLE) {
        return pixel.no_texture;
    }
    let coordinates = stage_coordinates(data, value);
    if (data.texture_kind == TEXTURE_CUBE) {
        return textureSample(cube, stage_sampler, coordinates.xyz);
    }
    if (data.texture_kind != TEXTURE_2D) {
        return pixel.no_texture;
    }
    let filters = pixel.point_filters[stage >> 2u][stage & 3u];
    if (filters == 0u) {
        return textureSample(plane, stage_sampler, coordinates.xy);
    }
    let size = vec2<f32>(textureDimensions(plane));
    let along_x = dpdx(coordinates.xy);
    let along_y = dpdy(coordinates.xy);
    let minified = max(length(along_x * size), length(along_y * size)) > 1.0;
    let point = select((filters & POINT_MAGNIFICATION) != 0u, (filters & POINT_MINIFICATION) != 0u, minified);
    let texel = floor(round(coordinates.xy * size * TEXEL_FRACTIONS) / TEXEL_FRACTIONS);
    let snapped = textureSampleGrad(plane, stage_sampler, (texel + 0.5) / size, along_x, along_y);
    let filtered = textureSample(plane, stage_sampler, coordinates.xy);
    return select(filtered, snapped, point);
}

@fragment
fn pixel_main(input: PixelInput) -> @location(0) vec4<f32> {
    var texels = array<vec4<f32>, 8>(
        stage_texel(0u, pixel.stages[0], input.texture0, texture2d0, textureCube0, sampler0),
        stage_texel(1u, pixel.stages[1], input.texture1, texture2d1, textureCube1, sampler1),
        stage_texel(2u, pixel.stages[2], input.texture2, texture2d2, textureCube2, sampler2),
        stage_texel(3u, pixel.stages[3], input.texture3, texture2d3, textureCube3, sampler3),
        stage_texel(4u, pixel.stages[4], input.texture4, texture2d4, textureCube4, sampler4),
        stage_texel(5u, pixel.stages[5], input.texture5, texture2d5, textureCube5, sampler5),
        stage_texel(6u, pixel.stages[6], input.texture6, texture2d6, textureCube6, sampler6),
        stage_texel(7u, pixel.stages[7], input.texture7, texture2d7, textureCube7, sampler7));

    let diffuse = input.diffuse;
    let specular = input.specular;
    var current = diffuse;
    var temp = vec4<f32>(0.0);

    for (var stage = 0u; stage < STAGES; stage++) {
        let data = pixel.stages[stage];
        if (data.color_operation == TOP_DISABLE) {
            break;
        }

        let texel = texels[stage];

        let color_result = operation(data.color_operation,
            argument(data.color_argument0, current, diffuse, specular, texel, temp),
            argument(data.color_argument1, current, diffuse, specular, texel, temp),
            argument(data.color_argument2, current, diffuse, specular, texel, temp),
            current, diffuse, texel);
        var alpha_result = current.a;
        if (data.color_operation == TOP_DOTPRODUCT3) {
            alpha_result = color_result.a;
        } else if (data.alpha_operation != TOP_DISABLE) {
            alpha_result = operation(data.alpha_operation,
                argument(data.alpha_argument0, current, diffuse, specular, texel, temp),
                argument(data.alpha_argument1, current, diffuse, specular, texel, temp),
                argument(data.alpha_argument2, current, diffuse, specular, texel, temp),
                current, diffuse, texel).a;
        }
        let result = saturate4(vec4<f32>(color_result.rgb, alpha_result));
        if (data.result_argument == ARGUMENT_TEMP) {
            temp = result;
        } else {
            current = result;
        }
    }

    var color = current;
    if (pixel.specular_enable != 0u) {
        color = vec4<f32>(saturate3(color.rgb + specular.rgb), color.a);
    }
    if (pixel.alpha_test != 0u && !alpha_passes(pixel.alpha_function, u32(round(color.a * 255.0)), pixel.alpha_reference & 0xFFu)) {
        discard;
    }
    if (pixel.fog_enable != 0u) {
        let fog = select(input.fog.x, fog_factor(pixel.fog_table_mode, input.fog.y), pixel.fog_table_mode != 0u);
        color = vec4<f32>(lerp3(pixel.fog_color.rgb, color.rgb, fog), color.a);
    }
    return color;
}
