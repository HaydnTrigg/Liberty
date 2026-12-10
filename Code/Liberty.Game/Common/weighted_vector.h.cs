
namespace Liberty.Game.Common;

public partial class weighted_vector<T> : StdVector<StdPair<T, float>>
{
    public weighted_vector()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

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
