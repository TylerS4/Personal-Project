# Placeholder radio voice for Pit Stop VR, generated on this machine with Windows TTS (System.Speech / SAPI).
# Reads voice_lines.tsv (next to this script: id <tab> text <tab> optional tts spelling) and writes one
# mono 16-bit 22.05 kHz WAV per line: <OutDir>/vo_<id>.wav, silence trimmed, peak normalised.
#
# Run (Windows PowerShell 5.1):
#   powershell -NoProfile -ExecutionPolicy Bypass -File ArtSource/Voice/generate_placeholder_voice.ps1
# or in Unity: Tools > Pit Stop > Voice > Generate Placeholder Clips.
#
# A line that already has a real recording next to this script (vo_<id>.wav/.ogg/.mp3) is skipped, so the
# placeholder never overwrites an imported recording. -Force renders every line anyway.
param(
    [string]$OutDir = "Assets/Audio/Voice",   # relative to the project root (two folders above this script)
    [string]$Voice = "",                      # installed voice name; default: first male en voice, else the system default
    [int]$Rate = 2,                           # -10..10; a little faster than normal for a radio feel
    [switch]$Force
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
if (-not [System.IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path $root $OutDir }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

Add-Type -AssemblyName System.Speech

# Small C# helper: trim silence, normalise the peak, short fades, write a PCM WAV.
Add-Type -TypeDefinition @'
using System;
using System.IO;
public static class PitVoiceWav
{
    // pcm = raw mono 16-bit samples. Returns the clip length in seconds (0 = nothing but silence).
    public static double TrimAndWrite(byte[] pcm, int sampleRate, string path, double peak)
    {
        int n = pcm.Length / 2;
        short[] s = new short[n];
        Buffer.BlockCopy(pcm, 0, s, 0, n * 2);
        const int threshold = 250;                      // about -42 dBFS
        int first = 0, last = n - 1, max = 1;
        while (first < n && Math.Abs((int)s[first]) < threshold) first++;
        while (last > first && Math.Abs((int)s[last]) < threshold) last--;
        if (first >= n) return 0;
        first = Math.Max(0, first - sampleRate / 100);          // keep 10 ms before the first sound
        last = Math.Min(n - 1, last + sampleRate * 4 / 100);    // and 40 ms of tail
        int len = last - first + 1;
        for (int i = first; i <= last; i++) max = Math.Max(max, Math.Abs((int)s[i]));
        double gain = peak * 32767.0 / max;
        int fade = sampleRate * 5 / 1000;                       // 5 ms fades: no clicks when clips are chained
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write(new char[] { 'R', 'I', 'F', 'F' }); w.Write(36 + len * 2);
            w.Write(new char[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' }); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(sampleRate); w.Write(sampleRate * 2);
            w.Write((short)2); w.Write((short)16);
            w.Write(new char[] { 'd', 'a', 't', 'a' }); w.Write(len * 2);
            for (int i = 0; i < len; i++)
            {
                double g = gain;
                if (i < fade) g *= (double)i / fade;
                if (len - 1 - i < fade) g *= (double)(len - 1 - i) / fade;
                w.Write((short)Math.Round(s[first + i] * g));
            }
        }
        return (double)len / sampleRate;
    }
}
'@

$sampleRate = 22050
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo($sampleRate,
    [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)

$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
if ($Voice -eq "") {
    $male = $synth.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.Name -like "en*" -and $_.VoiceInfo.Gender -eq "Male" } | Select-Object -First 1
    if ($male) { $Voice = $male.VoiceInfo.Name }
}
if ($Voice -ne "") { $synth.SelectVoice($Voice) }
$synth.Rate = $Rate
$synth.Volume = 100
Write-Output ("Voice: " + $synth.Voice.Name + "  rate " + $Rate + "  -> " + $OutDir)

$written = 0; $skipped = 0
foreach ($line in Get-Content (Join-Path $PSScriptRoot "voice_lines.tsv") -Encoding UTF8) {
    if ($line.Trim() -eq "" -or $line.StartsWith("#")) { continue }
    $cols = $line.Split("`t")
    $id = $cols[0].Trim()
    $text = $cols[1].Trim()
    if ($cols.Length -gt 2 -and $cols[2].Trim() -ne "") { $text = $cols[2].Trim() }   # tts spelling

    if (-not $Force) {
        $recorded = $false
        foreach ($ext in "wav", "ogg", "mp3") { if (Test-Path (Join-Path $PSScriptRoot "vo_$id.$ext")) { $recorded = $true } }
        if ($recorded) { Write-Output "vo_$id  skipped (recording in ArtSource/Voice)"; $skipped++; continue }
    }

    $stream = New-Object System.IO.MemoryStream
    $synth.SetOutputToAudioStream($stream, $format)     # raw PCM, no header (the helper writes the WAV)
    $synth.Speak($text)
    $synth.SetOutputToNull()
    $seconds = [PitVoiceWav]::TrimAndWrite($stream.ToArray(), $sampleRate, (Join-Path $OutDir "vo_$id.wav"), 0.89)
    $stream.Dispose()
    if ($seconds -le 0) { Write-Error "vo_${id}: the voice produced only silence" }
    Write-Output ("vo_{0}.wav  {1:0.00} s  ""{2}""" -f $id, $seconds, $text)
    $written++
}
$synth.Dispose()
Write-Output "Done: $written written, $skipped skipped."
