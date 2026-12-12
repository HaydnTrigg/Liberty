namespace Liberty.Physics.ConvexHulls;

internal struct SetElement
{
	public object? Value;

	public int IntegerValue
	{
		readonly get => Value == null ? 0 : (int)Value;
		set => Value = value == 0 ? null : value;
	}
}
