using System;
using System.Globalization;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// A chance (0…1) as the wiki writes it: percent with at most one decimal from 1% up and with two significant digits below.
    /// A half rounds up, but only a sure drop says 100%. Always with a decimal point, whatever the PC's culture.
    /// </summary>
    public sealed class ChanceText
    {
        private const decimal AlmostSure = 99.9m;
        // As many decimals as a decimal has, none of them a trailing zero.
        private const string Format = "0.############################";

        public string Of(double chance)
        {
            // A decimal takes the double's 15 good digits, so 0.0125 is exactly 1.25% and its half rounds as written.
            decimal percent = (decimal)chance * 100m;
            decimal rounded = Math.Round(percent, DecimalsOf(percent), MidpointRounding.AwayFromZero);
            if (chance < 1.0)
            {
                rounded = Math.Min(rounded, AlmostSure);
            }

            return rounded.ToString(Format, CultureInfo.InvariantCulture) + "%";
        }

        private int DecimalsOf(decimal percent)
        {
            if (percent >= 1m || percent <= 0m)
            {
                return 1;
            }

            int decimals = 2;
            for (decimal first = percent; first < 0.1m; first *= 10m)
            {
                decimals++;
            }

            return decimals;
        }
    }
}
