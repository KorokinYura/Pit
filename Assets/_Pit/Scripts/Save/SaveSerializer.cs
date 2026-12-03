using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Pit.Save.Records;

namespace Pit.Save
{
    /// <summary>Turns a <see cref="SaveGame"/> into indented JSON with enums as names, and back.</summary>
    public sealed class SaveSerializer
    {
        private readonly JsonSerializerSettings _settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            Converters = { new StringEnumConverter { AllowIntegerValues = false } },
            // A list written as null is skipped, so the record keeps its empty list (as it does for a missing one).
            NullValueHandling = NullValueHandling.Ignore,
        };

        public string Serialize(SaveGame save)
        {
            return JsonConvert.SerializeObject(save, _settings);
        }

        /// <exception cref="FormatException">The text is not a valid save.</exception>
        /// <exception cref="NotSupportedException">The save was written by a newer version of the game.</exception>
        public SaveGame Deserialize(string json)
        {
            SaveGame? save;
            try
            {
                save = JsonConvert.DeserializeObject<SaveGame>(json, _settings);
            }
            catch (JsonException exception)
            {
                throw new FormatException("The save is not valid JSON.", exception);
            }

            if (save == null || save.Version < 1)
            {
                throw new FormatException("The save has no valid format version.");
            }

            if (save.Version > SaveGame.CurrentVersion)
            {
                throw new NotSupportedException($"The save has format version {save.Version}; this game reads up to {SaveGame.CurrentVersion}.");
            }

            return save;
        }
    }
}
