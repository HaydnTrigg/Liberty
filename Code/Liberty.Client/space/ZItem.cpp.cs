
namespace Liberty.Client;
using static Liberty.Client.ZItem_cpp;

public static partial class ZItem
{
    public static void Shutdown()
    {
        zitemList.clear();
        foreach (StdVector<ZItem.Zitem?> list in lists)
        {
            list.clear();
        }
    }
}

public static partial class ZItem
{
    public partial class Zitem
    {
    }
}

public static partial class ZItem
{
    public partial class ZItemList
    {
        public void clear()
        {
            foreach (StdVector<ZItem.Zitem?> list in lists)
            {
                list.clear();
            }
        }

        public void sort()
        {
            foreach (StdVector<ZItem.Zitem?> list in lists)
            {
                Std.sort(list.begin(), list.end(), (ZItem.Zitem? a, ZItem.Zitem? b) =>
                {
                    return a!.distance > b!.distance;
                });
            }
        }

        public void add_list0(ZItem.Zitem? item)
        {
            Add((int)ZItemListIndex.LIST_NEAR, item);
        }

        public void add_list2(ZItem.Zitem? item)
        {
            Add((int)ZItemListIndex.LIST_FAR, item);
        }

        public void add_object(GameObject? @object, EngineCamera? camera)
        {
            Vector offset = @object!.get_position() - camera!.Position;
            float distance = offset.X * offset.X + offset.Y * offset.Y + offset.Z * offset.Z;

            if (distance >= cameraFadeDistance * cameraFadeDistance)
            {
                if (@object.kind == (int)OBJDB_SOLAR && cameraNebulaState != NEBULA_INSIDE)
                {
                    camera.set_clip(camera.ZNear, cameraMaxZFar);
                    ObjectLod lod1 = @object.get_lod(camera, null);
                    camera.set_clip(camera.ZNear, farDistance);
                    if (lod1.visibility >= MIN_VISIBILITY && lod1.level < 2)
                    {
                        float immersion = 0.0f;
                        if (@object.get_zone(ref immersion) == null)
                        {
                            Add((int)ZItemListIndex.LIST_FAR, new ZItemGameObject(distance, @object, lod1.Clone()));
                        }
                    }
                }
                return;
            }

            if (@object.kind == (int)OBJDB_SOLAR && (CSolar.cast(@object)!.type & (OBJ_MOON | OBJ_PLANET | OBJ_SUN)) != 0 &&
                ((Solar)@object).star == null)
            {
                Vector center = default;
                float radius = @object.get_radius(ref center);
                distance -= radius * radius;
            }

            int list = (int)ZItemListIndex.LIST_NEAR;
            if (cameraNebula != null)
            {
                float immersion = 0.0f;
                if (@object.get_zone(ref immersion) != cameraNebula)
                {
                    if (immersion > HIDDEN_IMMERSION)
                    {
                        return;
                    }
                    immersion = 0.0f;
                }
                else if (immersion > 0.0f)
                {
                    list = (int)ZItemListIndex.LIST_NEBULA;
                }

                if (cameraNebulaState == NEBULA_INSIDE)
                {
                    if (immersion <= 0.0f)
                    {
                        return;
                    }
                }
                else if (cameraNebulaState == NEBULA_NONE)
                {
                    if (immersion >= 1.0f)
                    {
                        return;
                    }
                }
                else if (immersion >= 1.0f && distance > cameraNebulaFadeSq)
                {
                    return;
                }
            }

            ObjectLod lod = @object.get_lod(camera, null);
            if (lod.visibility < MIN_VISIBILITY || lod.level >= 2)
            {
                return;
            }

            if (distance < NEAR_DISTANCE_SQUARED)
            {
                list = cameraNebulaState != NEBULA_NONE ? (int)ZItemListIndex.LIST_NEBULA : (int)ZItemListIndex.LIST_NEAR;
            }

            CEqObj? eqobj = CEqObj.cast(@object);
            if (eqobj != null && eqobj.eqobjarch() != null && eqobj.eqobjarch()!.nomad)
            {
                list += (int)ZItemListIndex.LIST_NOMAD;
            }

            Add(list, new ZItemGameObject(distance, @object, lod.Clone()));
        }

        public void add_objects(int kind, EngineCamera? camera)
        {
            for (GameObject? @object = ObjDB_First(kind); @object != null; @object = @object.next)
            {
                add_object(@object, camera);
            }
        }

        public void draw_list(EngineCamera? camera, int list, bool noDepth)
        {
            glPerspectiveCamera(camera);
            foreach (ZItem.Zitem? item in lists[list])
            {
                if (noDepth)
                {
                    SetDepth(false);
                }
                item!.render(camera);
                ClientDALib.MaterialBatcher!.Flush(true);
            }
            if (noDepth)
            {
                SetDepth(true);
            }
        }

        public void draw_far(EngineCamera? camera)
        {
            if (!lists[(int)ZItemListIndex.LIST_FAR].empty())
            {
                SetDepth(false);
                camera!.set_clip(camera.ZNear, cameraMaxZFar);
                draw_list(camera, (int)ZItemListIndex.LIST_FAR, true);
            }
        }

        public void draw(EngineCamera? camera)
        {
            camera!.set_clip(camera.ZNear, farDistance);
            SetDepth(true);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);

            if (cameraNebulaState == NEBULA_NONE)
            {
                if (cameraNebula != null)
                {
                    camera.set_clip(camera.ZNear, cameraMaxZFar);
                    cameraNebula.draw_exterior(camera);
                    camera.set_clip(camera.ZNear, farDistance);
                    draw_list(camera, (int)ZItemListIndex.LIST_NEBULA, false);
                    camera.set_clip(camera.ZNear, cameraMaxZFar);
                    cameraNebula.draw_interior(camera);
                    camera.set_clip(camera.ZNear, farDistance);
                }
                draw_list(camera, (int)ZItemListIndex.LIST_NEAR, false);
                PlanetRing_DrawClouds(camera);
                CliAsteroid_Draw(camera);
                draw_list(camera, (int)ZItemListIndex.LIST_NOMAD, false);
                return;
            }

            draw_list(camera, (int)ZItemListIndex.LIST_NEAR, false);
            draw_list(camera, (int)ZItemListIndex.LIST_NOMAD, false);
            if (cameraNebulaState == NEBULA_NEAR)
            {
                camera.set_clip(camera.ZNear, cameraMaxZFar);
                cameraNebula!.draw_exterior(camera);
                camera.set_clip(camera.ZNear, farDistance);
            }
            cameraNebula!.draw_fog(camera);

            foreach (StarEffects.Star? star in StarEffects_GetStars()!)
            {
                float size = cameraNebula.get_sun_burnthrough_scaler();
                float alpha = cameraNebula.get_sun_burnthrough_intensity() * cameraNebula.get_fog_amount();
                star!.draw_parts(camera, alpha, size);
            }

            if (cameraNebulaState == NEBULA_NEAR)
            {
                camera.set_clip(camera.ZNear, cameraMaxZFar);
                cameraNebula.draw_interior(camera);
                camera.set_clip(camera.ZNear, farDistance);
            }
            draw_list(camera, (int)ZItemListIndex.LIST_NEBULA, false);
            cameraNebula.draw_zone_shell(camera);
            CliAsteroid_Draw(camera);
            draw_list(camera, (int)ZItemListIndex.LIST_NOMAD_NEBULA, false);
            cameraNebula.draw_clouds(camera);
        }
    }
}

internal static partial class ZItem_cpp
{
    public enum ZItemListIndex
    {
        LIST_NEAR = 0,
        LIST_NEBULA = 1,
        LIST_FAR = 2,
        LIST_NOMAD = 3,
        LIST_NOMAD_NEBULA = 4,
        LIST_COUNT = 5,
    }

    internal const float HIDDEN_IMMERSION = 0.25f;
    internal const float NEAR_DISTANCE_SQUARED = (float)(200.0f * 200.0f);
    internal const ushort MIN_VISIBILITY = 3;

    internal static Heap? Heap16_heap;

    internal static Heap Heap16()
    {
        Heap16_heap ??= new Heap(16, -1);
        return Heap16_heap;
    }

    internal static Heap? Heap12_heap;

    internal static Heap Heap12()
    {
        Heap12_heap ??= new Heap(12, -1);
        return Heap12_heap;
    }

    internal static StdVector<ZItem.Zitem?>[] lists = Arrays.New((int)ZItemListIndex.LIST_COUNT, () => new StdVector<ZItem.Zitem?>());

    internal static void Add(int list, ZItem.Zitem? item)
    {
        lists[list].push_back(item);
    }

    internal static void SetDepth(bool on)
    {
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, on ? 1u : 0u);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, on ? 1u : 0u);
    }
}
