using System;
using System.IO;
using NUnit.Framework;
using Pit.Save;

namespace Pit.Tests.Save
{
    public sealed class AtomicFileTests
    {
        private string _directory = string.Empty;
        private string _path = string.Empty;

        [SetUp]
        public void CreateDirectory()
        {
            _directory = Path.Combine(Path.GetTempPath(), "pit-atomic-tests-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, "nested", "file.json");
        }

        [TearDown]
        public void DeleteDirectory()
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, true);
            }
        }

        [Test]
        public void Write_CreatesDirectoryAndFile_NoTemporaryLeft()
        {
            new AtomicFile().Write(_path, "a", null);

            Assert.That(File.ReadAllText(_path), Is.EqualTo("a"));
            Assert.That(File.Exists(_path + ".tmp"), Is.False);
        }

        [Test]
        public void Write_Replaces_KeepsBackupOnlyWhenAsked()
        {
            var file = new AtomicFile();
            file.Write(_path, "a", null);

            file.Write(_path, "b", null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo("b"));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(_path)!), Has.Length.EqualTo(1), "no backup asked: only the file");

            file.Write(_path, "c", _path + ".bak");
            Assert.That(File.ReadAllText(_path), Is.EqualTo("c"));
            Assert.That(File.ReadAllText(_path + ".bak"), Is.EqualTo("b"));
            Assert.That(File.Exists(_path + ".tmp"), Is.False);
        }
    }
}
