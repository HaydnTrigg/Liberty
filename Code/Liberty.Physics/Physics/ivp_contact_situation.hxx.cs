namespace Liberty.Physics;

public unsafe partial class IVP_Contact_Situation
{
	public IVP_U_Float_Point surf_normal;
	public IVP_U_Float_Point speed;
	public IVP_U_Point contact_point_ws;
	public IVP_Array2<IVP_Real_Object> objects;
	public IVP_Compact_Edge*[] compact_edges = new IVP_Compact_Edge*[2];
	public IVP_Array2<IVP_Material> materials;

	public IVP_Contact_Situation() { }

	public IVP_Array2<IVP_FLOAT> delta_energy;
}
