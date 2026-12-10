
namespace Liberty.Game.Common;
using static Liberty.Game.Common.GoodItems_cpp;

public static partial class Globals
{
    public static bool arch_is_combinable(uint arch_id)
    {
        GoodInfo? good = GoodList.find_by_archetype(arch_id);
        return good != null && good.multiCount;
    }

    public static GoodDesc? find_good_item(GoodDescList? list, uint id, ref MetaNode<GoodDesc>? node)
    {
        GoodDesc? good = null;
        MetaNode<GoodDesc>? good_node = null;
        MetaNode<GoodDesc>? current = null;
        while (list.traverse(ref current))
        {
            if (current.data.id == id)
            {
                good = current.data;
                good_node = current;
            }
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref node))
        {
            node = good_node;
        }
        return good;
    }

    public static int add_good_item(uint id, int count, float unknown08, float unknown0C, bool combine, GoodDescList? list)
    {
        GoodDesc? good = find_good_item(list, id, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<MetaNode<GoodDesc>?>());
        if (good != null && combine)
        {
            good.count += count;
            return 1;
        }

        good = new GoodDesc();
        good.id = id;
        good.count = count;
        good.unknown08 = unknown08;
        good.unknown0C = unknown0C;
        list.append(good);
        return 0;
    }

    public static int remove_good_item(uint id, int count, GoodDescList? list)
    {
        MetaNode<GoodDesc>? node = null;
        GoodDesc? good = find_good_item(list, id, ref node);
        if (good == null)
        {
            return -1;
        }

        if (count != -1)
        {
            good.count -= count;
        }
        else
        {
            good.count = 0;
        }

        if (good.count != 0)
        {
            return 1;
        }
        node.data = null;
        list.remove(ref node);
        return 0;
    }
}

internal static partial class GoodItems_cpp
{
}
