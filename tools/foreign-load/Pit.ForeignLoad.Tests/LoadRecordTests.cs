using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Pit.ForeignLoad.Tests
{
    public sealed class LoadRecordTests
    {
        private const int Script = 10;
        private const int Game = 20;
        private const int GameChild = 21;
        private const int Browser = 30;
        private const int OtherBrowser = 31;
        private const int Processors = 4;
        private static readonly DateTime Start = new DateTime(2026, 12, 29, 1, 0, 0, DateTimeKind.Utc);

        private LoadRecord _record;

        [SetUp]
        public void SetUp()
        {
            _record = new LoadRecord(Script, Processors);
        }

        [Test]
        public void Load_LeavesOutTheScriptAndAllItStarted()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Browser, 1, "chrome", 0)));
            // 4 processor seconds a second: 1 idle, 2 of the game and its child, 1 of the browser.
            _record.Add(Reading(1, 1, Process(Script, 1, "powershell", 0.5), Process(Game, Script, "Pit", 1), Process(GameChild, Game, "UnityCrashHandler", 0.5), Process(Browser, 1, "chrome", 1)));

            var load = _record.Over(Seconds(0, 1));

            Assert.That(load.CpuAverage, Is.EqualTo(25).Within(0.01));
            Assert.That(load.Culprits.Select(culprit => culprit.Name), Is.EqualTo(new[] { "chrome" }));
        }

        [Test]
        public void Load_CountsAnotherEditorOfTheSameName()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Game, Script, "Unity", 0), Process(Browser, 1, "Unity", 0)));
            _record.Add(Reading(1, 2, Process(Script, 1, "powershell", 0), Process(Game, Script, "Unity", 1), Process(Browser, 1, "Unity", 1)));

            Assert.That(_record.Over(Seconds(0, 1)).CpuAverage, Is.EqualTo(25).Within(0.01));
        }

        [Test]
        public void Load_KeepsAChildWhoseParentEnded()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Game, Script, "Unity", 0), Process(GameChild, Game, "compiler", 0)));
            _record.Add(Reading(1, 0, Process(Script, 1, "powershell", 0), Process(GameChild, Game, "compiler", 4)));

            Assert.That(_record.Over(Seconds(0, 1)).CpuAverage, Is.EqualTo(0).Within(0.01));
        }

        [Test]
        public void Load_AProcessThatGotTheIdOfAnEndedParent_AdoptsNoOlderOne()
        {
            var browser = Process(Browser, Game, "chrome", 0);
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), browser));
            // The game got the id of the browser's parent, which ended long ago.
            browser.CpuTicks = TimeSpan.TicksPerSecond;
            var game = Process(Game, Script, "Pit", 0);
            game.CreateTicks = browser.CreateTicks + 1;
            _record.Add(Reading(1, 3, Process(Script, 1, "powershell", 0), game, browser));

            Assert.That(_record.Over(Seconds(0, 1)).CpuAverage, Is.EqualTo(25).Within(0.01));
        }

        [Test]
        public void Load_AForeignProcessThatGotTheIdOfAnEndedOwnOne_AndItsChild_AreForeign()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Game, Script, "Unity", 0)));
            var browser = Process(Game, 1, "chrome", 0);
            browser.CreateTicks = 5000;
            var child = Process(Browser, Game, "chrome", 0);
            child.CreateTicks = 5001;
            _record.Add(Reading(1, 4, Process(Script, 1, "powershell", 0), browser, child));
            browser.CpuTicks = child.CpuTicks = TimeSpan.TicksPerSecond;
            var reading = Reading(2, 6, Process(Script, 1, "powershell", 0), browser, child);
            reading.Gpu = new List<GpuUse> { new GpuUse { ProcessId = Game, Engine = "3D", Percent = 7 } };
            _record.Add(reading);

            var load = _record.Over(Seconds(1, 2));

            Assert.That(load.CpuAverage, Is.EqualTo(50).Within(0.01));
            Assert.That(load.GpuAverage, Is.EqualTo(7).Within(0.01));
        }

        [Test]
        public void Load_WhenAnOwnProcessEndedBetweenTheReadings_IsWhatTheForeignOnesUsed()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Game, Script, "Pit", 0), Process(Browser, 1, "chrome", 0)));
            // The game took 2 processors until it quit; its last times are nobody's any more.
            _record.Add(Reading(1, 1, Process(Script, 1, "powershell", 0), Process(Browser, 1, "chrome", 1)));

            Assert.That(_record.Over(Seconds(0, 1)).CpuAverage, Is.EqualTo(25).Within(0.01));
        }

        [Test]
        public void Load_CountsWorkOfProcessesThatCameAndWentBetweenTheReadings_AsUnattributed()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0)));
            _record.Add(Reading(1, 2, Process(Script, 1, "powershell", 0)));

            var load = _record.Over(Seconds(0, 1));

            Assert.That(load.CpuAverage, Is.EqualTo(50).Within(0.01));
            Assert.That(load.Culprits.Single().Name, Is.EqualTo(LoadRecord.Unattributed));
            Assert.That(load.Culprits.Single().Cpu, Is.EqualTo(50).Within(0.01));
        }

        [Test]
        public void Over_TakesOnlyTheMeasuredTime()
        {
            AddBrowserSeconds(4, 0, 2, 4);

            var load = _record.Over(Seconds(1, 3));

            Assert.That(load.CpuAverage, Is.EqualTo(25).Within(0.01), "of the seconds with 0 and with 2 of 4 processors");
            Assert.That(load.CpuPeak, Is.EqualTo(50).Within(0.01));
        }

        [Test]
        public void Over_WeighsAReadingByItsMeasuredPart()
        {
            AddBrowserSeconds(4, 0);

            Assert.That(_record.Over(Seconds(0.5, 2)).CpuAverage, Is.EqualTo(100.0 / 3).Within(0.01));
        }

        [Test]
        public void Over_SeveralStretches_LeavesOutTheTimeBetweenThem()
        {
            AddBrowserSeconds(0, 4, 0);

            var load = _record.Over(new[] { new Stretch(Start, Start.AddSeconds(1)), new Stretch(Start.AddSeconds(2), Start.AddSeconds(3)) });

            Assert.That(load.CpuAverage, Is.EqualTo(0).Within(0.01));
            Assert.That(load.Seconds, Is.EqualTo(2).Within(0.01));
        }

        [Test]
        public void Over_StretchesThatOverlap_CountTheirTimeOnce()
        {
            AddBrowserSeconds(4, 0);

            // Two sets of frames that take turns.
            var load = _record.Over(new[] { new Stretch(Start, Start.AddSeconds(2)), new Stretch(Start, Start.AddSeconds(1)) });

            Assert.That(load.CpuAverage, Is.EqualTo(50).Within(0.01));
            Assert.That(load.Seconds, Is.EqualTo(2).Within(0.01));
        }

        [Test]
        public void Over_TimeWithoutReadings_IsUnknown()
        {
            AddBrowserSeconds(4);

            var load = _record.Over(Seconds(5, 6));

            Assert.That(load.IsKnown, Is.False);
            Assert.That(load.Culprits, Is.Empty);
        }

        [Test]
        public void Gpu_IsTheBusiestEnginesForeignShare()
        {
            var processes = new[] { Process(Script, 1, "powershell", 0), Process(Game, Script, "Pit", 0), Process(Browser, 1, "chrome", 0), Process(OtherBrowser, 1, "dwm", 0) };
            _record.Add(Reading(0, 0, processes));
            var reading = Reading(1, 4, processes);
            reading.Gpu = new List<GpuUse>
            {
                new GpuUse { ProcessId = Game, Engine = "card 3D", Percent = 60 },
                new GpuUse { ProcessId = Browser, Engine = "card 3D", Percent = 10 },
                new GpuUse { ProcessId = OtherBrowser, Engine = "card 3D", Percent = 5 },
                new GpuUse { ProcessId = Browser, Engine = "card VideoDecode", Percent = 12 },
            };
            _record.Add(reading);

            var load = _record.Over(Seconds(0, 1));

            Assert.That(load.GpuAverage, Is.EqualTo(15).Within(0.01));
            Assert.That(load.Culprits[0].Name, Is.EqualTo("chrome"));
            Assert.That(load.Culprits[0].Gpu, Is.EqualTo(12).Within(0.01), "its own busiest engine");
        }

        [Test]
        public void Gpu_WithoutACounter_IsUnknown()
        {
            AddBrowserSeconds(4);

            Assert.That(_record.Over(Seconds(0, 1)).GpuAverage, Is.NaN);
        }

        [Test]
        public void Culprits_AreAddedUpByName_TheThreeHeaviestFirst()
        {
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(30, 1, "chrome", 0), Process(31, 1, "chrome", 0), Process(32, 1, "Discord", 0), Process(33, 1, "MsMpEng", 0), Process(34, 1, "dwm", 0)));
            _record.Add(Reading(1, 0.7, Process(Script, 1, "powershell", 0), Process(30, 1, "chrome", 0.8), Process(31, 1, "chrome", 0.8), Process(32, 1, "Discord", 1.2), Process(33, 1, "MsMpEng", 0.4), Process(34, 1, "dwm", 0.1)));

            var culprits = _record.Over(Seconds(0, 1)).Culprits;

            Assert.That(culprits.Select(culprit => culprit.Name), Is.EqualTo(new[] { "chrome", "Discord", "MsMpEng" }));
            Assert.That(culprits[0].Cpu, Is.EqualTo(40).Within(0.01));
        }

        /// <summary>Seconds in each of which the browser takes some of the processors.</summary>
        private void AddBrowserSeconds(params double[] processors)
        {
            double sum = 0;
            double idle = 0;
            _record.Add(Reading(0, 0, Process(Script, 1, "powershell", 0), Process(Browser, 1, "chrome", 0)));
            for (int i = 0; i < processors.Length; i++)
            {
                sum += processors[i];
                idle += Processors - processors[i];
                _record.Add(Reading(i + 1, idle, Process(Script, 1, "powershell", 0), Process(Browser, 1, "chrome", sum)));
            }
        }

        private Stretch[] Seconds(double from, double to)
        {
            return new[] { new Stretch(Start.AddSeconds(from), Start.AddSeconds(to)) };
        }

        private LoadReading Reading(double second, double idleSeconds, params ProcessTime[] processes)
        {
            return new LoadReading { Time = Start.AddSeconds(second), IdleTicks = Ticks(idleSeconds), Processes = new List<ProcessTime>(processes) };
        }

        private ProcessTime Process(int id, int parent, string name, double cpuSeconds)
        {
            return new ProcessTime { Id = id, ParentId = parent, Name = name, CreateTicks = 1000 + id, CpuTicks = Ticks(cpuSeconds) };
        }

        private long Ticks(double seconds)
        {
            return (long)(seconds * TimeSpan.TicksPerSecond);
        }
    }
}
