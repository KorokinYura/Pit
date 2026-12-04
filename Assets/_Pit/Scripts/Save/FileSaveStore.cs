using System.IO;

namespace Pit.Save
{
    /// <summary>
    /// Keeps the save in one file. Writes go to a temporary file first, flushed to the disk, which then replaces the save,
    /// so a crash or a power loss while writing leaves the previous save whole; the replaced save stays next to it with
    /// ".bak" added. Copies and set-aside saves get their label as an extra extension (save.json.broken).
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _path;
        private readonly string _temporaryPath;
        private readonly string _backupPath;

        public FileSaveStore(string path)
        {
            _path = path;
            _temporaryPath = path + ".tmp";
            _backupPath = path + ".bak";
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
                File.Replace(_temporaryPath, _path, _backupPath);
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

        public string KeepCopy(string label)
        {
            string copyPath = _path + "." + label;
            File.Copy(_path, copyPath, true);
            return copyPath;
        }

        public string SetAside(string label)
        {
            string asidePath = _path + "." + label;
            for (int attempt = 2; File.Exists(asidePath); attempt++)
            {
                asidePath = _path + "." + label + "." + attempt;
            }

            File.Move(_path, asidePath);
            return asidePath;
        }
    }
}
