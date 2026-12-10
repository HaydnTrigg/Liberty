// FixedFunction.hlsl
//
// Direct3D 9's fixed function pipeline for Direct3D 11, driven by constants
// (FixedFunctionConstants.cs has their C# twins): vertex blending with up to
// 64 matrices, lighting with up to 8 lights in view space, texture coordinate
// generation and transforms, eight texture stages, specular, alpha test and
// fog. The numbers in the constants are Direct3D 8's.

#define STAGES 8
#define LIGHTS 8
#define BONES 64

// D3DFVF
#define FVF_POSITION 0xE
#define FVF_XYZRHW 0x4
#define FVF_NORMAL 0x10
#define FVF_DIFFUSE 0x40
#define FVF_SPECULAR 0x80

// D3DTA
#define ARGUMENT_DIFFUSE 0
#define ARGUMENT_CURRENT 1
#define ARGUMENT_TEXTURE 2
#define ARGUMENT_TFACTOR 3
#define ARGUMENT_SPECULAR 4
#define ARGUMENT_TEMP 5
#define ARGUMENT_COMPLEMENT 0x10
#define ARGUMENT_ALPHAREPLICATE 0x20

// D3DTSS_TCI
#define TCI_PASSTHRU 0
#define TCI_CAMERASPACENORMAL 1
#define TCI_CAMERASPACEPOSITION 2
#define TCI_CAMERASPACEREFLECTIONVECTOR 3

struct Bone
{
	row_major float4x4 worldView;
	row_major float4x4 normal;		// the inverse transpose of worldView's 3 x 3
};

cbuffer Transforms : register(b0)
{
	row_major float4x4 projection;
	Bone bones[BONES];
};

struct LightData
{
	float4 position;		// view space; w: D3DLIGHTTYPE
	float4 direction;		// view space, normalized; w: range
	float4 diffuse;
	float4 specular;
	float4 ambient;
	float4 attenuation;		// a0, a1, a2, falloff
	float4 spot;			// cos(theta / 2), cos(phi / 2)
};

cbuffer Lighting : register(b1)
{
	LightData lights[LIGHTS];
	float4 materialDiffuse;
	float4 materialAmbient;
	float4 materialSpecular;
	float4 materialEmissive;
	float4 globalAmbient;
	float materialPower;
	uint lightCount;
	uint lightingFlags;		// 1 lighting, 2 specular, 4 local viewer, 8 normalize normals, 16 colour vertex
	uint materialSources;	// D3DMCS of diffuse, ambient << 2, specular << 4, emissive << 6
};

struct StageData
{
	uint4 color;			// op, argument 1, argument 2, argument 0
	uint4 alpha;			// op, argument 1, argument 2, argument 0
	uint4 setup;			// result argument, TEXCOORDINDEX, TEXTURETRANSFORMFLAGS, texture (0 none, 1 2D, 2 cube)
	row_major float4x4 transform;
};

cbuffer Stages : register(b2)
{
	StageData stages[STAGES];
	float4 textureFactor;
	float4 fogColor;
	float4 fogParameters;	// start, end, density
	uint4 fogModes;			// enable, table mode, vertex mode, range fog
	uint4 pixelFlags;		// alpha test enable, alpha function, alpha reference, specular enable
	float4 noTexture;		// what a stage without a texture samples
};

cbuffer Draw : register(b3)
{
	uint4 vertexFlags;		// FVF, blend matrices (0: none), indexed blending, fog from w (a perspective projection)
	uint4 textureSizes[2];	// the floats of texture coordinate sets 0 - 3, 4 - 7
	float4 screen;			// the viewport: x, y, width, height
	float4 depthRange;		// the viewport: minimum z, maximum z
};

Texture2D textures2D[STAGES] : register(t0);
TextureCube texturesCube[STAGES] : register(t8);
SamplerState samplers[STAGES] : register(s0);

struct VertexInput
{
	float4 position : POSITION;
	float4 blendWeights : BLENDWEIGHT;
	uint4 blendIndices : BLENDINDICES;
	float3 normal : NORMAL;
	float4 diffuse : COLOR0;
	float4 specular : COLOR1;
	float4 textures[STAGES] : TEXCOORD0;
};

struct PixelInput
{
	float4 position : SV_Position;
	float4 diffuse : COLOR0;
	float4 specular : COLOR1;
	float4 textures[STAGES] : TEXCOORD0;
	float fog : FOG;			// the vertex fog factor (1: no fog)
	float fogDepth : DEPTH;		// z or w, for table fog
};

uint TextureSize(uint set)
{
	return textureSizes[set >> 2][set & 3];
}

// A texture coordinate set as Direct3D 9 extends it: 1 after its last float, 0 after that.
float4 Extend(float4 value, uint size)
{
	if (size == 1)
	{
		return float4(value.x, 1, 0, 0);
	}
	if (size == 2)
	{
		return float4(value.xy, 1, 0);
	}
	if (size == 3)
	{
		return float4(value.xyz, 1);
	}
	return value;
}

// D3DMCS: the material's colour or a vertex colour (the material's when the vertex has none).
float4 MaterialColor(uint source, float4 material, float4 diffuse, float4 specular, uint fvf)
{
	if ((lightingFlags & 16) != 0)
	{
		if (source == 1 && (fvf & FVF_DIFFUSE) != 0)
		{
			return diffuse;
		}
		if (source == 2 && (fvf & FVF_SPECULAR) != 0)
		{
			return specular;
		}
	}
	return material;
}

float FogFactor(uint mode, float depth)
{
	if (mode == 3)
	{
		return saturate((fogParameters.y - depth) / (fogParameters.y - fogParameters.x));
	}
	if (mode == 1)
	{
		return saturate(exp(-fogParameters.z * depth));
	}
	if (mode == 2)
	{
		float value = fogParameters.z * depth;
		return saturate(exp(-value * value));
	}
	return 1;
}

PixelInput VertexMain(VertexInput input)
{
	PixelInput output = (PixelInput)0;
	uint fvf = vertexFlags.x;
	float4 diffuse = (fvf & FVF_DIFFUSE) != 0 ? input.diffuse.bgra : float4(1, 1, 1, 1);
	float4 specular = (fvf & FVF_SPECULAR) != 0 ? input.specular.bgra : float4(0, 0, 0, 0);
	float3 position = 0;
	float3 normal = 0;

	if ((fvf & FVF_POSITION) == FVF_XYZRHW)
	{
		// Transformed: screen coordinates of the viewport, depth as it is, 1 / w.
		float4 screenPosition = input.position;
		float w = screenPosition.w != 0 ? 1 / screenPosition.w : 1;
		float x = (screenPosition.x - screen.x) / screen.z * 2 - 1;
		float y = 1 - (screenPosition.y - screen.y) / screen.w * 2;
		float z = depthRange.y != depthRange.x ? (screenPosition.z - depthRange.x) / (depthRange.y - depthRange.x) : screenPosition.z;
		output.position = float4(x * w, y * w, z * w, w);
		output.diffuse = diffuse;
		output.specular = specular;
		output.fog = fogModes.x != 0 && fogModes.y == 0 ? specular.a : 1;
		output.fogDepth = vertexFlags.w != 0 ? w : z;
		[unroll]
		for (uint passed = 0; passed < STAGES; passed++)
		{
			output.textures[passed] = Extend(input.textures[passed], TextureSize(passed));
		}
		return output;
	}

	// Vertex blending: the weights the vertex has, the last one 1 - the others.
	float4 objectPosition = float4(input.position.xyz, 1);
	uint matrices = vertexFlags.y;
	if (matrices <= 1)
	{
		uint bone = matrices == 1 && vertexFlags.z != 0 ? min(input.blendIndices.x, BONES - 1) : 0;
		position = mul(objectPosition, bones[bone].worldView).xyz;
		normal = mul(input.normal, (float3x3)bones[bone].normal);
	}
	else
	{
		float remaining = 1;
		[unroll]
		for (uint blend = 0; blend < 4; blend++)
		{
			if (blend < matrices)
			{
				float weight = blend + 1 < matrices ? input.blendWeights[blend] : remaining;
				remaining -= weight;
				uint bone = vertexFlags.z != 0 ? min(input.blendIndices[blend], BONES - 1) : blend;
				position += weight * mul(objectPosition, bones[bone].worldView).xyz;
				normal += weight * mul(input.normal, (float3x3)bones[bone].normal);
			}
		}
	}
	if ((lightingFlags & 8) != 0 && dot(normal, normal) > 0)
	{
		normal = normalize(normal);
	}

	float4 clip = mul(float4(position, 1), projection);
	output.position = clip;

	// Lighting in view space.
	if ((lightingFlags & 1) != 0)
	{
		float4 sourceDiffuse = MaterialColor(materialSources & 3, materialDiffuse, diffuse, specular, fvf);
		float4 sourceAmbient = MaterialColor((materialSources >> 2) & 3, materialAmbient, diffuse, specular, fvf);
		float4 sourceSpecular = MaterialColor((materialSources >> 4) & 3, materialSpecular, diffuse, specular, fvf);
		float4 sourceEmissive = MaterialColor((materialSources >> 6) & 3, materialEmissive, diffuse, specular, fvf);
		float3 ambientSum = 0;
		float3 diffuseSum = 0;
		float3 specularSum = 0;
		float3 eye = (lightingFlags & 4) != 0 ? -normalize(position) : float3(0, 0, -1);

		for (uint index = 0; index < lightCount; index++)
		{
			LightData light = lights[index];
			uint type = (uint)light.position.w;
			float3 toLight;
			float attenuation = 1;
			if (type == 3)
			{
				toLight = -light.direction.xyz;
			}
			else
			{
				float3 offset = light.position.xyz - position;
				float distance = length(offset);
				if (distance > light.direction.w)
				{
					continue;
				}
				toLight = distance > 0 ? offset / distance : float3(0, 0, 0);
				float divisor = light.attenuation.x + light.attenuation.y * distance + light.attenuation.z * distance * distance;
				attenuation = divisor > 0 ? 1 / divisor : 1;
				if (type == 2)
				{
					float rho = dot(-light.direction.xyz, toLight);
					if (rho <= light.spot.y)
					{
						attenuation = 0;
					}
					else if (rho <= light.spot.x)
					{
						attenuation *= pow(abs((rho - light.spot.y) / (light.spot.x - light.spot.y)), light.attenuation.w);
					}
				}
			}

			float lambert = dot(normal, toLight);
			ambientSum += light.ambient.rgb * attenuation;
			if (lambert > 0)
			{
				diffuseSum += light.diffuse.rgb * lambert * attenuation;
				if ((lightingFlags & 2) != 0)
				{
					float3 halfway = normalize(toLight + eye);
					float highlight = dot(normal, halfway);
					if (highlight > 0)
					{
						specularSum += light.specular.rgb * pow(abs(highlight), materialPower) * attenuation;
					}
				}
			}
		}

		diffuse = float4(saturate(sourceEmissive.rgb + sourceAmbient.rgb * (globalAmbient.rgb + ambientSum) + sourceDiffuse.rgb * diffuseSum), saturate(sourceDiffuse.a));
		specular = float4(saturate(sourceSpecular.rgb * specularSum), saturate(sourceSpecular.a));
	}
	output.diffuse = diffuse;
	output.specular = specular;

	// Vertex fog (when there is no table fog): from view space depth or distance.
	output.fog = 1;
	if (fogModes.x != 0 && fogModes.y == 0 && fogModes.z != 0)
	{
		output.fog = FogFactor(fogModes.z, fogModes.w != 0 ? length(position) : abs(position.z));
	}
	output.fogDepth = vertexFlags.w != 0 ? clip.w : clip.z / clip.w;

	// Texture coordinates: a set of the vertex or one made in view space, then the transform.
	float3 reflected = reflect((lightingFlags & 4) != 0 ? normalize(position) : float3(0, 0, 1), normal);
	[unroll]
	for (uint stage = 0; stage < STAGES; stage++)
	{
		uint index = stages[stage].setup.y;
		uint generation = index >> 16;
		uint set = min(index & 0xFFFF, STAGES - 1);
		float4 coordinates;
		if (generation == TCI_CAMERASPACENORMAL)
		{
			coordinates = float4(normal, 1);
		}
		else if (generation == TCI_CAMERASPACEPOSITION)
		{
			coordinates = float4(position, 1);
		}
		else if (generation == TCI_CAMERASPACEREFLECTIONVECTOR)
		{
			coordinates = float4(reflected, 1);
		}
		else
		{
			coordinates = Extend(input.textures[set], TextureSize(set));
		}
		uint count = stages[stage].setup.z & 0xFF;
		if (count != 0)
		{
			coordinates = mul(coordinates, stages[stage].transform);
		}
		output.textures[stage] = coordinates;
	}
	return output;
}

float4 Argument(uint argument, float4 current, float4 diffuse, float4 specular, float4 texel, float4 temp)
{
	float4 value;
	switch (argument & 0xF)
	{
	case ARGUMENT_DIFFUSE:
		value = diffuse;
		break;
	case ARGUMENT_CURRENT:
		value = current;
		break;
	case ARGUMENT_TEXTURE:
		value = texel;
		break;
	case ARGUMENT_TFACTOR:
		value = textureFactor;
		break;
	case ARGUMENT_SPECULAR:
		value = specular;
		break;
	case ARGUMENT_TEMP:
		value = temp;
		break;
	default:
		value = float4(1, 1, 1, 1);
		break;
	}
	if ((argument & ARGUMENT_COMPLEMENT) != 0)
	{
		value = 1 - value;
	}
	if ((argument & ARGUMENT_ALPHAREPLICATE) != 0)
	{
		value = value.aaaa;
	}
	return value;
}

// A D3DTEXTUREOP on all four channels; the caller keeps the colour or the alpha of it.
float4 Operation(uint operation, float4 argument0, float4 argument1, float4 argument2, float4 current, float4 diffuse, float4 texel)
{
	switch (operation)
	{
	case 2:		// SELECTARG1
		return argument1;
	case 3:		// SELECTARG2
		return argument2;
	case 4:		// MODULATE
		return argument1 * argument2;
	case 5:		// MODULATE2X
		return argument1 * argument2 * 2;
	case 6:		// MODULATE4X
		return argument1 * argument2 * 4;
	case 7:		// ADD
		return argument1 + argument2;
	case 8:		// ADDSIGNED
		return argument1 + argument2 - 0.5;
	case 9:		// ADDSIGNED2X
		return (argument1 + argument2 - 0.5) * 2;
	case 10:	// SUBTRACT
		return argument1 - argument2;
	case 11:	// ADDSMOOTH
		return argument1 + argument2 - argument1 * argument2;
	case 12:	// BLENDDIFFUSEALPHA
		return lerp(argument2, argument1, diffuse.a);
	case 13:	// BLENDTEXTUREALPHA
		return lerp(argument2, argument1, texel.a);
	case 14:	// BLENDFACTORALPHA
		return lerp(argument2, argument1, textureFactor.a);
	case 15:	// BLENDTEXTUREALPHAPM
		return argument1 + argument2 * (1 - texel.a);
	case 16:	// BLENDCURRENTALPHA
		return lerp(argument2, argument1, current.a);
	case 18:	// MODULATEALPHA_ADDCOLOR
		return argument1 + argument1.a * argument2;
	case 19:	// MODULATECOLOR_ADDALPHA
		return argument1 * argument2 + argument1.a;
	case 20:	// MODULATEINVALPHA_ADDCOLOR
		return (1 - argument1.a) * argument2 + argument1;
	case 21:	// MODULATEINVCOLOR_ADDALPHA
		return (1 - argument1) * argument2 + argument1.a;
	case 24:	// DOTPRODUCT3
		return saturate(dot((argument1.rgb - 0.5) * 2, (argument2.rgb - 0.5) * 2)).xxxx;
	case 25:	// MULTIPLYADD
		return argument0 + argument1 * argument2;
	case 26:	// LERP
		return lerp(argument2, argument1, argument0);
	default:	// PREMODULATE and the bump mapping operations: the first argument
		return argument1;
	}
}

bool AlphaPasses(uint function, uint alpha, uint reference)
{
	switch (function)
	{
	case 1:
		return false;
	case 2:
		return alpha < reference;
	case 3:
		return alpha == reference;
	case 4:
		return alpha <= reference;
	case 5:
		return alpha > reference;
	case 6:
		return alpha != reference;
	case 7:
		return alpha >= reference;
	default:
		return true;
	}
}

float4 PixelMain(PixelInput input) : SV_Target
{
	float4 diffuse = input.diffuse;
	float4 specular = input.specular;
	float4 current = diffuse;
	float4 temp = 0;

	[unroll]
	for (uint stage = 0; stage < STAGES; stage++)
	{
		StageData data = stages[stage];
		if (data.color.x == 1)
		{
			break;
		}

		float4 texel = noTexture;
		float4 coordinates = input.textures[stage];
		if ((data.setup.z & 0x100) != 0)
		{
			uint count = clamp(data.setup.z & 0xFF, 1, 4);
			coordinates /= coordinates[count - 1];
		}
		if (data.setup.w == 1)
		{
			texel = textures2D[stage].Sample(samplers[stage], coordinates.xy);
		}
		else if (data.setup.w == 2)
		{
			texel = texturesCube[stage].Sample(samplers[stage], coordinates.xyz);
		}

		float4 colorResult = Operation(data.color.x,
			Argument(data.color.w, current, diffuse, specular, texel, temp),
			Argument(data.color.y, current, diffuse, specular, texel, temp),
			Argument(data.color.z, current, diffuse, specular, texel, temp),
			current, diffuse, texel);
		float alphaResult = current.a;
		if (data.color.x == 24)
		{
			alphaResult = colorResult.a;
		}
		else if (data.alpha.x != 1)
		{
			alphaResult = Operation(data.alpha.x,
				Argument(data.alpha.w, current, diffuse, specular, texel, temp),
				Argument(data.alpha.y, current, diffuse, specular, texel, temp),
				Argument(data.alpha.z, current, diffuse, specular, texel, temp),
				current, diffuse, texel).a;
		}
		float4 result = saturate(float4(colorResult.rgb, alphaResult));
		if (data.setup.x == ARGUMENT_TEMP)
		{
			temp = result;
		}
		else
		{
			current = result;
		}
	}

	float4 color = current;
	if (pixelFlags.w != 0)
	{
		color.rgb = saturate(color.rgb + specular.rgb);
	}
	if (pixelFlags.x != 0 && !AlphaPasses(pixelFlags.y, (uint)round(color.a * 255), pixelFlags.z & 0xFF))
	{
		discard;
	}
	if (fogModes.x != 0)
	{
		float fog = fogModes.y != 0 ? FogFactor(fogModes.y, input.fogDepth) : input.fog;
		color.rgb = lerp(fogColor.rgb, color.rgb, fog);
	}
	return color;
}
