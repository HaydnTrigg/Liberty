
namespace Liberty.Game.Common;

public partial class weighted_vector<T> : StdVector<StdPair<T, float>>
{
    public weighted_vector()
    {
    }

    public weighted_vector(StdVector<T> values)
    {
        CopyFrom(values);
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public weighted_vector<T> CopyFrom(StdVector<T> values)
    {
        this.clear();
        this.reserve(values.size());
        for (StdVector<T>.Iterator it = values.begin(); it != values.end(); ++it)
        {
            this.push_back(new StdPair<T, float>(it.Value, 1.0f));
        }
        return this;
    }

    public float GetSumOfWeights()
    {
        float sum = 0.0f;
        for (StdVector<StdPair<T, float>>.Iterator it = this.begin(); it != this.end(); ++it)
        {
            sum += it.Value.second;
        }
        return sum;
    }

    public StdVector<StdPair<T, float>>.Iterator Pick()
    {
        StdVector<StdPair<T, float>>.Iterator last = this.end();
        float sum = GetSumOfWeights();
        if (sum == 0.0f)
        {
            return last;
        }

        float pick = CRuntime.rand() * (1.0f / 32768.0f) * sum;
        float total = 0.0f;
        for (StdVector<StdPair<T, float>>.Iterator it = this.begin(); it != last; ++it)
        {
            total += it.Value.second;
            if (pick <= total)
            {
                return it;
            }
        }
        return last;
    }

    public new weighted_vector<T> Clone()
    {
        weighted_vector<T> copy = new weighted_vector<T>();
        copy.assign(this.data());
        return copy;
    }

    public void CopyFrom(weighted_vector<T> other)
    {
        this.clear();
        this.reserve(other.size());
        for (StdVector<StdPair<T, float>>.Iterator it = other.begin(); it != other.end(); ++it)
        {
            this.push_back(it.Value);
        }
    }
}
