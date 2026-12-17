using System;
using System.Collections.Generic;
using System.IO;
using NAudio.Wave;

namespace ASTStudio.Models;

public sealed record AudioDeviceOption(int DeviceNumber, string DisplayName);

public sealed class SoundboardService : IDisposable
{
    private readonly object _lock = new();
    private readonly List<(WaveOutEvent Output, AudioFileReader Reader)> _active = new();

    public static List<AudioDeviceOption> GetOutputDevices()
    {
        var list = new List<AudioDeviceOption>
        {
            new(-1, "Predefinido do Windows (Default)")
        };

        try
        {
            int count = WaveOut.DeviceCount;
            for (int i = 0; i < count; i++)
            {
                var caps = WaveOut.GetCapabilities(i);
                list.Add(new AudioDeviceOption(i, $"{i + 1}. {caps.ProductName}"));
            }
        }
        catch { }

        return list;
    }

    public (bool Ok, string Message) PlayPad(SoundboardPad pad, double masterVolume, int deviceNumber)
    {
        if (string.IsNullOrWhiteSpace(pad.FilePath) || !File.Exists(pad.FilePath))
            return (false, $"Ficheiro de audio nao encontrado para '{pad.Name}'.");

        try
        {
            int dev = deviceNumber >= WaveOut.DeviceCount ? -1 : deviceNumber;
            float vol = (float)Math.Clamp(pad.Volume * masterVolume, 0.0, 1.0);

            var reader = new AudioFileReader(pad.FilePath) { Volume = vol };
            var output = new WaveOutEvent { DeviceNumber = dev };
            output.Init(reader);

            var pair = (output, reader);
            lock (_lock) { _active.Add(pair); }

            output.PlaybackStopped += (_, _) =>
            {
                lock (_lock) { _active.Remove(pair); }
                try { output.Dispose(); } catch { }
                try { reader.Dispose(); } catch { }
            };

            output.Play();
            return (true, $"A reproduzir: {pad.Name}");
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao reproduzir '{pad.Name}': {ex.Message}");
        }
    }

    public void StopAll()
    {
        List<(WaveOutEvent Output, AudioFileReader Reader)> copy;
        lock (_lock)
        {
            copy = new List<(WaveOutEvent, AudioFileReader)>(_active);
            _active.Clear();
        }

        foreach (var (output, reader) in copy)
        {
            try { output.Stop(); } catch { }
            try { output.Dispose(); } catch { }
            try { reader.Dispose(); } catch { }
        }
    }

    public void Dispose() => StopAll();
}
