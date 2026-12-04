#include "DeformablePartArchetype.h"

#include "DeformablePart.h"
#include "EyeMaterial.h"	// CLSID_EyeMaterial
#include "Skeleton.h"

#include <ReadFile/FileSys_Utility.h>	// read_type

#include <RendComp/ICamera.h>

/*
 * DeformablePartArchetype.cpp
 *
 * deformable2.dll - the skinned mesh of a deformable part: loading of a .dfm
 * mesh, the skinning into the vertex buffer of a part and the rendering of
 * the face groups.
 *
 * Unlike the shipped loader this one does not trust the arrays of a file to
 * fit each other and the skeleton: what is missing counts as zero, and a mesh
 * that refers to bones the skeleton does not have is refused. (The shipped
 * code reads and writes past its arrays in these cases.)
 */

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// Reads the child 'name' of 'file' as an array of 'Type'. Leaves the array
// empty and returns false when there is no such child or it cannot be read.
template <class Type>
static bool read_array(IFileSystem* file, const char* name, std::vector<Type>& out)
{
	out.clear();

	DAFILEDESC desc(name);
	HANDLE h = file->OpenChild(&desc);
	if (h == INVALID_HANDLE_VALUE)
	{
		return false;
	}

	bool result = true;
	U32 count = file->GetFileSize(h) / sizeof(Type);
	if (count)
	{
		DWORD bytes_read = 0;
		out.resize(count);
		if (!file->ReadFile(h, out.data(), count * sizeof(Type), &bytes_read, NULL) || bytes_read != count * sizeof(Type))
		{
			out.clear();
			result = false;
		}
	}

	file->CloseHandle(h);
	return result;
}

// Turns a triangle strip into a list, leaving out the degenerate triangles.
static void strip_to_list(const std::vector<U16>& strip, std::vector<U16>& list)
{
	list.clear();

	for (size_t i = 0; i + 2 < strip.size(); i++)
	{
		if (strip[i] != strip[i + 1] && strip[i + 1] != strip[i + 2] && strip[i + 2] != strip[i])
		{
			list.push_back(strip[i]);
			if (i & 1)
			{
				list.push_back(strip[i + 2]);
				list.push_back(strip[i + 1]);
			}
			else
			{
				list.push_back(strip[i + 1]);
				list.push_back(strip[i + 2]);
			}
		}
	}
}

// Makes the indices relative to the lowest one.
static void rebase_indices(std::vector<U16>& indices, U32* min_vertex, U32* max_vertex)
{
	*min_vertex = indices[0];
	*max_vertex = indices[0];

	for (U16 index : indices)
	{
		if (index < *min_vertex)
		{
			*min_vertex = index;
		}
		else if (index > *max_vertex)
		{
			*max_vertex = index;
		}
	}

	for (U16& index : indices)
	{
		index -= (U16)*min_vertex;
	}
}

// dst = s * src
static void scale(Transform& dst, const Transform& src, float s)
{
	float* d = (float*)&dst;
	const float* m = (const float*)&src;

	for (int i = 0; i < 12; i++)
	{
		d[i] = s * m[i];
	}
}

// dst += s * src
static void add_scaled(Transform& dst, const Transform& src, float s)
{
	float* d = (float*)&dst;
	const float* m = (const float*)&src;

	for (int i = 0; i < 12; i++)
	{
		d[i] += s * m[i];
	}
}

static void rotate_translate(Vector& dst, const Transform& t, const Vector& v)
{
	dst.x = t.d[0][0] * v.x + t.d[0][1] * v.y + t.d[0][2] * v.z + t.translation.x;
	dst.y = t.d[1][0] * v.x + t.d[1][1] * v.y + t.d[1][2] * v.z + t.translation.y;
	dst.z = t.d[2][0] * v.x + t.d[2][1] * v.y + t.d[2][2] * v.z + t.translation.z;
}

static void rotate(Vector& dst, const Transform& t, const Vector& v)
{
	dst.x = t.d[0][0] * v.x + t.d[0][1] * v.y + t.d[0][2] * v.z;
	dst.y = t.d[1][0] * v.x + t.d[1][1] * v.y + t.d[1][2] * v.z;
	dst.z = t.d[2][0] * v.x + t.d[2][1] * v.y + t.d[2][2] * v.z;
}

// TODO: refactor - replace with a regular inverse square root (1.0f /
// sqrtf(x)), together with Common's copy in <Common/FastInvSqrt.h>.
// 1 / sqrt(x), one Newton-Raphson step.
static inline float fast_inv_sqrt(float x)
{
	S32 i;
	float y;

	memcpy(&i, &x, sizeof(i));
	i = 0x5F3759DF - (i >> 1);
	memcpy(&y, &i, sizeof(y));

	return (1.5f - y * y * x * 0.5f) * y;
}

// A sphere around some points (Ritter's method, with the box of the points
// as the first guess). Returns false when there are none.
static bool compute_bounding_sphere(const Vector* Ps, U32 count, Vector& center, float& radius)
{
	const Vector* P;
	U32 i;

	center.zero();
	radius = 0.0f;

	bool valid = (count != 0);
	if (valid)
	{
		U32 min_xi = 0, max_xi = 0;
		U32 min_yi = 0, max_yi = 0;
		U32 min_zi = 0, max_zi = 0;

		// initial guess
		//
		for (i = 1; i < count; i++)
		{
			if (Ps[i].x < Ps[min_xi].x)
			{
				min_xi = i;
			}
			else if (Ps[i].x > Ps[max_xi].x)
			{
				max_xi = i;
			}

			if (Ps[i].y < Ps[min_yi].y)
			{
				min_yi = i;
			}
			else if (Ps[i].y > Ps[max_yi].y)
			{
				max_yi = i;
			}

			if (Ps[i].z < Ps[min_zi].z)
			{
				min_zi = i;
			}
			else if (Ps[i].z > Ps[max_zi].z)
			{
				max_zi = i;
			}
		}

		float dx = Ps[max_xi].x - Ps[min_xi].x;
		float dy = Ps[max_yi].y - Ps[min_yi].y;
		float dz = Ps[max_zi].z - Ps[min_zi].z;

		center = 0.5f * Vector(Ps[min_xi].x + Ps[max_xi].x, Ps[max_yi].y + Ps[min_yi].y, Ps[max_zi].z + Ps[min_zi].z);
		radius = 0.5f * __max(__max(dx, dy), dz);
		float rad_sq = radius * radius;

		// refine guess
		//
		for (P = Ps, i = 0; i < count; i++, P++)
		{
			Vector delta = *P - center;
			float old_sq = dot_product(delta, delta);
			if (old_sq > rad_sq)
			{
				//
				// Point is outside current bounding sphere, need to update.
				//
				float old = (float)sqrt(old_sq);
				radius = 0.5f * (radius + old);
				rad_sq = radius * radius;
				float offset = old - radius;
				center = (radius * center + offset * *P) / old;
			}
		}
	}

	return valid;
}

//--------------------------------------------------------------------------//
// Loading
//--------------------------------------------------------------------------//

DeformablePartArchetype::DeformablePartArchetype(const char* name) :
	DeformableMesh(name),
	num_skinned_points(0),
	num_skinned_bones(0),
	num_rendered(0),
	dynamic(false),
	sphere_valid(false),
	sphere_center(0, 0, 0),
	sphere_radius(0)
{
}

bool DeformablePartArchetype::load_face_groups(IFileSystem* file)
{
	if (!file->SetCurrentDirectory("Face_groups"))
	{
		return false;
	}

	U32 count = 0;
	read_type<U32>(file, "Count", &count);

	WIN32_FIND_DATA found;
	HANDLE search;

	if (count && (search = file->FindFirstFile("Group*", &found)) != INVALID_HANDLE_VALUE)
	{
		// A group that cannot be loaded stays in the list, without anything
		// to draw.
		do
		{
			face_groups.emplace_back();
			DfmFaceGroup& group = face_groups.back();

			COMPTR<IFileSystem> group_file;
			DAFILEDESC desc(found.cFileName);
			desc.hFindFirst = search;

			std::vector<char> material_name;

			if (FAILED(file->CreateInstance(&desc, group_file)))
			{
				GENERAL_WARNING(TEMPSTR("couldnt open dfm face group"));
			}
			else if (read_array(group_file, "Material_name", material_name) && material_name.size())
			{
				material_name.push_back(0);

				CRCString id;
				id.pString = material_name.data();
				id.CRC = DACOM_CRC::GetCRC32(material_name.data());

				if (FAILED(MATLIB->find_material(&id, group.material)))
				{
					// (The shipped build does not know either name any more and
					// prints "???" and nothing.)
					GENERAL_WARNING(TEMPSTR("couldnt find material %s for %s", material_name.data(), name.c_str()));
				}
				else
				{
					std::vector<U16> strip;
					read_array(group_file, "Tristrip_indices", strip);
					if (strip.size())
					{
						strip_to_list(strip, group.indices);
					}
					else
					{
						read_array(group_file, "Face_indices", group.indices);
					}

					group.primitive_type = D3DPT_TRIANGLELIST;
					if (group.indices.size())
					{
						rebase_indices(group.indices, &group.min_vertex, &group.max_vertex);
					}
				}
			}
		} while (face_groups.size() < count && file->FindNextFile(search, &found));

		file->FindClose(search);
	}

	file->SetCurrentDirectory("..");

	return true;
}

bool DeformablePartArchetype::load_geometry(IFileSystem* file)
{
	if (!file->SetCurrentDirectory("Geometry"))
	{
		return false;
	}

	read_array(file, "Point_indices", point_indices);

	{
		std::vector<Vector> positions, normals;
		read_array(file, "Points", positions);
		read_array(file, "Vertex_normals", normals);
		normals.resize(positions.size(), Vector(0, 0, 0));

		points.resize(positions.size());
		for (size_t i = 0; i < points.size(); i++)
		{
			points[i].position = positions[i];
			points[i].normal = normals[i];
		}
	}

	read_array(file, "UV0_indices", uv_indices);
	read_array(file, "UV0", uvs);

	{
		std::vector<S32> counts, ids;
		std::vector<float> chain;
		read_array(file, "Point_bone_count", counts);
		read_array(file, "Bone_id_chain", ids);
		read_array(file, "Bone_weight_chain", chain);
		counts.resize(points.size(), 0);
		chain.resize(ids.size(), 0.0f);

		weights.resize(ids.size());
		for (size_t i = 0; i < weights.size(); i++)
		{
			weights[i].bone = ids[i];
			weights[i].weight = chain[i];
		}

		// The chains of the points follow each other in the weights.
		U32 first = 0;
		point_bones.resize(points.size());
		for (size_t i = 0; i < point_bones.size(); i++)
		{
			U32 left = (U32)weights.size() - first;
			U32 n = (counts[i] > 0) ? (U32)counts[i] : 0;
			if (n > left)
			{
				n = left;
			}

			point_bones[i].count = (S32)n;
			point_bones[i].first = first;
			first += n;
		}
	}

	file->SetCurrentDirectory("..");

	return true;
}

bool DeformablePartArchetype::load_uv_bones(IFileSystem* file)
{
	if (!file->SetCurrentDirectory("Geometry"))
	{
		return false;
	}

	{
		std::vector<S32> ids, counts;
		std::vector<float> distances, x_scales, y_scales, min_du, max_du, min_dv, max_dv;

		read_array(file, "UV_bone_id", ids);
		read_array(file, "UV_vertex_count", counts);
		read_array(file, "UV_plane_distance", distances);
		read_array(file, "Bone_X_to_U_scale", x_scales);
		read_array(file, "Bone_Y_to_V_scale", y_scales);
		read_array(file, "Min_du", min_du);
		read_array(file, "Max_du", max_du);
		read_array(file, "Min_dv", min_dv);
		read_array(file, "Max_dv", max_dv);

		size_t n = ids.size();
		counts.resize(n, 0);
		distances.resize(n, 0.0f);
		x_scales.resize(n, 0.0f);
		y_scales.resize(n, 0.0f);
		min_du.resize(n, 0.0f);
		max_du.resize(n, 0.0f);
		min_dv.resize(n, 0.0f);
		max_dv.resize(n, 0.0f);

		uv_bones.resize(n);
		for (size_t i = 0; i < n; i++)
		{
			uv_bones[i].bone = ids[i];
			uv_bones[i].num_vertices = counts[i];
			uv_bones[i].plane_distance = distances[i];
			uv_bones[i].x_to_u_scale = x_scales[i];
			uv_bones[i].y_to_v_scale = y_scales[i];
			uv_bones[i].min_du = min_du[i];
			uv_bones[i].max_du = max_du[i];
			uv_bones[i].min_dv = min_dv[i];
			uv_bones[i].max_dv = max_dv[i];
		}
	}

	file->SetCurrentDirectory("..");

	return true;
}

// The face groups with an eye material are driven by the first UV bone.
void DeformablePartArchetype::find_eye_groups(void)
{
	for (DfmFaceGroup& group : face_groups)
	{
		if (group.material)
		{
			if (strcmp(group.material->get_type_name(), CLSID_EyeMaterial) == 0)
			{
				group.uv_bone = 0;
			}
		}
	}
}

void DeformablePartArchetype::build_point_vertices(void)
{
	point_vertices.clear();
	point_vertices.resize(points.size());

	for (U32 v = 0; v < point_indices.size(); v++)
	{
		U32 point = point_indices[v];
		if (point < points.size())
		{
			point_vertices[point].push_back(v);
		}
	}
}

bool DeformablePartArchetype::load(SkeletonInstance* skeleton, IFileSystem* file)
{
	if (!load_face_groups(file))
	{
		return false;
	}

	if (!load_geometry(file))
	{
		return false;
	}

	if (!load_uv_bones(file))
	{
		return false;
	}

	find_eye_groups();
	build_point_vertices();

	// which points every bone moves
	bone_points.resize(skeleton->bones.size());
	for (U32 i = 0; i < points.size(); i++)
	{
		const DfmPointBones& chain = point_bones[i];
		for (S32 j = 0; j < chain.count; j++)
		{
			S32 bone = weights[chain.first + j].bone;
			if (bone < 0 || bone >= (S32)bone_points.size())
			{
				return false;
			}
			bone_points[bone].push_back((U16)i);
		}
	}

	point_changed.assign(points.size(), 0);

	return true;
}

//--------------------------------------------------------------------------//
// DeformableMesh
//--------------------------------------------------------------------------//

U32 DeformablePartArchetype::get_num_indices(void) const
{
	U32 result = 0;
	for (const DfmFaceGroup& group : face_groups)
	{
		result += group.num_indices();
	}
	return result;
}

U32 DeformablePartArchetype::get_num_vertices(void) const
{
	return (U32)point_indices.size();
}

void DeformablePartArchetype::add_statistics(DeformableStatistics* stats) const
{
	stats->num_vertices += get_num_vertices();
	stats->num_indices += get_num_indices();
	stats->num_points += (U32)points.size();
	stats->num_skinned_points += num_skinned_points;
	stats->num_skinned_bones += num_skinned_bones;
	stats->num_rendered += num_rendered;
}

// The sphere around the points as they were loaded.
bool DeformablePartArchetype::get_bounding_sphere(float* radius, Vector* center)
{
	if (!sphere_valid)
	{
		// As shipped: the points are taken for an array of as many positions,
		// so the sphere is the one around the positions and the normals of the
		// first half of the points.
		const Vector* Ps = points.empty() ? NULL : &points[0].position;

		sphere_valid = compute_bounding_sphere(Ps, (U32)points.size(), sphere_center, sphere_radius);
	}

	*center = sphere_center;
	*radius = sphere_radius;

	return true;
}

void DeformablePartArchetype::get_vertex_buffer_desc(VertexBufferDesc* desc)
{
	memset(desc, 0, sizeof(*desc));

	desc->vertex_format = DFM_VERTEX_FORMAT;
	desc->flags = VBD_F_AOS | VBD_F_INDEXED;
	desc->num_vertices = get_num_vertices();

	desc->Ps.data = &points.data()->position;
	desc->Ps.size = sizeof(Vector);
	desc->Ps.stride = sizeof(DfmPoint);
	desc->Ps.indices = point_indices.data();
	desc->Ps.count = (U32)points.size();

	desc->Ns.data = &points.data()->normal;
	desc->Ns.size = sizeof(Vector);
	desc->Ns.stride = sizeof(DfmPoint);
	desc->Ns.indices = point_indices.data();
	desc->Ns.count = (U32)points.size();

	if (uvs.size())
	{
		desc->MCs[0].data = uvs.data();
		desc->MCs[0].size = sizeof(DfmTexCoord);
		desc->MCs[0].stride = sizeof(DfmTexCoord);
		desc->MCs[0].indices = uv_indices.data();
		desc->MCs[0].count = (U32)uvs.size();
	}
}

/*
 * Skins the points that the bones which moved (or every bone, when 'all')
 * have a weight on, and writes them to the vertices that use them.
 */
bool DeformablePartArchetype::fill_vertices(SkeletonInstance* skeleton, DeformableVertexBuffer* vb, bool all)
{
	if (skeleton->bones.size() < bone_points.size())
	{
		return false;
	}

	Transform root_inverse = skeleton->bones[0].transform.get_inverse();

	num_skinned_points = 0;
	num_skinned_bones = 0;

	for (int i = 0; i < skeleton->next_bone && i < (int)bone_points.size(); i++)
	{
		BoneInstance& bone = skeleton->bones[i];
		const std::vector<U16>& moved = bone_points[i];

		if (bone.changed || all)
		{
			bone.changed = false;
			if (moved.size())
			{
				num_skinned_bones++;
				if (!dynamic)
				{
					bone.skin.set_identity();
				}
				else
				{
					bone.update(root_inverse);
					for (U16 p : moved)
					{
						point_changed[p] = 1;
					}
				}
			}
		}
	}

	void* verts = NULL;
	if (!vb->lock(VB, DFM_VERTEX_FORMAT, get_num_vertices(), verts))
	{
		return false;
	}

	if (all)
	{
		// the texture coordinates never change: only the first time
		VertexBufferDesc desc;
		get_vertex_buffer_desc(&desc);
		if (FAILED(VB->copy_vertices(vb->handle, &vb->base_vertex, &desc, 0, get_num_vertices())))
		{
			GENERAL_WARNING("failed to copy deformable verts during update_verts");
			vb->unlock(VB);
			return false;
		}
	}

	for (U32 j = 0; j < points.size(); j++)
	{
		if (point_changed[j])
		{
			point_changed[j] = 0;
			num_skinned_points++;

			const DfmPointBones& chain = point_bones[j];
			const DfmBoneWeight* w = &weights[chain.first];
			const Transform* skin = &skeleton->bone(w[0].bone).skin;
			const DfmPoint& point = points[j];
			DfmPoint out;

			if (chain.count == 1)
			{
				rotate_translate(out.position, *skin, point.position);
				rotate(out.normal, *skin, point.normal);
			}
			else
			{
				// A point follows four bones at most.
				Transform blend(false);
				scale(blend, *skin, w[0].weight);
				switch (chain.count - 1)
				{
				case 3:
					add_scaled(blend, skeleton->bone(w[3].bone).skin, w[3].weight);
				case 2:
					add_scaled(blend, skeleton->bone(w[2].bone).skin, w[2].weight);
				case 1:
					add_scaled(blend, skeleton->bone(w[1].bone).skin, w[1].weight);
				}

				rotate_translate(out.position, blend, point.position);
				rotate(out.normal, blend, point.normal);
				out.normal *= fast_inv_sqrt(out.normal.magnitude_squared());
			}

			for (U32 v : point_vertices[j])
			{
				((DfmVertex*)verts)[v].point = out;
			}
		}
	}

	vb->unlock(VB);

	return true;
}

bool DeformablePartArchetype::fill_indices(DeformableIndexBuffer* ib)
{
	void* data = NULL;

	bool result = ib->lock(IB, get_num_indices(), data);
	if (result)
	{
		U16* dst = (U16*)data;
		for (const DfmFaceGroup& group : face_groups)
		{
			for (U16 index : group.indices)
			{
				*dst++ = (U16)(index + group.min_vertex);
			}
		}

		IB->unlock_ib(ib->handle);
	}

	return result;
}

int DfmFaceGroup::render(MaterialContext* mc, U32 start_index, DfmUVBoneContext* uv)
{
	int result = 0;

	if (indices.size())
	{
		result = max_vertex - min_vertex + 1;

		mc->unknown20 = reinterpret_cast<uintptr_t>(uv);

		material->apply(mc);
		material->render(mc, primitive_type, min_vertex, result, start_index, num_indices(), IM_RF_PREBOUND);
		material->unapply(mc);
	}

	return result;
}

/*
 * Draws the face groups out of the buffers of the part. The vertices are in
 * the space of the root bone.
 */
bool DeformablePartArchetype::render(ICamera* camera, DeformablePart* part)
{
	SkeletonInstance* skeleton = part->skeleton;
	const Transform& root = skeleton->bones[0].transform;
	const Transform& world_to_view = camera->get_inverse_transform();

	U32 viewspace = 1;
	PIPE->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace);
	if (viewspace)
	{
		Transform modelview = world_to_view * root;
		PIPE->set_modelview(modelview);
	}
	else
	{
		// As shipped: the world transform is not that of the root bone.
		PIPE->set_world(Transform());
	}

	MaterialContext mc = {};
	mc.inst_index = skeleton->bones[0].index;
	mc.object_to_world = &root;
	mc.world_to_view = &world_to_view;
	mc.vertex_buffer = &part->vertices;
	mc.index_buffer = &part->indices;
	mc.vertices = NULL;
	mc.indices = NULL;

	DfmUVBoneContext uv;
	uv.uv_bone = NULL;
	uv.bone = NULL;
	uv.num_rendered = 0;

	U32 start_index = 0;
	for (DfmFaceGroup& group : face_groups)
	{
		// A group that a UV bone drives tells its material about the bone.
		bool driven = false;
		if (group.uv_bone >= 0 && group.uv_bone < (S32)uv_bones.size())
		{
			const DfmUVBone& uv_bone = uv_bones[group.uv_bone];
			if (uv_bone.bone >= 0 && uv_bone.bone < (S32)skeleton->bones.size())
			{
				uv.uv_bone = &uv_bone;
				uv.bone = &skeleton->bones[uv_bone.bone];
				driven = true;
			}
		}

		group.render(&mc, start_index, driven ? &uv : NULL);
		start_index += group.num_indices();
	}

	num_rendered = uv.num_rendered;

	return true;
}
