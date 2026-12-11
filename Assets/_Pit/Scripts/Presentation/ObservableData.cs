namespace Pit.Presentation
{
    /// <summary>
    /// A value a reader writes and a view draws, with no events: the view keeps the version it drew last (0 before the
    /// first draw, never a value's version) and draws again when <see cref="Version"/> differs.
    /// </summary>
    public sealed class ObservableData<T>
    {
        public ObservableData(T value)
        {
            Value = value;
        }

        public T Value { get; private set; }

        public uint Version { get; private set; } = 1;

        /// <summary>The new value; also after filling the same object in place.</summary>
        public void Set(T value)
        {
            Value = value;
            Version++;
        }
    }
}
