using System;
using Unity.Collections;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Stable numeric id of a content definition, derived from its key. Used in state, saves and blob lookups.
    /// <c>default</c> means "none".
    /// </summary>
    public readonly struct ContentId : IEquatable<ContentId>
    {
        public readonly int Value;

        public ContentId(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Content key must not be empty.", nameof(key));
            }

            Value = (int)xxHash3.Hash64(new FixedString64Bytes(key)).x;
        }

        /// <summary>An id from its stored value, as read back from a save.</summary>
        public ContentId(int value)
        {
            Value = value;
        }

        public bool IsNone => Value == 0;

        public bool Equals(ContentId other)
        {
            return Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return obj is ContentId other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value;
        }

        public override string ToString()
        {
            return $"ContentId({Value})";
        }

        public static bool operator ==(ContentId left, ContentId right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(ContentId left, ContentId right)
        {
            return !left.Equals(right);
        }
    }
}
