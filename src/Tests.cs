using System;
using MinimapMetronome;
class Tests {
    static int count;
    static int Peak(byte[] wave) {
        int peak = 0;
        for (int i = 44; i < wave.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wave, i)));
        return peak;
    }
    static void Check(bool value, string name) {
        if (!value) throw new Exception("FAIL: " + name);
        count++; Console.WriteLine("PASS: " + name);
    }
    static int Main() {
        try {
            var s = new BeatSchedule();
            Check(s.Interval == 10 && !s.Running, "default is 10 seconds, stopped");
            s.Start(100);
            Check(!s.Poll(109.999), "no early first beat");
            Check(s.Poll(110), "first beat at ten seconds");
            Check(!s.Poll(110), "no duplicate beat");
            s.Start(115);
            Check(s.Poll(120), "repeated start does not reset cycle");
            s.Stop();
            Check(!s.Poll(200), "stop cancels future beats");
            s.SetInterval(0, 200); s.Start(200);
            Check(!s.Running && !s.Poll(300), "zero stays paused");
            s.SetInterval(60, 300); s.Start(300);
            Check(!s.Poll(359.999) && s.Poll(360), "60-second upper limit");
            s.SetInterval(1, 361);
            Check(!s.Poll(361.99) && s.Poll(362), "interval change restarts full countdown");
            Check(s.Poll(900) && !s.Poll(900) && s.Next == 901, "long stall emits one cue with no backlog");
            bool rejected = false;
            try { s.SetInterval(-1, 0); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Check(rejected, "negative interval rejected");
            rejected = false;
            try { s.SetInterval(61, 0); } catch (ArgumentOutOfRangeException) { rejected = true; }
            Check(rejected, "interval above 60 rejected");
            Check(VoiceCommand.Parse("metronome start", 0.9f) == 1, "start voice command");
            Check(VoiceCommand.Parse("metronome work", 0.9f) == 0, "retired work command is ignored");
            Check(VoiceCommand.Parse("Metronome Stop", 0.9f) == -1, "stop voice command");
            Check(VoiceCommand.Parse("metronome start", 0.3f) == 0, "uncertain speech ignored");
            Check(VoiceCommand.Parse("work", 1) == 0 && VoiceCommand.Parse(null, 1) == 0, "unrelated speech ignored");
            byte[] wav = SoftBeat.Create(40);
            Check(System.Text.Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" && wav.Length == 15920, "valid short WAV size and header");
            Check(BitConverter.ToInt16(wav, 44) == 0 && BitConverter.ToInt16(wav, wav.Length - 2) == 0, "sound fades from and to silence");
            byte[] silent = SoftBeat.Create(0); bool allSilent = true;
            for (int i = 44; i < silent.Length; i++) if (silent[i] != 0) allSilent = false;
            Check(allSilent, "zero volume is silent");
            int baselinePeak = Peak(SoftBeat.Create(100));
            Check(Math.Abs(Peak(SoftBeat.Create(200)) - baselinePeak * 2) <= 2, "200 percent doubles original signal amplitude");
            Check(Math.Abs(Peak(SoftBeat.Create(300)) - baselinePeak * 3) <= 3, "300 percent triples original signal amplitude");
            Check(Peak(SoftBeat.Create(500)) > Peak(SoftBeat.Create(300)), "500 percent provides real additional gain");
            var hashes = new System.Collections.Generic.HashSet<string>();
            for (int preset = 0; preset < SoftBeat.Names.Length; preset++) {
                byte[] full = SoftBeat.Create(500, preset);
                Check(Peak(full) > 1000 && Peak(full) <= 32111, SoftBeat.Names[preset] + " has headroom at 500 percent");
                Check(Peak(full) > Peak(SoftBeat.Create(300, preset)), SoftBeat.Names[preset] + " boosts above 300 percent");
                Check(BitConverter.ToInt16(full, 44) == 0 && BitConverter.ToInt16(full, full.Length - 2) == 0, SoftBeat.Names[preset] + " fades from and to silence");
                Check(BitConverter.ToInt32(full, 40) == full.Length - 44 && BitConverter.ToInt32(full, 4) == full.Length - 8, SoftBeat.Names[preset] + " has correct WAV lengths");
                Check(Peak(SoftBeat.Create(0, preset)) == 0, SoftBeat.Names[preset] + " mutes fully");
                using (var sha = System.Security.Cryptography.SHA256.Create()) hashes.Add(Convert.ToBase64String(sha.ComputeHash(full)));
            }
            Check(hashes.Count == 8, "eight distinct sounds");
            Console.WriteLine("All " + count + " checks passed."); return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
}
