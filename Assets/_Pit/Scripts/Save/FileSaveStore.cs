using System.IO;

namespace Pit.Save
{
    /// <summary>
    /// Keeps the save in one file. Writes go to a temporary file first, flushed to the disk, which then replaces the save,
    /// so a crash or a power loss while writing leaves the previous save whole.
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _path;
        private readonly string _temporaryPath;

        public FileSaveStore(string path)
        {
            _path = path;
            _temporaryPath = path + ".tmp";
        }

        public void Write(string json)
        {
            string? directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var stream = new FileStream(_temporaryPath, FileMode.Create, FileAccess.Write))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(_path))
            {
                File.Replace(_temporaryPath, _path, null);
            }
            else
            {
                File.Move(_temporaryPath, _path);
            }
        }

        public bool TryRead(out string json)
        {
            if (!File.Exists(_path))
            {
                json = string.Empty;
                return false;
            }

            json = File.ReadAllText(_path);
            return true;
        }
    }
}
