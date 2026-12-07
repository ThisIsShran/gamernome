using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Speech.Recognition;
using System.Threading;

namespace MinimapMetronome {
    public sealed class BeatEngine : IDisposable {
        readonly object gate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly BeatSchedule schedule = new BeatSchedule();
        readonly Timer timer;
        SoundPlayer player;
        MemoryStream sound;
        int volume = 40, preset;
        bool disposed;
        public event Action BeatPlayed;
        public event Action<string> Failed;
        public BeatEngine() {
            SetVolume(40);
            timer = new Timer(Tick, null, Timeout.Infinite, Timeout.Infinite);
        }
        double Now { get { return clock.Elapsed.TotalSeconds; } }
        public bool Running { get { lock(gate) return schedule.Running; } }
        public int Interval { get { lock(gate) return schedule.Interval; } }
        public double Remaining { get { lock(gate) return schedule.Running ? Math.Max(0, schedule.Next - Now) : schedule.Interval; } }
        void Arm() {
            timer.Change(schedule.Running ? Math.Max(1, (int)Math.Ceiling((schedule.Next - Now) * 1000)) : Timeout.Infinite, Timeout.Infinite);
        }
        public void Start() { lock(gate) { if (disposed) return; schedule.Start(Now); Arm(); } }
        public void Stop() { lock(gate) { if (disposed) return; schedule.Stop(); Arm(); player.Stop(); } }
        public void SetInterval(int seconds) { lock(gate) { if (disposed) return; schedule.SetInterval(seconds, Now); if (seconds == 0) player.Stop(); Arm(); } }
        public void SetVolume(int volume) {
            lock(gate) { if (disposed) return; this.volume = Math.Max(0, Math.Min(500, volume)); RebuildSound(); }
        }
        public int SoundPreset { get { lock(gate) return preset; } }
        public int Volume { get { lock(gate) return volume; } }
        public void SetSound(int preset) {
            if (preset < 0 || preset >= SoftBeat.Names.Length) throw new ArgumentOutOfRangeException("preset");
            lock(gate) { if (disposed) return; this.preset = preset; RebuildSound(); }
        }
        void RebuildSound() {
            lock(gate) {
                if (disposed) return;
                if (player != null) { player.Stop(); player.Dispose(); sound.Dispose(); }
                sound = new MemoryStream(SoftBeat.Create(volume, preset));
                player = new SoundPlayer(sound); player.Load();
            }
        }
        public void Preview() { lock(gate) { if (!disposed) player.Play(); } }
        void Tick(object unused) {
            string failure = null;
            lock(gate) {
                if (disposed) return;
                try {
                    if (schedule.Poll(Now)) { player.Play(); if (BeatPlayed != null) BeatPlayed(); }
                    Arm();
                } catch (Exception ex) { schedule.Stop(); Arm(); failure = ex.Message; }
            }
            if (failure != null && Failed != null) Failed(failure);
        }
        public void Dispose() {
            lock(gate) {
                if (disposed) return; disposed = true;
                timer.Dispose(); schedule.Stop(); player.Stop(); player.Dispose(); sound.Dispose();
            }
        }
    }
    public sealed class OfflineVoice : IDisposable {
        SpeechRecognitionEngine recognizer;
        public event Action<int> Command;
        public event Action<string> Ended;
        public static SpeechRecognitionEngine CreateRecognizer() {
            RecognizerInfo selected = null;
            foreach (var info in SpeechRecognitionEngine.InstalledRecognizers()) {
                if (info.Culture.Name == "en-US") { selected = info; break; }
                if (info.Culture.TwoLetterISOLanguageName == "en") selected = info;
            }
            if (selected == null) throw new InvalidOperationException("An English Windows speech recognizer is not installed.");
            var engine = new SpeechRecognitionEngine(selected);
            var builder = new GrammarBuilder { Culture = selected.Culture };
            builder.Append(new Choices("metronome start", "metronome stop"));
            engine.LoadGrammar(new Grammar(builder));
            return engine;
        }
        public void Start() {
            try {
                recognizer = CreateRecognizer();
                recognizer.SpeechRecognized += delegate(object sender, SpeechRecognizedEventArgs e) {
                    int command = VoiceCommand.Parse(e.Result.Text, e.Result.Confidence);
                    if (command != 0 && Command != null) Command(command);
                };
                recognizer.RecognizeCompleted += delegate(object sender, RecognizeCompletedEventArgs e) {
                    if (Ended != null) Ended(e.Error == null ? "Voice listening ended. Enable it again to retry." : e.Error.Message);
                };
                recognizer.SetInputToDefaultAudioDevice();
                recognizer.RecognizeAsync(RecognizeMode.Multiple);
            } catch { Dispose(); throw; }
        }
        public void Dispose() {
            Command = null; Ended = null;
            if (recognizer != null) { recognizer.Dispose(); recognizer = null; }
        }
    }
}
