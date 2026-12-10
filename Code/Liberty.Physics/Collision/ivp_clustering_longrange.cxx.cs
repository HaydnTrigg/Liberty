
namespace Liberty.Physics;

internal static class ivp_clustering_longrange_cxx
{
	internal static int ivp_int_floor(IVP_DOUBLE x)
	{
		return ToInt(floorf(x));
	}

	internal static int ivp_int_ceil(IVP_DOUBLE x)
	{
		return ToInt(ceilf(x));
	}
}

public partial class IVP_OV_Element
{
	public IVP_OV_Element(IVP_Real_Object obj)
	{
		collision_fvector = new IVP_U_FVector<IVP_Collision>(16);
		this.node = null;
		this.center.set_to_zero();
		this.radius = -1.0f;
		this.real_object = obj;
		this.hull_manager = null;
		return;
	}

	protected virtual void Destruct()
	{
		if (hull_manager != null)
		{
			hull_manager.remove_synapse(this);
			hull_manager = null;
		}
		this.real_object.get_environment().fire_object_is_removed_from_collision_detection(real_object);
		this.real_object.get_environment().get_ov_tree_manager().remove_ov_element(this);
	}

	public void add_to_hull_manager(IVP_Hull_Manager hm, IVP_DOUBLE hull_time)
	{
		IVP_Time current_time = real_object.get_environment().get_current_time();
		if (hull_manager != null)
		{
			hull_manager.update_synapse(this, current_time, hull_time);
			return;
		}
		hull_manager = hm;
		hm.insert_synapse(this, current_time, hull_time);
	}

	public override IVP_HULL_ELEM_TYPE get_type() { return IVP_HULL_ELEM_OO_CONNECTOR; }

	public override void hull_manager_is_going_to_be_deleted_event(IVP_Hull_Manager hm)
	{
		Delete();
	}

	public override void hull_limit_exceeded_event(IVP_Hull_Manager hm, IVP_HTIME hull_intrusion_value)
	{
		real_object.get_environment().get_mindist_manager().recheck_ov_element(real_object);
	}

	public void add_oo_collision(IVP_Collision connector)
	{
		collision_fvector.add(connector);
	}

	public void remove_oo_collision(IVP_Collision connector)
	{
		collision_fvector.remove_allow_resort(connector);
	}
}

public partial class IVP_OV_Node
{
	public IVP_OV_Node()
	{
		this.parent = null;
		return;
	}

	protected virtual void Destruct()
	{
		if (parent != null)
		{
			parent.children.remove(this);
		}
		while (children.len() != 0)
		{
			children.element_at(0).Delete();
		}
		return;
	}
}

public partial class IVP_OV_Tree_Manager
{
	public IVP_OV_Tree_Manager()
	{
		this.environment = null;
		this.root = null;
		this.hash_table = new IVP_ov_tree_hash(256);

		IVP_DOUBLE y = 1.0f;
		IVP_DOUBLE iy = 1.0f;

		for (int x = 0; x <= 40; x++)
		{
			this.powerlist[40 + x] = y;
			this.powerlist[40 - x] = iy;
			y *= 2.0f;
			iy *= 0.5f;
		}

		return;
	}

	internal int log_base2(IVP_DOUBLE x)
	{
		return PFM_LD(x);
	}

	internal IVP_BOOL box_contains_box(in IVP_OV_Node_Data master_data, IVP_OV_Node sub_node, int rasterlevel_diff)
	{

		int master_x1 = master_data.x << rasterlevel_diff;
		int master_y1 = master_data.y << rasterlevel_diff;
		int master_z1 = master_data.z << rasterlevel_diff;
		int offset = (2 << rasterlevel_diff) - 2;

		if (sub_node.data.x < master_x1) return (IVP_FALSE);
		if (sub_node.data.y < master_y1) return (IVP_FALSE);
		if (sub_node.data.z < master_z1) return (IVP_FALSE);

		if (sub_node.data.x > (master_x1 + offset)) return (IVP_FALSE);
		if (sub_node.data.y > (master_y1 + offset)) return (IVP_FALSE);
		if (sub_node.data.z > (master_z1 + offset)) return (IVP_FALSE);

		return (IVP_TRUE);
	}

	internal IVP_DOUBLE calc_optimal_box(IVP_OV_Element element, IVP_DOUBLE min_radius, IVP_DOUBLE max_radius)
	{
		IVP_DOUBLE raster_size = 2.0f * min_radius;
		int raster_level = this.log_base2(raster_size) + 1;
		int raster_points;

		if (raster_level < -40)
		{
			raster_level = -40;
		}

		int x_min, x_max;
		int y_min, y_max;
		int z_min, z_max;

		for (; ; raster_level++)
		{
			raster_points = raster_level - 1;
			IVP_DOUBLE iraster_dist1 = this.power2(-raster_points);
			x_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[0] - min_radius) * iraster_dist1);
			x_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[0] + min_radius) * iraster_dist1);

			if (x_max > x_min + 2) continue;

			y_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[1] - min_radius) * iraster_dist1);
			y_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[1] + min_radius) * iraster_dist1);

			if (y_max > y_min + 2) continue;

			z_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[2] - min_radius) * iraster_dist1);
			z_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[2] + min_radius) * iraster_dist1);

			if (z_max > z_min + 2) continue;

			break;
		}

		this.search_node.data.x = x_min;
		this.search_node.data.y = y_min;
		this.search_node.data.z = z_min;
		this.search_node.data.rasterlevel = raster_points;
		this.search_node.data.sizelevel = raster_level;

		if (min_radius >= max_radius)
		{
			return (min_radius);
		}

		raster_level++;
		raster_points = raster_level - 1;
		IVP_DOUBLE iraster_dist = this.power2(-raster_points);

		x_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[0] - max_radius) * iraster_dist);
		x_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[0] + max_radius) * iraster_dist);

		if (x_max > x_min + 2)
		{
			return (min_radius);
		}

		y_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[1] - max_radius) * iraster_dist);
		y_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[1] + max_radius) * iraster_dist);

		if (y_max > y_min + 2)
		{
			return (min_radius);
		}

		z_min = ivp_clustering_longrange_cxx.ivp_int_floor((element.center.k[2] - max_radius) * iraster_dist);
		z_max = ivp_clustering_longrange_cxx.ivp_int_ceil((element.center.k[2] + max_radius) * iraster_dist);

		if (z_max > z_min + 2)
		{
			return (min_radius);
		}

		this.search_node.data.x = x_min;
		this.search_node.data.y = y_min;
		this.search_node.data.z = z_min;
		this.search_node.data.rasterlevel = raster_points;
		this.search_node.data.sizelevel = raster_level;

		return (max_radius);
	}

	internal IVP_BOOL box_overlaps_with_box(IVP_OV_Node largenode, IVP_OV_Node smallnode, int rasterlevel_diff)
	{
		if (smallnode.data.x + 2 <= (largenode.data.x << rasterlevel_diff)) return (IVP_FALSE);
		if (smallnode.data.y + 2 <= (largenode.data.y << rasterlevel_diff)) return (IVP_FALSE);
		if (smallnode.data.z + 2 <= (largenode.data.z << rasterlevel_diff)) return (IVP_FALSE);

		if (smallnode.data.x >= ((largenode.data.x + 2) << rasterlevel_diff)) return (IVP_FALSE);
		if (smallnode.data.y >= ((largenode.data.y + 2) << rasterlevel_diff)) return (IVP_FALSE);
		if (smallnode.data.z >= ((largenode.data.z + 2) << rasterlevel_diff)) return (IVP_FALSE);

		return (IVP_TRUE);
	}

	internal IVP_OV_Node find_smallest_box(IVP_OV_Node master_node, IVP_OV_Node sub_node)
	{
		int i;
		int rasterlevel_diff = (master_node.data.rasterlevel - 1) - sub_node.data.rasterlevel;
		for (i = 0; i < master_node.children.len(); i++)
		{
			IVP_OV_Node child = master_node.children.element_at(i);
			if (box_contains_box(in child.data, sub_node, rasterlevel_diff) == IVP_TRUE)
			{
				return (find_smallest_box(child, sub_node));
			}
		}

		return (master_node);
	}

	internal void connect_boxes(IVP_OV_Node node, IVP_OV_Node new_node)
	{
		int rasterlevel_diff = node.data.sizelevel - new_node.data.sizelevel;

		if (rasterlevel_diff == 1)
		{
			new_node.parent = node;
			node.children.add(new_node);
			if (node.children.n_elems > 27) IvpLog.Error($"*** ERROR *** Excessive amount of children: {node.children.n_elems}\n");

			return;
		}

		IVP_OV_Node new_subnode = new IVP_OV_Node();

		if (new_node.data.x >= ((node.data.x + 1) << rasterlevel_diff))
		{
			new_subnode.data.x = (node.data.x + 1) * 2;
		}
		else if (new_node.data.x >= (((node.data.x << 1) + 1) << (rasterlevel_diff - 1)))
		{
			new_subnode.data.x = (node.data.x * 2) + 1;
		}
		else
		{
			new_subnode.data.x = node.data.x * 2;
		}

		if (new_node.data.y >= ((node.data.y + 1) << rasterlevel_diff))
		{
			new_subnode.data.y = (node.data.y + 1) * 2;
		}
		else if (new_node.data.y >= (((node.data.y << 1) + 1) << (rasterlevel_diff - 1)))
		{
			new_subnode.data.y = (node.data.y * 2) + 1;
		}
		else
		{
			new_subnode.data.y = node.data.y * 2;
		}

		if (new_node.data.z >= ((node.data.z + 1) << rasterlevel_diff))
		{
			new_subnode.data.z = (node.data.z + 1) * 2;
		}
		else if (new_node.data.z >= (((node.data.z << 1) + 1) << (rasterlevel_diff - 1)))
		{
			new_subnode.data.z = (node.data.z * 2) + 1;
		}
		else
		{
			new_subnode.data.z = node.data.z * 2;
		}

		new_subnode.data.rasterlevel = node.data.rasterlevel - 1;
		new_subnode.data.sizelevel = node.data.sizelevel - 1;
		new_subnode.parent = node;

		node.children.add(new_subnode);
		this.hash_table.add_node(new_subnode);

		if (node.children.n_elems > 27) IvpLog.Error($"*** ERROR *** Excessive amount of children: {node.children.n_elems}\n");

		connect_boxes(new_subnode, new_node);

		return;
	}

	internal void expand_tree(IVP_OV_Node new_node)
	{
		if (this.root.data.sizelevel > 40) IvpLog.Error($"*** ERROR *** Excessive sizelevel ({this.root.data.sizelevel}) for element\n");

		IVP_OV_Node old_root = this.root;

		IVP_OV_Node new_root = new IVP_OV_Node();

		int rest_x = old_root.data.x % 2;
		int rest_y = old_root.data.y % 2;
		int rest_z = old_root.data.z % 2;
		new_root.data.x = IVP_Inline_Math.int_div_2(old_root.data.x);
		new_root.data.y = IVP_Inline_Math.int_div_2(old_root.data.y);
		new_root.data.z = IVP_Inline_Math.int_div_2(old_root.data.z);
		new_root.data.rasterlevel = old_root.data.rasterlevel + 1;
		new_root.data.sizelevel = old_root.data.sizelevel + 1;

		IVP_DOUBLE rasterpoints = this.power2(new_root.data.rasterlevel);
		IVP_DOUBLE rasterpoints_newnode = this.power2(new_node.data.rasterlevel);

		if (rest_x == -1)
		{
			new_root.data.x--;
		}
		else if (rest_x == 0)
		{
			if ((new_node.data.x * rasterpoints_newnode) < (rasterpoints * new_root.data.x))
			{
				new_root.data.x--;
			}
		}
		if (rest_y == -1)
		{
			new_root.data.y--;
		}
		else if (rest_y == 0)
		{
			if ((new_node.data.y * rasterpoints_newnode) < (rasterpoints * new_root.data.y))
			{
				new_root.data.y--;
			}
		}
		if (rest_z == -1)
		{
			new_root.data.z--;
		}
		else if (rest_z == 0)
		{
			if ((new_node.data.z * rasterpoints_newnode) < (rasterpoints * new_root.data.z))
			{
				new_root.data.z--;
			}
		}

		if (new_root.children.n_elems >= 27) IvpLog.Error("*** ERROR *** : Mehr als 27 Kinder *********************************\n");
		new_root.children.add(old_root);
		old_root.parent = new_root;
		this.hash_table.add_node(new_root);

		this.root = new_root;

		return;
	}

	internal void collect_subbox_collision_partners(IVP_OV_Element elem, IVP_OV_Node node)
	{
		{
			for (int i = node.elements.len() - 1; i >= 0; i--)
			{
				IVP_OV_Element el = node.elements.element_at(i);
				IVP_DOUBLE qdist = el.center.quad_distance_to(in elem.center);

				IVP_DOUBLE minimal_dist = elem.radius + el.radius;
				if (qdist > minimal_dist * minimal_dist) continue;
				this.collision_partners.add(el);
			}
		}
		{
			for (int i = node.children.len() - 1; i >= 0; i--)
			{
				collect_subbox_collision_partners(elem, node.children.element_at(i));
			}
		}
		return;
	}

	internal void collect_collision_partners(IVP_OV_Element elem, IVP_OV_Node masternode, IVP_OV_Node new_node)
	{
		{
			for (int i = masternode.elements.len() - 1; i >= 0; i--)
			{
				IVP_OV_Element el = masternode.elements.element_at(i);
				IVP_DOUBLE qdist = el.center.quad_distance_to(in elem.center);

				IVP_DOUBLE minimal_dist = elem.radius + el.radius;
				if (qdist > minimal_dist * minimal_dist) continue;
				this.collision_partners.add(el);
			}
		}
		if ((masternode.data.sizelevel - 1) > new_node.data.sizelevel)
		{
			int rasterlevel_diff = (masternode.data.rasterlevel - 1) - new_node.data.rasterlevel;
			for (int i = 0; i < masternode.children.len(); i++)
			{
				IVP_OV_Node child = masternode.children.element_at(i);
				if (child == new_node)
				{
					collect_subbox_collision_partners(elem, child);
				}
				else
				{
					if (box_overlaps_with_box(child, new_node, rasterlevel_diff) == IVP_TRUE)
					{
						collect_collision_partners(elem, child, new_node);
					}
				}
			}
		}
		else
		{
			int rasterlevel_diff = new_node.data.rasterlevel - (masternode.data.rasterlevel - 1);
			for (int i = 0; i < masternode.children.len(); i++)
			{
				IVP_OV_Node child = masternode.children.element_at(i);
				if (child == new_node)
				{
					collect_subbox_collision_partners(elem, child);
				}
				else
				{
					if (box_overlaps_with_box(new_node, child, rasterlevel_diff) == IVP_TRUE)
					{
						collect_collision_partners(elem, child, new_node);
					}
				}
			}
		}

		return;
	}

	public IVP_DOUBLE insert_ov_element(IVP_OV_Element element, IVP_DOUBLE min_radius, IVP_DOUBLE max_radius,
		IVP_U_Vector<IVP_OV_Element> colliding_balls)
	{
		if (element == null)
		{
			return (0);
		}

		IVP_DOUBLE used_radius;

		used_radius = calc_optimal_box(element, min_radius, max_radius);
		element.radius = (IVP_FLOAT)used_radius;

		IVP_OV_Node new_node = null;
		new_node = this.hash_table.find_node(this.search_node);

		if (new_node != null)
		{

			new_node.elements.add(element);
			element.node = new_node;
		}
		else
		{

			new_node = new IVP_OV_Node();
			new_node.data.x = this.search_node.data.x;
			new_node.data.y = this.search_node.data.y;
			new_node.data.z = this.search_node.data.z;
			new_node.data.rasterlevel = this.search_node.data.rasterlevel;
			new_node.data.sizelevel = this.search_node.data.sizelevel;

			new_node.elements.add(element);
			element.node = new_node;

			if (this.root == null)
			{
				this.root = new_node;
				this.hash_table.add_node(new_node);
				return (used_radius);
			}

			for (; ; )
			{
				if (this.root.data.rasterlevel >= new_node.data.rasterlevel)
				{
					if (box_contains_box(in this.root.data, new_node, this.root.data.rasterlevel - new_node.data.rasterlevel) == IVP_FALSE)
					{
						expand_tree(new_node);
						continue;
					}
				}
				else
				{
					expand_tree(new_node);
					continue;
				}
				break;
			}

			if (this.root.data.rasterlevel == new_node.data.rasterlevel)
			{
				this.root.elements.add(element);
				element.node = this.root;

				new_node.Delete();
				new_node = this.root;
			}
			else
			{
				this.hash_table.add_node(new_node);

				IVP_OV_Node smallest_node;
				smallest_node = find_smallest_box(this.root, new_node);

				connect_boxes(smallest_node, new_node);
			}
		}

		this.collision_partners = colliding_balls;
		if (this.collision_partners != null)
		{
			collect_collision_partners(element, this.root, new_node);

		}

		return (used_radius);
	}

	internal IVP_OV_Node cleanup_node(IVP_OV_Node node)
	{
		if (node.elements.n_elems != 0) return (null);
		if (node.children.n_elems != 0) return (null);

		if (node.parent == null)
		{
			this.root = null;
		}

		this.hash_table.remove_node(node);

		IVP_OV_Node parent = node.parent;
		node.Delete();

		return (parent);
	}

	public void remove_ov_element(IVP_OV_Element element)
	{
		IVP_OV_Node node = element.node;
		if (node == null) return;

		element.node = null;
		node.elements.remove(element);

		while ((node = cleanup_node(node)) != null) {; }

		return;
	}

	internal void get_luf_coordinates_ws(IVP_OV_Node node, ref IVP_U_Float_Point p, ref IVP_FLOAT cubesize)
	{
		p.k[0] = (IVP_FLOAT)(this.power2(node.data.rasterlevel) * node.data.x);
		p.k[1] = (IVP_FLOAT)(this.power2(node.data.rasterlevel) * node.data.y);
		p.k[2] = (IVP_FLOAT)(this.power2(node.data.rasterlevel) * node.data.z);
		cubesize = (IVP_FLOAT)(this.power2(node.data.sizelevel));

		return;
	}
}
