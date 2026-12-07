using System;
using System.IO;
using System.Text;
namespace MinimapMetronome {
    public sealed class BeatSchedule {
        public int Interval { get; private set; }
        public bool Running { get; private set; }
        public double Next { get; private set; }
        public BeatSchedule() { Interval = 10; }
        public void SetInterval(int seconds, double now) {
            if (seconds < 0 || seconds > 60) throw new ArgumentOutOfRangeException("seconds");
            Interval = seconds;
            if (seconds == 0) Stop();
            else if (Running) Next = now + seconds;
        }
        public void Start(double now) {
            if (Running || Interval == 0) return;
            Running = true; Next = now + Interval;
        }
        public void Stop() { Running = false; }
        public bool Poll(double now) {
            if (!Running || now < Next) return false;
            Next += Interval;
            if (Next <= now) Next = now + Interval;
            return true;
        }
    }
    public static class VoiceCommand {
        public static int Parse(string text, float confidence) {
            if (confidence < 0.65f || text == null) return 0;
            if (String.Equals(text.Trim(), "metronome start", StringComparison.OrdinalIgnoreCase)) return 1;
            if (String.Equals(text.Trim(), "metronome stop", StringComparison.OrdinalIgnoreCase)) return -1;
            return 0;
        }
    }
    public static class SoftBeat {
        public static readonly string[] Names = { "Soft tick", "Low pulse", "Woodblock", "Bell", "Chime", "Glass drop", "Muted click", "Warm gong" };
        public static byte[] Create(int volume) {
            return Create(volume, 0);
        }
        public static byte[] Create(int volume, int preset) {
            volume = Math.Max(0, Math.Min(500, volume));
            if (preset < 0 || preset >= Names.Length) throw new ArgumentOutOfRangeException("preset");
            const int rate = 44100;
            int[] lengths = { 7938, 10584, 5292, 18522, 19845, 10584, 3528, 24255 };
            double[] decays = { 28, 20, 42, 12, 10, 18, 65, 7 };
            int samples = lengths[preset];
            uint noiseState = 197;
            using (var stream = new MemoryStream()) using (var writer = new BinaryWriter(stream)) {
                writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
                writer.Write((short)1); writer.Write((short)1); writer.Write(rate);
                writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                for (int i = 0; i < samples; i++) {
                    double t = (double)i / rate;
                    double attack = Math.Min(1, t / 0.008);
                    double release = Math.Min(1, (samples - 1.0 - i) / (rate * 0.03));
                    double envelope = attack * release * Math.Exp(-t * decays[preset]);
                    double tone = Math.Sin(2 * Math.PI * 660 * t) * 0.85 + Math.Sin(2 * Math.PI * 990 * t) * 0.15;
                    if (preset == 1) tone = Math.Sin(2 * Math.PI * 220 * t) * 0.85 + Math.Sin(2 * Math.PI * 440 * t) * 0.15;
                    if (preset == 2) tone = Math.Sin(2 * Math.PI * 460 * t) * 0.6 + Math.Sin(2 * Math.PI * 1130 * t) * 0.3 + Math.Sin(2 * Math.PI * 1870 * t) * 0.1;
                    if (preset == 3) tone = Math.Sin(2 * Math.PI * 880 * t) * 0.72 + Math.Sin(2 * Math.PI * 1763 * t) * 0.2 + Math.Sin(2 * Math.PI * 2635 * t) * 0.08;
                    if (preset == 4) tone = Math.Sin(2 * Math.PI * 1046.5 * t) * 0.65 + Math.Sin(2 * Math.PI * 1568 * t) * 0.35;
                    if (preset == 5) tone = Math.Sin(2 * Math.PI * (1500 * t - 1800 * t * t));
                    if (preset == 6) {
                        noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
                        double noise = noiseState / (double)UInt32.MaxValue * 2 - 1;
                        tone = Math.Sin(2 * Math.PI * 1200 * t) * 0.6 + noise * 0.4;
                    }
                    if (preset == 7) tone = Math.Sin(2 * Math.PI * 196 * t) * 0.65 + Math.Sin(2 * Math.PI * 293.7 * t) * 0.23 + Math.Sin(2 * Math.PI * 497 * t) * 0.12;
                    double sample = 0.36 * volume / 100.0 * envelope * tone;
                    // Preserve quiet samples; smoothly compress peaks before PCM conversion.
                    double magnitude = Math.Abs(sample);
                    if (magnitude > 0.9) sample = Math.Sign(sample) * (0.9 + 0.08 * Math.Tanh((magnitude - 0.9) / 0.08));
                    writer.Write((short)(32767 * sample));
                }
                return stream.ToArray();
            }
        }
    }
}
