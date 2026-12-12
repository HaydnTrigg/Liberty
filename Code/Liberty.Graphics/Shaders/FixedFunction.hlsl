#define STAGES 8
#define LIGHTS 8

#define FVF_POSITION 0xE
#define FVF_XYZRHW 0x4
#define FVF_NORMAL 0x10
#define FVF_DIFFUSE 0x40
#define FVF_SPECULAR 0x80

#define ARGUMENT_DIFFUSE 0
#define ARGUMENT_CURRENT 1
#define ARGUMENT_TEXTURE 2
#define ARGUMENT_TFACTOR 3
#define ARGUMENT_SPECULAR 4
#define ARGUMENT_TEMP 5
#define ARGUMENT_COMPLEMENT 0x10
#define ARGUMENT_ALPHAREPLICATE 0x20

#define TCI_PASSTHRU 0
#define TCI_CAMERASPACENORMAL 1
#define TCI_CAMERASPACEPOSITION 2
#define TCI_CAMERASPACEREFLECTIONVECTOR 3

#define LIGHTING_ENABLE 1
#define LIGHTING_SPECULAR 2
#define LIGHTING_LOCAL_VIEWER 4
#define LIGHTING_NORMALIZE_NORMALS 8
#define LIGHTING_COLOR_VERTEX 16

#define MATERIAL_SOURCE_COLOR1 1
#define MATERIAL_SOURCE_COLOR2 2

#define LIGHT_SPOT 2
#define LIGHT_DIRECTIONAL 3

#define FOG_EXP 1
#define FOG_EXP2 2
#define FOG_LINEAR 3

#define TEXTURE_2D 1
#define TEXTURE_CUBE 2

#define TRANSFORM_COUNT_MASK 0xFF
#define TRANSFORM_PROJECTED 0x100

#define TOP_DISABLE 1
#define TOP_SELECTARG1 2
#define TOP_SELECTARG2 3
#define TOP_MODULATE 4
#define TOP_MODULATE2X 5
#define TOP_MODULATE4X 6
#define TOP_ADD 7
#define TOP_ADDSIGNED 8
#define TOP_ADDSIGNED2X 9
#define TOP_SUBTRACT 10
#define TOP_ADDSMOOTH 11
#define TOP_BLENDDIFFUSEALPHA 12
#define TOP_BLENDTEXTUREALPHA 13
#define TOP_BLENDFACTORALPHA 14
#define TOP_BLENDTEXTUREALPHAPM 15
#define TOP_BLENDCURRENTALPHA 16
#define TOP_MODULATEALPHA_ADDCOLOR 18
#define TOP_MODULATECOLOR_ADDALPHA 19
#define TOP_MODULATEINVALPHA_ADDCOLOR 20
#define TOP_MODULATEINVCOLOR_ADDALPHA 21
#define TOP_DOTPRODUCT3 24
#define TOP_MULTIPLYADD 25
#define TOP_LERP 26

#define CMP_NEVER 1
#define CMP_LESS 2
#define CMP_EQUAL 3
#define CMP_LESSEQUAL 4
#define CMP_GREATER 5
#define CMP_NOTEQUAL 6
#define CMP_GREATEREQUAL 7

struct WorldTransform
{
	row_major float4x4 worldView;
	row_major float4x4 normal;
};

cbuffer Transforms : register(b0)
{
	row_major float4x4 projection;
	WorldTransform world;
};

struct LightData
{
	float4 position;
	float4 direction;
	float4 diffuse;
	float4 specular;
	float4 ambient;
	float4 attenuation;
	float4 spot;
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
	uint lightingFlags;
	uint materialSources;
};

struct StageData
{
	uint colorOperation;
	uint colorArgument1;
	uint colorArgument2;
	uint colorArgument0;
	uint alphaOperation;
	uint alphaArgument1;
	uint alphaArgument2;
	uint alphaArgument0;
	uint resultArgument;
	uint coordinateIndex;
	uint transformFlags;
	uint textureKind;
	row_major float4x4 transform;
};

cbuffer Stages : register(b2)
{
	StageData stages[STAGES];
	float4 textureFactor;
	float4 fogColor;
	float4 fogParameters;
	uint fogEnable;
	uint fogTableMode;
	uint fogVertexMode;
	uint rangeFog;
	uint alphaTest;
	uint alphaFunction;
	uint alphaReference;
	uint specularEnable;
	float4 noTexture;
};

cbuffer Draw : register(b3)
{
	uint4 textureSizes[2];
	float4 screen;
	float4 depthRange;
	uint vertexFormat;
	uint fogFromW;
};

Texture2D textures2D[STAGES] : register(t0);
TextureCube texturesCube[STAGES] : register(t8);
SamplerState samplers[STAGES] : register(s0);

struct VertexInput
{
	float4 position : POSITION;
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
	float fog : FOG;
	float fogDepth : DEPTH;
};

uint TextureSize(uint set)
{
	return textureSizes[set >> 2][set & 3];
}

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

float4 MaterialColor(uint source, float4 material, float4 diffuse, float4 specular, uint fvf)
{
	if ((lightingFlags & LIGHTING_COLOR_VERTEX) != 0)
	{
		if (source == MATERIAL_SOURCE_COLOR1 && (fvf & FVF_DIFFUSE) != 0)
		{
			return diffuse;
		}
		if (source == MATERIAL_SOURCE_COLOR2 && (fvf & FVF_SPECULAR) != 0)
		{
			return specular;
		}
	}
	return material;
}

float FogFactor(uint mode, float depth)
{
	if (mode == FOG_LINEAR)
	{
		return saturate((fogParameters.y - depth) / (fogParameters.y - fogParameters.x));
	}
	if (mode == FOG_EXP)
	{
		return saturate(exp(-fogParameters.z * depth));
	}
	if (mode == FOG_EXP2)
	{
		float value = fogParameters.z * depth;
		return saturate(exp(-value * value));
	}
	return 1;
}

PixelInput VertexMain(VertexInput input)
{
	PixelInput output = (PixelInput)0;
	uint fvf = vertexFormat;
	float4 diffuse = (fvf & FVF_DIFFUSE) != 0 ? input.diffuse.bgra : float4(1, 1, 1, 1);
	float4 specular = (fvf & FVF_SPECULAR) != 0 ? input.specular.bgra : float4(0, 0, 0, 0);
	float3 position = 0;
	float3 normal = 0;

	if ((fvf & FVF_POSITION) == FVF_XYZRHW)
	{

		float4 screenPosition = input.position;
		float w = screenPosition.w != 0 ? 1 / screenPosition.w : 1;
		float x = (screenPosition.x - screen.x) / screen.z * 2 - 1;
		float y = 1 - (screenPosition.y - screen.y) / screen.w * 2;
		float z = depthRange.y != depthRange.x ? (screenPosition.z - depthRange.x) / (depthRange.y - depthRange.x) : screenPosition.z;
		output.position = float4(x * w, y * w, z * w, w);
		output.diffuse = diffuse;
		output.specular = specular;
		output.fog = fogEnable != 0 && fogTableMode == 0 ? specular.a : 1;
		output.fogDepth = fogFromW != 0 ? w : z;
		[unroll]
		for (uint passed = 0; passed < STAGES; passed++)
		{
			output.textures[passed] = Extend(input.textures[passed], TextureSize(passed));
		}
		return output;
	}

	position = mul(float4(input.position.xyz, 1), world.worldView).xyz;
	normal = mul(input.normal, (float3x3)world.normal);
	if ((lightingFlags & LIGHTING_NORMALIZE_NORMALS) != 0 && dot(normal, normal) > 0)
	{
		normal = normalize(normal);
	}

	float4 clip = mul(float4(position, 1), projection);
	output.position = clip;


	if ((lightingFlags & LIGHTING_ENABLE) != 0)
	{
		float4 sourceDiffuse = MaterialColor(materialSources & 3, materialDiffuse, diffuse, specular, fvf);
		float4 sourceAmbient = MaterialColor((materialSources >> 2) & 3, materialAmbient, diffuse, specular, fvf);
		float4 sourceSpecular = MaterialColor((materialSources >> 4) & 3, materialSpecular, diffuse, specular, fvf);
		float4 sourceEmissive = MaterialColor((materialSources >> 6) & 3, materialEmissive, diffuse, specular, fvf);
		float3 ambientSum = 0;
		float3 diffuseSum = 0;
		float3 specularSum = 0;
		float3 eye = (lightingFlags & LIGHTING_LOCAL_VIEWER) != 0 ? -normalize(position) : float3(0, 0, -1);

		for (uint index = 0; index < lightCount; index++)
		{
			LightData light = lights[index];
			uint type = (uint)light.position.w;
			float3 toLight;
			float attenuation = 1;
			if (type == LIGHT_DIRECTIONAL)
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
				if (type == LIGHT_SPOT)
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
				if ((lightingFlags & LIGHTING_SPECULAR) != 0)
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


	output.fog = 1;
	if (fogEnable != 0 && fogTableMode == 0 && fogVertexMode != 0)
	{
		output.fog = FogFactor(fogVertexMode, rangeFog != 0 ? length(position) : abs(position.z));
	}
	output.fogDepth = fogFromW != 0 ? clip.w : clip.z / clip.w;


	float3 reflected = reflect((lightingFlags & LIGHTING_LOCAL_VIEWER) != 0 ? normalize(position) : float3(0, 0, 1), normal);
	[unroll]
	for (uint stage = 0; stage < STAGES; stage++)
	{
		uint index = stages[stage].coordinateIndex;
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
		uint count = stages[stage].transformFlags & TRANSFORM_COUNT_MASK;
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

float4 Operation(uint operation, float4 argument0, float4 argument1, float4 argument2, float4 current, float4 diffuse, float4 texel)
{
	switch (operation)
	{
	case TOP_SELECTARG1:
		return argument1;
	case TOP_SELECTARG2:
		return argument2;
	case TOP_MODULATE:
		return argument1 * argument2;
	case TOP_MODULATE2X:
		return argument1 * argument2 * 2;
	case TOP_MODULATE4X:
		return argument1 * argument2 * 4;
	case TOP_ADD:
		return argument1 + argument2;
	case TOP_ADDSIGNED:
		return argument1 + argument2 - 0.5;
	case TOP_ADDSIGNED2X:
		return (argument1 + argument2 - 0.5) * 2;
	case TOP_SUBTRACT:
		return argument1 - argument2;
	case TOP_ADDSMOOTH:
		return argument1 + argument2 - argument1 * argument2;
	case TOP_BLENDDIFFUSEALPHA:
		return lerp(argument2, argument1, diffuse.a);
	case TOP_BLENDTEXTUREALPHA:
		return lerp(argument2, argument1, texel.a);
	case TOP_BLENDFACTORALPHA:
		return lerp(argument2, argument1, textureFactor.a);
	case TOP_BLENDTEXTUREALPHAPM:
		return argument1 + argument2 * (1 - texel.a);
	case TOP_BLENDCURRENTALPHA:
		return lerp(argument2, argument1, current.a);
	case TOP_MODULATEALPHA_ADDCOLOR:
		return argument1 + argument1.a * argument2;
	case TOP_MODULATECOLOR_ADDALPHA:
		return argument1 * argument2 + argument1.a;
	case TOP_MODULATEINVALPHA_ADDCOLOR:
		return (1 - argument1.a) * argument2 + argument1;
	case TOP_MODULATEINVCOLOR_ADDALPHA:
		return (1 - argument1) * argument2 + argument1.a;
	case TOP_DOTPRODUCT3:
		return saturate(dot((argument1.rgb - 0.5) * 2, (argument2.rgb - 0.5) * 2)).xxxx;
	case TOP_MULTIPLYADD:
		return argument0 + argument1 * argument2;
	case TOP_LERP:
		return lerp(argument2, argument1, argument0);
	default:
		return argument1;
	}
}

bool AlphaPasses(uint function, uint alpha, uint reference)
{
	switch (function)
	{
	case CMP_NEVER:
		return false;
	case CMP_LESS:
		return alpha < reference;
	case CMP_EQUAL:
		return alpha == reference;
	case CMP_LESSEQUAL:
		return alpha <= reference;
	case CMP_GREATER:
		return alpha > reference;
	case CMP_NOTEQUAL:
		return alpha != reference;
	case CMP_GREATEREQUAL:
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
		if (data.colorOperation == TOP_DISABLE)
		{
			break;
		}

		float4 texel = noTexture;
		float4 coordinates = input.textures[stage];
		if ((data.transformFlags & TRANSFORM_PROJECTED) != 0)
		{
			uint count = clamp(data.transformFlags & TRANSFORM_COUNT_MASK, 1, 4);
			coordinates /= coordinates[count - 1];
		}
		if (data.textureKind == TEXTURE_2D)
		{
			texel = textures2D[stage].Sample(samplers[stage], coordinates.xy);
		}
		else if (data.textureKind == TEXTURE_CUBE)
		{
			texel = texturesCube[stage].Sample(samplers[stage], coordinates.xyz);
		}

		float4 colorResult = Operation(data.colorOperation,
			Argument(data.colorArgument0, current, diffuse, specular, texel, temp),
			Argument(data.colorArgument1, current, diffuse, specular, texel, temp),
			Argument(data.colorArgument2, current, diffuse, specular, texel, temp),
			current, diffuse, texel);
		float alphaResult = current.a;
		if (data.colorOperation == TOP_DOTPRODUCT3)
		{
			alphaResult = colorResult.a;
		}
		else if (data.alphaOperation != TOP_DISABLE)
		{
			alphaResult = Operation(data.alphaOperation,
				Argument(data.alphaArgument0, current, diffuse, specular, texel, temp),
				Argument(data.alphaArgument1, current, diffuse, specular, texel, temp),
				Argument(data.alphaArgument2, current, diffuse, specular, texel, temp),
				current, diffuse, texel).a;
		}
		float4 result = saturate(float4(colorResult.rgb, alphaResult));
		if (data.resultArgument == ARGUMENT_TEMP)
		{
			temp = result;
		}
		else
		{
			current = result;
		}
	}

	float4 color = current;
	if (specularEnable != 0)
	{
		color.rgb = saturate(color.rgb + specular.rgb);
	}
	if (alphaTest != 0 && !AlphaPasses(alphaFunction, (uint)round(color.a * 255), alphaReference & 0xFF))
	{
		discard;
	}
	if (fogEnable != 0)
	{
		float fog = fogTableMode != 0 ? FogFactor(fogTableMode, input.fogDepth) : input.fog;
		color.rgb = lerp(fogColor.rgb, color.rgb, fog);
	}
	return color;
}
