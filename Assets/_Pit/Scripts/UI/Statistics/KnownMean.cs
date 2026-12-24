namespace Pit.UI.Statistics
{
    /// <summary>The mean of the readings that are known: a counter reports 0 for a frame it has nothing of, which is no reading.</summary>
    public struct KnownMean
    {
        private double _sum;
        private int _count;

        public void Add(double value)
        {
            if (value > 0.0)
            {
                _sum += value;
                _count++;
            }
        }

        /// <summary>The mean since the last take, and starts anew; 0 when nothing was known.</summary>
        public double Take()
        {
            double mean = _count > 0 ? _sum / _count : 0.0;
            _sum = 0.0;
            _count = 0;
            return mean;
        }
    }
}
