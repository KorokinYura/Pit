using System.Text;

namespace Pit.UI.Common
{
    /// <summary>
    /// Numbers written digit by digit into a reused <see cref="StringBuilder"/>: no number is turned into a string, so once the
    /// builder's buffer is big enough nothing is allocated (<c>StringBuilder.Append(int)</c> allocates a string in Unity's Mono).
    /// <c>default(NumberText)</c> is enough to call it.
    /// </summary>
    public readonly struct NumberText
    {
        public const long MillionsFrom = 100_000_000;
        private const long Million = 1_000_000;

        /// <summary>A whole number as "D" writes it: 1234567.</summary>
        public StringBuilder AppendWhole(StringBuilder text, long value)
        {
            return AppendDigits(AppendSign(text, value), SizeOf(value));
        }

        /// <summary>A whole number with its thousands grouped by commas, as "N0" writes it: 1,234,567.</summary>
        public StringBuilder AppendGrouped(StringBuilder text, long value)
        {
            AppendSign(text, value);
            ulong rest = SizeOf(value);
            ulong group = 1;
            while (rest / group >= 1000)
            {
                group *= 1000;
            }

            AppendDigits(text, rest / group);
            for (group /= 1000; group > 0; group /= 1000)
            {
                ulong part = rest / group % 1000;
                text.Append(',').Append(Digit(part / 100)).Append(Digit(part / 10 % 10)).Append(Digit(part % 10));
            }

            return text;
        }

        /// <summary>
        /// An amount of gold as the top bar and the shop write it: grouped below <see cref="MillionsFrom"/>, whole millions with
        /// an "M" from there, so it keeps to "99,999,999"'s width.
        /// </summary>
        public StringBuilder AppendAmount(StringBuilder text, long value)
        {
            return value < MillionsFrom ? AppendGrouped(text, value) : AppendGrouped(text, value / Million).Append('M');
        }

        /// <summary>A number in permille as percent with at most one decimal, as "0.#" writes it: 125 is 12.5%, 500 is 50%.</summary>
        public StringBuilder AppendPermilleAsPercent(StringBuilder text, int permille)
        {
            AppendSign(text, permille);
            ulong size = SizeOf(permille);
            AppendDigits(text, size / 10);
            if (size % 10 != 0)
            {
                text.Append('.').Append(Digit(size % 10));
            }

            return text.Append('%');
        }

        /// <summary>A number of tenths with at most one decimal, as "0.#" writes it: 25 is 2.5, 150 is 15.</summary>
        public StringBuilder AppendTenths(StringBuilder text, long tenths)
        {
            AppendSign(text, tenths);
            ulong size = SizeOf(tenths);
            AppendDigits(text, size / 10);
            return size % 10 != 0 ? text.Append('.').Append(Digit(size % 10)) : text;
        }

        /// <summary>A number of tenths with its decimal always, as "0.0" writes it, for a number that changes in place: 25 is 2.5, 150 is 15.0.</summary>
        public StringBuilder AppendOneDecimal(StringBuilder text, long tenths)
        {
            ulong size = SizeOf(tenths);
            return AppendDigits(AppendSign(text, tenths), size / 10).Append('.').Append(Digit(size % 10));
        }

        /// <summary>A number of hundredths with at most two decimals, as "0.##" writes it: 50 is 0.5, 125 is 1.25, 200 is 2.</summary>
        public StringBuilder AppendHundredths(StringBuilder text, long hundredths)
        {
            AppendSign(text, hundredths);
            ulong size = SizeOf(hundredths);
            AppendDigits(text, size / 100);
            ulong tenth = size / 10 % 10;
            ulong hundredth = size % 10;
            if (tenth != 0 || hundredth != 0)
            {
                text.Append('.').Append(Digit(tenth));
            }

            return hundredth != 0 ? text.Append(Digit(hundredth)) : text;
        }

        private StringBuilder AppendSign(StringBuilder text, long value)
        {
            return value < 0 ? text.Append('-') : text;
        }

        // Its size; long.MinValue has none of its own.
        private ulong SizeOf(long value)
        {
            return value < 0 ? 0UL - (ulong)value : (ulong)value;
        }

        private StringBuilder AppendDigits(StringBuilder text, ulong value)
        {
            ulong power = 1;
            while (value / power >= 10)
            {
                power *= 10;
            }

            for (; power > 0; power /= 10)
            {
                text.Append(Digit(value / power % 10));
            }

            return text;
        }

        private char Digit(ulong digit)
        {
            return (char)('0' + (int)digit);
        }
    }
}
