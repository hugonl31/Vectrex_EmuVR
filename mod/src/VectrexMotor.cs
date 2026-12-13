// VectrexStereo - the 3D Imager's motor sound, head-locked.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The Vectrex_EMU core (0.38 / 0.39) leaves the motor out of RetroArch's mix and writes, every refresh while a 3D Imager game runs (and
// once with imager 0 at its end),
//   imager <0|1> speed <turns/s> turn <phase> gain <g>
// into the overlay sheet (VECTREX_SHEET). Here a 2D AudioSource (spatialBlend 0 - not from the console, not moving with the head: the
// goggles' motor is on the player's head) loops UserData/VectrexStereo/imager_motor_loop.wav (the core's own noise without the swell),
// volume = gain x swell(turn) x look.txt motor (default 1), pitch 1; turn is advanced locally by speed x dt between the sheet's updates;
// silent at imager 0 / gain 0. T is the swell table: the relative level over one turn, in 64 steps.
// When the game stops (imager 0, or the sheet no longer rewritten: switched off, cartridge out, the console gone - RetroArch then
// stops and may never write its imager 0) the disc coasts like a flywheel: speed (1 + k) e^(-t/tau) - k of the running speed (air drag
// plus a little dry friction, k 0.1), a real stop after exactly look.txt motorspindown seconds (default 12; tau = motorspindown / ln 11,
// half speed after a quarter of it). The angle is that curve's integral, so where the disc rests is exact. The hum keeps its pitch (the
// loop is never played faster or slower); only the once-a-turn swell slows with the disc, and the volume falls with the speed. Then it is
// silent until a 3D Imager game runs again. StopTurn keeps where the disc stopped (VectrexImagerStart.cs).
using System; using System.IO; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Motor {
    static readonly float[] T = { 0.865594f, 0.886063f, 0.899026f, 0.907738f, 0.915932f, 0.932735f, 0.966325f, 1.022351f, 1.102429f, 1.200490f, 1.305302f, 1.401616f, 1.477615f, 1.521025f, 1.529218f, 1.503011f,
        1.450901f, 1.382666f, 1.309235f, 1.241405f, 1.186399f, 1.150249f, 1.130742f, 1.125759f, 1.129208f, 1.132900f, 1.131417f, 1.121770f, 1.104363f, 1.081118f, 1.055076f, 1.029578f,
        1.007594f, 0.988349f, 0.972253f, 0.960386f, 0.949478f, 0.939359f, 0.928914f, 0.916761f, 0.902669f, 0.886738f, 0.869126f, 0.851556f, 0.834898f, 0.819631f, 0.806960f, 0.796188f,
        0.787581f, 0.781216f, 0.776404f, 0.772352f, 0.768902f, 0.765335f, 0.760927f, 0.755484f, 0.751071f, 0.747687f, 0.747706f, 0.753482f, 0.765461f, 0.785068f, 0.811403f, 0.839808f };
    public static float level = 1f;   // (look.txt motor: x the core's own level; 0 = off)
    const string WAV = "UserData/VectrexStereo/imager_motor_loop.wav";
    static AudioSource src; static bool tried; static float nextRead, lastT, turn, speed, gain; static int imager; static string lastLine = ""; static int logs, reads, misses, dbg;
    public static float Swell(float tu) { float e = (tu - Mathf.Floor(tu)) * 64f; int i = (int) Mathf.Floor(e); float f = e - i; return T[i % 64] * (1 - f) + T[(i + 1) % 64] * f; }
    static float lastFresh = -10f; static DateTime sheetStamp; static bool spin; static float s0, sp, spGain; static float lastSpeed, lastGain;
    // the coast: started at c0 from turn cTurn0 at s0 turns/s, standstill after cT s; k = dry friction / (drag at s0)
    const double K = 0.1; static double cT, cTau, cTurn0; static float c0;
    static double Ratio(double e) { return e >= cT ? 0.0 : Math.Max(0.0, (1 + K) * Math.Exp(-e / cTau) - K); }   // speed / s0, e seconds into the coast
    static double Turns(double e) { e = Math.Min(Math.Max(e, 0.0), cT); return (1 + K) * cTau * (1 - Math.Exp(-e / cTau)) - K * e; }   // turns / s0 covered by then
    static float Frac(double x) { return (float) (x - Math.Floor(x)); }
    public static bool Coasting { get { return spin; } }
    public static float RestAhead { get { return spin ? Frac(cTurn0 + s0 * Turns(cT)) : turn; } }   // (where the coasting disc will stand - VectrexImagerStart.cs)
    public static float StopTurn = -1f;   // where the disc stopped after its last spin-down, 0..1 of a turn (the next power-on's colours, VectrexImagerStart.cs)
    static bool Fresh { get { return Time.unscaledTime - lastFresh < 0.6f; } }   // the core rewrites the sheet every refresh while an Imager game runs
    public static bool ImagerOn { get { return imager == 1 && Fresh; } }
    public static float Speed { get { return ImagerOn ? speed : 0f; } }   // the disc's speed (for SpinUp); ImagerOn also switches the picture pass (VectrexImagerClean.cs)
    public static string State { get { return "imager " + imager + ", speed " + speed.ToString("0.###") + ", turn " + turn.ToString("0.####") + ", gain " + gain.ToString("0.######") + ", playing " + (src != null && src.isPlaying) + ", volume " + (src != null ? src.volume.ToString("0.######") : "-"); } }
    public static void Tick(string sheetFile) {
        try {
            float t = Time.unscaledTime, dt = Mathf.Clamp(t - lastT, 0f, 0.25f); lastT = t;
            if (t >= nextRead) { nextRead = t + 0.05f; var cur = Environment.GetEnvironmentVariable("VECTREX_SHEET"); if (string.IsNullOrEmpty(cur)) cur = sheetFile; if (cur != null) Read(cur); }   // (the running console's own channel: set when its RetroArch starts - not the shared sheet)
            // the disc, also without sound: its resting angle decides the next power-on's colours (VectrexImagerStart.cs)
            bool run = ImagerOn && speed > 0f, on = run && gain > 0f && level > 0f;
            if (run) { turn = (turn + speed * dt) % 1f; lastSpeed = speed; lastGain = gain; if (spin) { spin = false; if (logs++ < 20) MelonLogger.Msg("imager motor: running again during the spin-down"); } }
            else if (!ImagerOn && !spin && lastSpeed > 0f) {   // the game stopped (imager 0, or the sheet no longer written) while the disc turned: it coasts, or stops at once
                if (AbsLook.motorSpinDown <= 0f) Rest("stopped at once (motorspindown 0)");
                else { spin = true; s0 = Mathf.Max(lastSpeed, 1f); sp = s0; spGain = lastGain; c0 = t; cTurn0 = turn; cT = AbsLook.motorSpinDown; cTau = cT / Math.Log(1 + 1 / K);
                       if (logs++ < 20) MelonLogger.Msg("imager motor: spinning down from " + s0.ToString("0.#") + " turns/s - a flywheel's coast, standstill after " + cT.ToString("0.#") + " s and " + (s0 * Turns(cT)).ToString("0.#") + " turns (half speed after " + (cTau * Math.Log(2 * (1 + K) / (1 + 2 * K))).ToString("0.0") + " s); the hum's pitch kept, its per-turn swell slowing"); }
            }
            float r = 1f;
            if (spin) {   // the disc coasts: the flywheel curve and its exact angle; the hum's pitch stays
                double e = t - c0; r = (float) Ratio(e); sp = s0 * r; turn = Frac(cTurn0 + s0 * Turns(e));
                if (e >= cT) Rest("stopped after " + e.ToString("0.0") + " s of coasting");
            }
            // the sound
            if (on && src == null && !tried) { MelonLogger.Msg("imager motor: starting - " + State); Make(); }
            if (src == null) return;
            if (on) {   // a 3D Imager game runs: the core's level and phase, normal pitch
                src.pitch = 1f; src.volume = Mathf.Clamp01(gain * Swell(turn) * level);
                if (!src.isPlaying) { src.Play(); if (logs++ < 20) MelonLogger.Msg("imager motor: on - " + State); }
            } else if (spin && level > 0f) { src.pitch = 1f; src.volume = Mathf.Clamp01(spGain * Swell(turn) * level * r); }   // the pitch kept; the volume x the speed ratio
            else if (src.isPlaying) { src.Stop(); if (logs++ < 20) MelonLogger.Msg("imager motor: off"); }
        } catch (Exception e) { if (logs++ < 20) MelonLogger.Error("imager motor: " + e.Message); }
    }
    static void Rest(string how) {   // the disc stands: where, kept for the console's next power-on
        spin = false; lastSpeed = 0f; StopTurn = turn; ImagerStart.Stopped(turn);
        if (logs++ < 20) MelonLogger.Msg("imager motor: " + how + ", disc at " + StopTurn.ToString("0.###") + " of a turn");
    }
    static void Read(string f) {
        try { var mt = File.GetLastWriteTimeUtc(f); if (mt != sheetStamp) { sheetStamp = mt; lastFresh = Time.unscaledTime; } } catch { }
        string all; try { using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var sr = new StreamReader(fs)) all = sr.ReadToEnd(); } catch { return; }   // (the core moves its .tmp over it: a miss is retried next read)
        int k = all.IndexOf("imager "); if (k < 0) { if (misses++ == 0) MelonLogger.Msg("imager motor: no imager line yet in " + f + " (" + all.Length + " chars)"); return; } int e = all.IndexOf('\n', k); string line = (e < 0 ? all.Substring(k) : all.Substring(k, e - k)).Trim();
        if (line == lastLine) return; lastLine = line; if (reads++ < 6) MelonLogger.Msg("imager motor: sheet line \"" + line + "\"");
        var p = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); int im = imager; float sp = speed, tu = turn, g = gain;
        for (int i = 0; i + 1 < p.Length; i += 2) {
            float v; if (!float.TryParse(p[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
            switch (p[i]) { case "imager": im = (int) v; break; case "speed": sp = v; break; case "turn": tu = v; break; case "gain": g = v; break; }
        }
        imager = im; speed = sp; turn = tu - Mathf.Floor(tu); gain = g;   // (the core's phase: re-synced at every update, advanced locally between)
    }
    static void Make() {
        tried = true;
        try {
            var b = File.ReadAllBytes(WAV); int ch = BitConverter.ToInt16(b, 22), rate = BitConverter.ToInt32(b, 24), bits = BitConverter.ToInt16(b, 34);
            int pos = 12, dataAt = -1, dataLen = 0; while (pos + 8 <= b.Length) { string id = System.Text.Encoding.ASCII.GetString(b, pos, 4); int len = BitConverter.ToInt32(b, pos + 4); if (id == "data") { dataAt = pos + 8; dataLen = Math.Min(len, b.Length - dataAt); break; } pos += 8 + len + (len & 1); }
            if (dataAt < 0 || bits != 16) throw new Exception("not a 16-bit PCM wav (bits " + bits + ")");
            int n = dataLen / 2 / ch; var data = new float[n * 2];   // (as a STEREO clip, the mono sample in both channels: Unity pans a mono 2D source at -3 dB per channel, RetroArch put the motor at full level in both - so the level is the core's)
            for (int i = 0; i < n; i++) { float l = BitConverter.ToInt16(b, dataAt + (i * ch) * 2) / 32768f, r = ch > 1 ? BitConverter.ToInt16(b, dataAt + (i * ch + 1) * 2) / 32768f : l; data[2 * i] = l; data[2 * i + 1] = r; }
            var clip = AudioClip.Create("vectrex_imager_motor", n, 2, rate, false); clip.SetData(data, 0);
            var go = new GameObject("vectrex_imager_motor"); UnityEngine.Object.DontDestroyOnLoad(go);
            src = go.AddComponent<AudioSource>(); src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.pitch = 1f; src.playOnAwake = false; src.volume = 0f; src.priority = 64; src.dopplerLevel = 0f;
            MelonLogger.Msg("imager motor: the loop " + WAV + " - " + n + " samples (" + ch + " ch -> stereo) at " + rate + " Hz (" + (n / (float) rate).ToString("0.000") + " s), a 2D source (head-locked), volume = gain x swell x " + level);
        } catch (Exception e) { MelonLogger.Error("imager motor: no loop (" + e.Message + ") - silent"); src = null; }
    }
}
}
