using System.IO;

namespace Pit.Save
{
    /// <summary>
    /// Keeps the save in one file. Writes go through <see cref="AtomicFile"/> (a flushed temporary file that then
    /// replaces the save), so a crash or a power loss while writing leaves the previous save whole; the replaced save stays
    /// next to it with ".bak" added, and comes back as the save when the save itself is missing. Copies and set-aside saves get their label
    /// as an extra extension (save.json.broken), numbered past earlier ones, so none is ever overwritten.
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private readonly string _path;
        private readonly string _backupPath;
        private readonly AtomicFile _file;

        public FileSaveStore(string path, AtomicFile file)
        {
            _path = path;
            _backupPath = path + ".bak";
            _file = file;
        }

        public void Write(string json)
        {
            _file.Write(_path, json, _backupPath);
        }

        public bool TryRead(out string json)
        {
            // A write cut off between its two renames, or a save set aside as broken, can leave only the backup: it
            // becomes the save again, so the next write never rotates a fresh save over the last good one.
            if (!File.Exists(_path) && File.Exists(_backupPath))
            {
                File.Move(_backupPath, _path);
            }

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
            string copyPath = FreePath(label);
            File.Copy(_path, copyPath);
            return copyPath;
        }

        public string SetAside(string label)
        {
            string asidePath = FreePath(label);
            File.Move(_path, asidePath);
            return asidePath;
        }

        /// <summary>The save's path with the label added, numbered (.2, .3, …) past files already there.</summary>
        private string FreePath(string label)
        {
            string path = _path + "." + label;
            for (int attempt = 2; File.Exists(path) || Directory.Exists(path); attempt++)
            {
                path = _path + "." + label + "." + attempt;
            }

            return path;
        }
    }
}
