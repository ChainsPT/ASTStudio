using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace ASTStudio.Models;

public enum StudioSoundKind
{
    SubOrRaid,
    Donation,
    HealthWarning,
    Confirm
}

public sealed class StudioAlertService : IDisposable
{
    private const uint SndAsync = 0x0001;
    private const uint SndNoDefault = 0x0002;
    private const uint SndMemory = 0x0004;

    [DllImport("winmm.dll", SetLastError = true)]
    private static extern bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    private readonly Dictionary<StudioSoundKind, IntPtr> _buffers = new();

    public StudioAlertService()
    {
        _buffers[StudioSoundKind.SubOrRaid] = AllocWav(new[] { (587.33, 95, 0.14), (880.0, 140, 0.14) });
        _buffers[StudioSoundKind.Donation] = AllocWav(new[] { (659.25, 85, 0.15), (783.99, 85, 0.15), (1046.50, 170, 0.15) });
        _buffers[StudioSoundKind.HealthWarning] = AllocWav(new[] { (440.0, 110, 0.16), (0.0, 50, 0.0), (349.23, 150, 0.16) });
        _buffers[StudioSoundKind.Confirm] = AllocWav(new[] { (740.0, 75, 0.10) });
    }

    public void Play(StudioSoundKind kind)
    {
        if (_buffers.TryGetValue(kind, out var ptr) && ptr != IntPtr.Zero)
        {
            try { PlaySound(ptr, IntPtr.Zero, SndMemory | SndAsync | SndNoDefault); } catch { }
        }
    }

    private static IntPtr AllocWav((double Freq, int Ms, double Amp)[] notes)
    {
        const int sampleRate = 22050;
        using var pcm = new MemoryStream();
        using var bw = new BinaryWriter(pcm);

        foreach (var (freq, ms, amp) in notes)
        {
            int count = (int)(sampleRate * (ms / 1000.0));
            int fade = Math.Min(count / 4, (int)(sampleRate * 0.012));

            for (int i = 0; i < count; i++)
            {
                double env = 1.0;
                if (fade > 0)
                {
                    if (i < fade) env = i / (double)fade;
                    else if (i > count - fade) env = (count - i) / (double)fade;
                }

                double val = freq <= 0 ? 0 : Math.Sin(2.0 * Math.PI * freq * i / sampleRate) * amp * env;
                short sample = (short)Math.Clamp(val * short.MaxValue, short.MinValue, short.MaxValue);
                bw.Write(sample);
            }
        }

        byte[] data = pcm.ToArray();
        using var wav = new MemoryStream(44 + data.Length);
        using var hw = new BinaryWriter(wav);

        hw.Write(new[] { 'R', 'I', 'F', 'F' });
        hw.Write(36 + data.Length);
        hw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
        hw.Write(16);
        hw.Write((short)1);
        hw.Write((short)1);
        hw.Write(sampleRate);
        hw.Write(sampleRate * 2);
        hw.Write((short)2);
        hw.Write((short)16);
        hw.Write(new[] { 'd', 'a', 't', 'a' });
        hw.Write(data.Length);
        hw.Write(data);

        byte[] full = wav.ToArray();
        IntPtr ptr = Marshal.AllocHGlobal(full.Length);
        Marshal.Copy(full, 0, ptr, full.Length);
        return ptr;
    }

    public void Dispose()
    {
        try { PlaySound(IntPtr.Zero, IntPtr.Zero, 0); } catch { }
        foreach (var ptr in _buffers.Values)
        {
            if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
        }
        _buffers.Clear();
    }
}
