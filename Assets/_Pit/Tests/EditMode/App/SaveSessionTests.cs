using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Save;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.App
{
    /// <summary>
    /// Decisions 66 and 67: the session autosaves on a timer of real time after the load, never before it, never while it
    /// can't save and never twice in one tick; the load and a failed autosave post what happened for the save message.
    /// </summary>
    public sealed class SaveSessionTests
    {
        private SimTestWorld _sim = null!;
        private SaveSessionRig _rig = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld();
            // A game without a character is never written.
            _sim.EntityManager.CreateEntity(typeof(Character));
            _rig = new SaveSessionRig();
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = false;
            _sim.Dispose();
        }

        [Test]
        public void Autosave_EveryInterval_RestartsAfterEachSave()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);
            Assert.That(_rig.Notices.IsPending, Is.False, "a clean load tells nothing");

            At(59f, session);
            Assert.That(saves.Saves, Is.Zero, "not before the interval");
            At(60f, session);
            Assert.That(saves.Saves, Is.EqualTo(1), "a minute after the load");
            At(61f, session);
            At(119f, session);
            Assert.That(saves.Saves, Is.EqualTo(1), "the timer restarted at the save");
            At(120f, session);
            Assert.That(saves.Saves, Is.EqualTo(2));
            Assert.That(_rig.Notices.IsPending, Is.False);
        }

        /// <summary>Review Focus 2 of M5c.</summary>
        [Test]
        public void Autosave_NotBeforeLoad_NotWhenCantSave_NotTwiceWithoutTick()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = _rig.Create(_sim, saves);
            _rig.Clock.Now = 1000f;
            session.Tick();
            Assert.That((saves.Loads, saves.Saves), Is.EqualTo((0, 0)), "no player state yet: no load, no save");
            _sim.Tick();
            session.Tick();
            At(1059f, session);
            Assert.That(saves.Saves, Is.Zero, "the timer starts at the load");
            At(1060f, session);
            Assert.That(saves.Saves, Is.EqualTo(1));

            session.SaveIfLoaded();
            Assert.That(session.TrySave(SaveNoticeExit.Quit), Is.True, "nothing new to write is no failure");
            Assert.That(saves.Saves, Is.EqualTo(1), "the quit right after an autosave, in the same tick, writes nothing");
            _sim.Tick();
            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(2), "a tick later it does");

            using var unread = new SimTestWorld();
            unread.EntityManager.CreateEntity(typeof(Character));
            var rig = new SaveSessionRig();
            rig.Settings.AutosaveMinutes = 1;
            var refused = new FakeSaves { LoadError = new IOException("locked") };
            var failed = rig.Create(unread, refused);
            unread.Tick();
            LogAssert.ignoreFailingMessages = true;
            failed.Tick();
            LogAssert.ignoreFailingMessages = false;
            for (int minute = 1; minute <= 10; minute++)
            {
                rig.Clock.Now = minute * 60f;
                failed.Tick();
                unread.Tick();
                failed.LateTick();
                failed.Tick();
                failed.LateTick();
            }

            Assert.That(refused.Saves, Is.Zero, "a save the load refused to overwrite is never autosaved over");
        }

        [Test]
        public void Autosave_Off_Never_IntervalChange_RestartsTimer()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 0;
            var session = Load(saves);
            At(10_000f, session);
            Assert.That(saves.Saves, Is.Zero, "Off");

            _rig.Settings.AutosaveMinutes = 2;
            At(10_001f, session);
            At(10_120f, session);
            Assert.That(saves.Saves, Is.Zero, "the timer restarted when the interval changed");
            At(10_121f, session);
            Assert.That(saves.Saves, Is.EqualTo(1));

            At(10_150f, session);
            _rig.Settings.AutosaveMinutes = 1;
            At(10_200f, session);
            At(10_259f, session);
            Assert.That(saves.Saves, Is.EqualTo(1), "a minute from the change, not from the last save");
            At(10_260f, session);
            Assert.That(saves.Saves, Is.EqualTo(2));
        }

        /// <summary>A due autosave waits for a frame without a simulation tick, so its write and a tick never share a frame.</summary>
        [Test]
        public void Autosave_DueOnTickFrame_SavesNextFrameWithoutTick()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);

            Frame(60f, session, isTick: true);
            Assert.That(saves.Saves, Is.Zero, "due in a frame with a tick: it waits");
            Frame(60.016f, session, isTick: false);
            Assert.That(saves.Saves, Is.EqualTo(1), "the next frame, without a tick");
            Frame(60.033f, session, isTick: false);
            Frame(60.05f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1), "the timer restarted at the save");
        }

        /// <summary>A frame rate below the tick rate ticks in every frame: the autosave waits at most one frame.</summary>
        [Test]
        public void Autosave_DueOnTwoTickFrames_SavesOneFrameLate()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);

            Frame(60f, session, isTick: true);
            Assert.That(saves.Saves, Is.Zero);
            Frame(60.1f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1), "at most one frame late");
            Frame(120.1f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1), "the next one waits again");
            Frame(120.2f, session, isTick: false);
            Assert.That(saves.Saves, Is.EqualTo(2));
        }

        /// <summary>The notice is there when the load lets the held commands through, so the UI sees it on the frame the load is done.</summary>
        [Test]
        public void SetAside_BackupLoaded_PostsOneNotice_PendingWhenLoadDone_WithBackupRepairs()
        {
            var saves = new FakeSaves { LoadError = new FormatException("broken"), BackupReport = new SaveLoadReport(new[] { "Item 'x' is unknown; it is skipped.", "Character 'a' lost a skill." }) };
            var session = _rig.Create(_sim, saves);
            session.Initialize();
            try
            {
                _sim.Tick();
                LogAssert.ignoreFailingMessages = true;
                session.Tick();
                LogAssert.ignoreFailingMessages = false;

                Assert.That(_rig.Status.IsDone, Is.True);
                Assert.That(_sim.CountEntitiesWith<CommandHold>(), Is.Zero, "the commands let through");
                var notice = TakeOne();
                Assert.That(notice.Kind, Is.EqualTo(SaveNoticeKind.SetAsideBackupLoaded));
                Assert.That(notice.Folder, Is.EqualTo(SaveSessionRig.Folder));
                Assert.That(notice.FileNames, Is.EqualTo(new[] { "save.json.broken", "save.json.before-repair" }), "the set-aside save, then the backup's copy before its repairs");
                Assert.That(notice.Warnings, Is.EqualTo(saves.BackupReport.Warnings));
                Assert.That((notice.Reason, notice.Exit), Is.EqualTo(("", SaveNoticeExit.None)));
            }
            finally
            {
                session.Dispose();
            }
        }

        [Test]
        public void SetAside_NoBackup_PostsNewGame()
        {
            Load(new FakeSaves { LoadError = new NotSupportedException("newer") });

            var notice = TakeOne();
            Assert.That(notice.Kind, Is.EqualTo(SaveNoticeKind.SetAsideNewGame));
            Assert.That(notice.FileNames, Is.EqualTo(new[] { "save.json.broken" }));
            Assert.That(notice.Warnings, Is.Empty);
            Assert.That(_rig.Status.CanSave, Is.True, "a new save starts");
        }

        [Test]
        public void SetAside_BackupBrokenToo_NamesBoth()
        {
            Load(new FakeSaves { LoadError = new FormatException("broken"), IsBackupBroken = true });

            var notice = TakeOne();
            Assert.That(notice.Kind, Is.EqualTo(SaveNoticeKind.SetAsideNewGame));
            Assert.That(notice.FileNames, Is.EqualTo(new[] { "save.json.broken", "save.json.broken.2" }));
        }

        [Test]
        public void Repaired_PostsWarningsAndCopyName()
        {
            var report = new SaveLoadReport(new[] { "Character 'a' has an unknown class; it is skipped." });
            Load(new FakeSaves { Report = report });

            var notice = TakeOne();
            Assert.That(notice.Kind, Is.EqualTo(SaveNoticeKind.Repaired));
            Assert.That(notice.FileNames, Is.EqualTo(new[] { "save.json.before-repair" }));
            Assert.That(notice.Warnings, Is.EqualTo(report.Warnings));
            Assert.That(notice.Folder, Is.EqualTo(SaveSessionRig.Folder));
        }

        [Test]
        public void LoadFailedOutright_OrCopyFailed_PostsNotSaving()
        {
            var cases = new[]
            {
                new FakeSaves { LoadError = new IOException("locked") },
                new FakeSaves { LoadError = new FormatException("broken"), SetAsideError = new IOException("locked") },
                new FakeSaves { Report = new SaveLoadReport(new[] { "repaired" }), CopyError = new IOException("disk full") },
            };
            foreach (var saves in cases)
            {
                using var sim = new SimTestWorld();
                var rig = new SaveSessionRig();
                var session = rig.Create(sim, saves);
                sim.Tick();
                LogAssert.ignoreFailingMessages = true;
                session.Tick();
                LogAssert.ignoreFailingMessages = false;

                Assert.That(rig.Notices.TryTake(out var notice), Is.True, saves.LoadError?.Message ?? "copy");
                Assert.That(notice!.Kind, Is.EqualTo(SaveNoticeKind.NotSaving));
                Assert.That(notice.Folder, Is.EqualTo(SaveSessionRig.Folder));
                Assert.That(rig.Notices.IsPending, Is.False, "one notice");
                Assert.That(rig.Status.CanSave, Is.False);
            }
        }

        /// <summary>Any exception, not only an I/O one; later failures of autosaves only go to the log.</summary>
        [Test]
        public void WriteFailed_AnyException_PostedOncePerSession()
        {
            var saves = new FakeSaves { SaveError = new InvalidOperationException("a bug") };
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            At(60f, session);
            var notice = TakeOne();
            Assert.That(notice.Kind, Is.EqualTo(SaveNoticeKind.WriteFailed));
            Assert.That((notice.Reason, notice.Exit, notice.Folder), Is.EqualTo(("a bug", SaveNoticeExit.None, SaveSessionRig.Folder)));

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            At(120f, session);
            Assert.That(saves.Saves, Is.EqualTo(2), "it tries again at the next autosave");
            Assert.That(_rig.Notices.IsPending, Is.False, "told once a session");
        }

        [Test]
        public void NewGame_LoadsNothing_TellsNothing_Saves()
        {
            var saves = new FakeSaves { LoadError = new IOException("the old save must not be read into the new game") };
            var session = _rig.Create(_sim, saves, isNewGame: true);
            _sim.Tick();
            session.Tick();

            Assert.That((_rig.Status.IsDone, _rig.Status.CanSave), Is.EqualTo((true, true)));
            Assert.That((saves.Loads, saves.SetAsideChecks, _rig.Notices.IsPending), Is.EqualTo((0, 0, false)), "the old save is not touched before the first save");

            session.SaveIfLoaded();
            Assert.That((saves.SetAsideChecks, saves.Saves), Is.EqualTo((1, 1)), "an unreadable old save goes aside first");
            _sim.Tick();
            session.SaveIfLoaded();
            Assert.That((saves.SetAsideChecks, saves.Saves), Is.EqualTo((1, 2)), "only before the first save");
        }

        [Test]
        public void NewGame_OldSaveCantBeSetAside_NothingWritten_SaysSo()
        {
            var saves = new FakeSaves { SetAsideError = new IOException("locked") };
            var session = _rig.Create(_sim, saves, isNewGame: true);
            _sim.Tick();
            session.Tick();

            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Assert.That(session.TrySave(SaveNoticeExit.Menu), Is.False);

            Assert.That(saves.Saves, Is.Zero, "the old save is not written over");
            var notice = TakeOne();
            Assert.That((notice.Kind, notice.Exit, notice.Reason), Is.EqualTo((SaveNoticeKind.WriteFailed, SaveNoticeExit.Menu, "locked")));
        }

        /// <summary>The message must not speak of a last save that a new game doesn't have: what lies in the slot is another game's.</summary>
        [Test]
        public void WriteFailed_SaysWhetherThisGameHasASave()
        {
            var saves = new FakeSaves { SaveError = new IOException("disk full") };
            var session = _rig.Create(_sim, saves, isNewGame: true);
            _sim.Tick();
            session.Tick();
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            session.TrySave(SaveNoticeExit.Menu);
            Assert.That(TakeOne().HasSave, Is.False, "a new game's first save");

            saves.SaveError = null;
            session.TrySave(SaveNoticeExit.Menu);
            saves.SaveError = new IOException("disk full");
            _sim.Tick();
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            session.TrySave(SaveNoticeExit.Menu);
            Assert.That(TakeOne().HasSave, Is.True, "it was saved once");

            session = Load(new FakeSaves { Report = new SaveLoadReport(Array.Empty<string>()), SaveError = new IOException("disk full") });
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            session.TrySave(SaveNoticeExit.Menu);
            Assert.That(TakeOne().HasSave, Is.True, "a loaded game");
        }

        /// <summary>The key is spent for good: the entry is written in its own frame, tick or not, and whatever the autosave is set to.</summary>
        [Test]
        public void RunStart_SavedInItsFrame_Once([Values(0, 1)] int autosaveMinutes)
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = autosaveMinutes;
            var session = Load(saves);
            Frame(1f, session, isTick: true);
            Assert.That(saves.Saves, Is.Zero, "precondition");

            StartRun();
            Frame(2f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1));
            Frame(3f, session, isTick: true);
            Frame(4f, session, isTick: false);
            Assert.That(saves.Saves, Is.EqualTo(1), "one entry, one save");

            StartRun();
            Frame(5f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(2), "the next entry");
            At(64f, session);
            Assert.That(saves.Saves, Is.EqualTo(2), "the autosave's timer restarted at the save");
        }

        [Test]
        public void RunStart_WriteFailed_PostedOncePerSession_NotTriedEachFrame()
        {
            var saves = new FakeSaves { SaveError = new IOException("disk full") };
            _rig.Settings.AutosaveMinutes = 0;
            var session = Load(saves);

            StartRun();
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Frame(1f, session, isTick: true);
            var notice = TakeOne();
            Assert.That((notice.Kind, notice.Reason, notice.Exit), Is.EqualTo((SaveNoticeKind.WriteFailed, "disk full", SaveNoticeExit.None)));
            At(2f, session);
            Assert.That(saves.Saves, Is.EqualTo(1), "not tried again each frame");

            StartRun();
            LogAssert.Expect(LogType.Error, new Regex("saving failed"));
            Frame(3f, session, isTick: true);
            Assert.That((saves.Saves, _rig.Notices.IsPending), Is.EqualTo((2, false)), "told once a session");
        }

        /// <summary>The save of an entry restarts the autosave whole, also one that had waited for a frame without a tick.</summary>
        [Test]
        public void RunStart_WhileADueAutosaveWaits_TheNextOneWaitsAgain()
        {
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);
            Frame(60f, session, isTick: true);
            Assert.That(saves.Saves, Is.Zero, "precondition: due, and waiting");
            StartRun();
            Frame(60.1f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1), "precondition: the entry");

            Frame(121f, session, isTick: true);
            Assert.That(saves.Saves, Is.EqualTo(1), "not in the frame of a tick");
            Frame(121f, session, isTick: false);
            Assert.That(saves.Saves, Is.EqualTo(2));
        }

        /// <summary>A due autosave that meets a failed save of an entry waits for its next turn: one failure a frame.</summary>
        [Test]
        public void RunStart_WithTheAutosaveDue_OneWrite([Values] bool isFailing)
        {
            var saves = new FakeSaves { SaveError = isFailing ? new IOException("disk full") : null };
            _rig.Settings.AutosaveMinutes = 1;
            var session = Load(saves);

            StartRun();
            LogAssert.ignoreFailingMessages = isFailing;
            Frame(60f, session, isTick: false);
            LogAssert.ignoreFailingMessages = false;

            Assert.That(saves.Saves, Is.EqualTo(1));
        }

        [Test]
        public void GameWithoutACharacter_NeverWritten_LeavingItIsNoFailure()
        {
            using var sim = new SimTestWorld();
            var saves = new FakeSaves();
            _rig.Settings.AutosaveMinutes = 1;
            var session = _rig.Create(sim, saves);
            sim.Tick();
            session.Tick();

            _rig.Clock.Now = 60f;
            sim.Tick();
            session.LateTick();
            session.LateTick();
            session.SaveIfLoaded();
            Assert.That(session.TrySave(SaveNoticeExit.Quit), Is.True);
            Assert.That((saves.Saves, _rig.Notices.IsPending), Is.EqualTo((0, false)));

            sim.Hire("a", "warrior");
            session.SaveIfLoaded();
            Assert.That(saves.Saves, Is.EqualTo(1), "from the first character on");
        }

        /// <summary>A loaded session at clock 0.</summary>
        private SaveSession Load(FakeSaves saves)
        {
            var session = _rig.Create(_sim, saves);
            _sim.Tick();
            LogAssert.ignoreFailingMessages = true;
            session.Tick();
            LogAssert.ignoreFailingMessages = false;
            Assert.That(_rig.Status.IsDone, Is.True, "precondition: loaded");
            return session;
        }

        /// <summary>As BossRuns leaves it behind in the coming tick.</summary>
        private void StartRun()
        {
            _sim.SetSingleton(new LastRunStart { Tick = _sim.GetSingleton<LastRunStart>().Tick + 1 });
        }

        /// <summary>Two frames at this time: one with a simulation tick, then one without (where a due autosave writes).</summary>
        private void At(float seconds, SaveSession session)
        {
            Frame(seconds, session, isTick: true);
            Frame(seconds, session, isTick: false);
        }

        /// <summary>A frame as the game runs it: the session's Update, the frame's simulation tick if any, then its late update.</summary>
        private void Frame(float seconds, SaveSession session, bool isTick)
        {
            _rig.Clock.Now = seconds;
            session.Tick();
            if (isTick)
            {
                _sim.Tick();
            }

            session.LateTick();
        }

        private SaveNotice TakeOne()
        {
            Assert.That(_rig.Notices.TryTake(out var notice), Is.True, "a notice");
            Assert.That(_rig.Notices.IsPending, Is.False, "only one");
            return notice!;
        }
    }
}
