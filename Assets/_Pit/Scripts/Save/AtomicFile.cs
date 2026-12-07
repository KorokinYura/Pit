using System.IO;

namespace Pit.Save
{
    /// <summary>
    /// Writes a whole text file so that a crash or a power loss while writing leaves the previous file whole: the text goes
    /// to a flushed temporary file next to it (".tmp" added), which then replaces the file. Shared by the save and the
    /// settings files.
    /// </summary>
    public sealed class AtomicFile
    {
        /// <param name="backupPath">Where the replaced file is kept, or null to keep none.</param>
        public void Write(string path, string text, string? backupPath)
        {
            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = path + ".tmp";
            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(text);
                writer.Flush();
                stream.Flush(true);
            }

            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, backupPath);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
    }
}
