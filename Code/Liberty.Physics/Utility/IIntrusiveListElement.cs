namespace Liberty.Physics.Utility;

internal interface IIntrusiveListElement<T> where T : class
{
	T? Next { get; set; }
	T? Previous { get; set; }
}
