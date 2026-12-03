namespace Pit.Save
{
    /// <summary>Where the save text lives.</summary>
    public interface ISaveStore
    {
        void Write(string json);

        /// <summary>False when there is no save yet.</summary>
        bool TryRead(out string json);
    }
}
