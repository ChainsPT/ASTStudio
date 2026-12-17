using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ASTStudio.Models;

public sealed class ObsAudioInput
{
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public bool IsMuted { get; set; }
    public double VolumeMul { get; set; } = 1.0;
    public double VolumeDb { get; set; }
}

public sealed class ObsSceneItem
{
    public int SceneItemId { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
}

public sealed class ObsStateSnapshot
{
    public bool IsConnected { get; set; }
    public bool IsStreaming { get; set; }
    public bool IsRecording { get; set; }
    public bool IsReplayBufferActive { get; set; }
    public string CurrentScene { get; set; } = string.Empty;
    public List<string> Scenes { get; set; } = new();
    public List<ObsAudioInput> AudioInputs { get; set; } = new();
    public List<ObsSceneItem> SceneItems { get; set; } = new();
    public double ActiveFps { get; set; }
    public double CpuUsage { get; set; }
    public long SkippedFrames { get; set; }
    public long TotalFrames { get; set; }
}

public sealed class ObsWebSocketService : IDisposable
{
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _stateLock = new();
    private readonly ObsStateSnapshot _state = new();
    private readonly Dictionary<string, ObsAudioInput> _audioMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _inputKinds = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, (string Type, string Target)> _pendingReqs = new();

    public bool IsConnected => _state.IsConnected;

    public event Action<ObsStateSnapshot>? StateUpdated;
    public event Action<string, bool>? StatusChanged;

    public async Task ConnectAsync(string url, string password)
    {
        Disconnect();

        if (string.IsNullOrWhiteSpace(url))
            url = "ws://127.0.0.1:4455";

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        try
        {
            _ws = new ClientWebSocket();
            await _ws.ConnectAsync(new Uri(url.Trim()), ct);
            _ = Task.Run(() => ReceiveLoopAsync(password ?? string.Empty, ct), ct);
        }
        catch (Exception ex)
        {
            lock (_stateLock) { _state.IsConnected = false; }
            StatusChanged?.Invoke($"OBS nao detetado ({ex.Message})", false);
            NotifyState();
        }
    }

    public void Disconnect()
    {
        lock (_stateLock)
        {
            _state.IsConnected = false;
            _state.IsStreaming = false;
            _state.IsRecording = false;
            _state.IsReplayBufferActive = false;
            _state.Scenes.Clear();
            _state.SceneItems.Clear();
            _audioMap.Clear();
            _inputKinds.Clear();
        }
        _pendingReqs.Clear();
        try { _cts?.Cancel(); } catch { }
        try { _ws?.Dispose(); } catch { }
        _ws = null;
        _cts?.Dispose();
        _cts = null;
        NotifyState();
    }

    public Task RefreshStatsAsync() => SendRequestAsync("GetStats");

    public Task RefreshAllAsync() => Task.WhenAll(
        SendRequestAsync("GetSceneList"),
        SendRequestAsync("GetStreamStatus"),
        SendRequestAsync("GetRecordStatus"),
        SendRequestAsync("GetReplayBufferStatus"),
        SendRequestAsync("GetInputList"),
        SendRequestAsync("GetStats"));

    public async Task RefreshMixerAndSourcesAsync()
    {
        await SendRequestAsync("GetInputList");
        string scene;
        lock (_stateLock) { scene = _state.CurrentScene; }
        if (!string.IsNullOrWhiteSpace(scene))
            await SendRequestAsync("GetSceneItemList", new { sceneName = scene }, scene);
    }

    public Task SetSceneAsync(string sceneName)
        => SendRequestAsync("SetCurrentProgramScene", new { sceneName });

    public Task ToggleStreamAsync() => SendRequestAsync("ToggleStream");
    public Task ToggleRecordAsync() => SendRequestAsync("ToggleRecord");
    public Task ToggleReplayBufferAsync() => SendRequestAsync("ToggleReplayBuffer");
    public Task SaveReplayBufferAsync() => SendRequestAsync("SaveReplayBuffer");

    public Task SetInputMuteAsync(string inputName, bool muted)
        => SendRequestAsync("SetInputMute", new { inputName, inputMuted = muted });

    public Task ToggleInputMuteAsync(string inputName)
        => SendRequestAsync("ToggleInputMute", new { inputName });

    public Task SetInputVolumeMulAsync(string inputName, double volumeMul)
        => SendRequestAsync("SetInputVolume", new { inputName, inputVolumeMul = Math.Clamp(volumeMul, 0.0, 2.0) });

    public Task SetSceneItemEnabledAsync(string sceneName, int sceneItemId, bool enabled)
        => SendRequestAsync("SetSceneItemEnabled", new { sceneName, sceneItemId, sceneItemEnabled = enabled });

    private async Task ReceiveLoopAsync(string password, CancellationToken ct)
    {
        var buffer = new byte[32768];
        var sb = new StringBuilder();

        try
        {
            while (_ws != null && _ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                sb.Clear();
                WebSocketReceiveResult res;
                do
                {
                    res = await _ws.ReceiveAsync(buffer, ct);
                    if (res.MessageType == WebSocketMessageType.Close)
                    {
                        lock (_stateLock) { _state.IsConnected = false; }
                        StatusChanged?.Invoke("OBS desconectado.", false);
                        NotifyState();
                        return;
                    }
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                } while (!res.EndOfMessage);

                await HandleObsMessageAsync(sb.ToString(), password);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            lock (_stateLock) { _state.IsConnected = false; }
            StatusChanged?.Invoke($"OBS desligado: {ex.Message}", false);
            NotifyState();
        }
    }

    private async Task HandleObsMessageAsync(string json, string password)
    {
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            int op = root.GetProperty("op").GetInt32();
            var d = root.GetProperty("d");

            if (op == 0) // Hello
            {
                var identifyData = new Dictionary<string, object>
                {
                    ["rpcVersion"] = 1,
                    ["eventSubscriptions"] = 205 // General (1) + Scenes (4) + Inputs (8) + Outputs (64) + SceneItems (128)
                };

                if (d.TryGetProperty("authentication", out var authObj) && authObj.ValueKind == JsonValueKind.Object)
                {
                    string challenge = authObj.GetProperty("challenge").GetString() ?? "";
                    string salt = authObj.GetProperty("salt").GetString() ?? "";
                    identifyData["authentication"] = ComputeObsAuth(password, salt, challenge);
                }

                await SendRawAsync(new { op = 1, d = identifyData });
            }
            else if (op == 2) // Identified
            {
                lock (_stateLock) { _state.IsConnected = true; }
                StatusChanged?.Invoke("OBS Studio ligado (Cenas, Mixer, Fontes & Replay)!", true);
                NotifyState();
                await RefreshAllAsync();
            }
            else if (op == 7) // RequestResponse
            {
                string reqType = d.GetProperty("requestType").GetString() ?? "";
                string reqId = d.TryGetProperty("requestId", out var rid) ? (rid.GetString() ?? "") : "";
                _pendingReqs.TryRemove(reqId, out var reqCtx);

                bool ok = d.TryGetProperty("requestStatus", out var st) &&
                          st.TryGetProperty("result", out var r) && r.GetBoolean();

                if (!ok || !d.TryGetProperty("responseData", out var data)) return;

                if (reqType == "GetSceneList")
                {
                    string curScene = data.TryGetProperty("currentProgramSceneName", out var cs) ? (cs.GetString() ?? "") : "";
                    var scenes = new List<string>();
                    if (data.TryGetProperty("scenes", out var scArr) && scArr.ValueKind == JsonValueKind.Array)
                    {
                        scenes = scArr.EnumerateArray()
                            .Select(x => x.TryGetProperty("sceneName", out var n) ? (n.GetString() ?? "") : "")
                            .Where(x => !string.IsNullOrEmpty(x))
                            .Reverse()
                            .ToList();
                    }
                    lock (_stateLock)
                    {
                        _state.CurrentScene = curScene;
                        _state.Scenes = scenes;
                    }
                    NotifyState();
                    if (!string.IsNullOrWhiteSpace(curScene))
                        await SendRequestAsync("GetSceneItemList", new { sceneName = curScene }, curScene);
                }
                else if (reqType == "GetSceneItemList")
                {
                    var items = new List<ObsSceneItem>();
                    if (data.TryGetProperty("sceneItems", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var it in arr.EnumerateArray().Reverse())
                        {
                            int id = it.TryGetProperty("sceneItemId", out var idEl) && idEl.TryGetInt32(out int v) ? v : 0;
                            string name = it.TryGetProperty("sourceName", out var sn) ? (sn.GetString() ?? "") : "";
                            bool en = it.TryGetProperty("sceneItemEnabled", out var enEl) && enEl.GetBoolean();
                            if (!string.IsNullOrWhiteSpace(name))
                                items.Add(new ObsSceneItem { SceneItemId = id, SourceName = name, IsEnabled = en });
                        }
                    }
                    lock (_stateLock) { _state.SceneItems = items; }
                    NotifyState();
                }
                else if (reqType == "GetInputList")
                {
                    var names = new List<string>();
                    lock (_stateLock)
                    {
                        _audioMap.Clear();
                        _inputKinds.Clear();
                        if (data.TryGetProperty("inputs", out var inArr) && inArr.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var inp in inArr.EnumerateArray())
                            {
                                string name = inp.TryGetProperty("inputName", out var n) ? (n.GetString() ?? "") : "";
                                string kind = inp.TryGetProperty("inputKind", out var k) ? (k.GetString() ?? "") : "";
                                if (!string.IsNullOrWhiteSpace(name))
                                {
                                    _inputKinds[name] = kind;
                                    names.Add(name);
                                }
                            }
                        }
                    }
                    foreach (var name in names)
                    {
                        await SendRequestAsync("GetInputMute", new { inputName = name }, name);
                        await SendRequestAsync("GetInputVolume", new { inputName = name }, name);
                    }
                }
                else if (reqType == "GetInputMute" && !string.IsNullOrEmpty(reqCtx.Target))
                {
                    bool muted = data.TryGetProperty("inputMuted", out var m) && m.GetBoolean();
                    lock (_stateLock)
                    {
                        if (!_audioMap.TryGetValue(reqCtx.Target, out var ai))
                        {
                            _inputKinds.TryGetValue(reqCtx.Target, out var kind);
                            ai = new ObsAudioInput { Name = reqCtx.Target, Kind = kind ?? "" };
                            _audioMap[reqCtx.Target] = ai;
                        }
                        ai.IsMuted = muted;
                    }
                    NotifyState();
                }
                else if (reqType == "GetInputVolume" && !string.IsNullOrEmpty(reqCtx.Target))
                {
                    double mul = data.TryGetProperty("inputVolumeMul", out var vm) ? vm.GetDouble() : 1.0;
                    double db = data.TryGetProperty("inputVolumeDb", out var vd) ? vd.GetDouble() : 0.0;
                    lock (_stateLock)
                    {
                        if (!_audioMap.TryGetValue(reqCtx.Target, out var ai))
                        {
                            _inputKinds.TryGetValue(reqCtx.Target, out var kind);
                            ai = new ObsAudioInput { Name = reqCtx.Target, Kind = kind ?? "" };
                            _audioMap[reqCtx.Target] = ai;
                        }
                        ai.VolumeMul = mul;
                        ai.VolumeDb = db;
                    }
                    NotifyState();
                }
                else if (reqType == "GetStreamStatus")
                {
                    lock (_stateLock)
                    {
                        _state.IsStreaming = data.TryGetProperty("outputActive", out var a) && a.GetBoolean();
                        _state.SkippedFrames = data.TryGetProperty("outputSkippedFrames", out var sf) ? sf.GetInt64() : 0;
                        _state.TotalFrames = data.TryGetProperty("outputTotalFrames", out var tf) ? tf.GetInt64() : 0;
                    }
                    NotifyState();
                }
                else if (reqType == "GetRecordStatus")
                {
                    lock (_stateLock)
                    {
                        _state.IsRecording = data.TryGetProperty("outputActive", out var a) && a.GetBoolean();
                    }
                    NotifyState();
                }
                else if (reqType == "GetReplayBufferStatus")
                {
                    lock (_stateLock)
                    {
                        _state.IsReplayBufferActive = data.TryGetProperty("outputActive", out var a) && a.GetBoolean();
                    }
                    NotifyState();
                }
                else if (reqType == "GetStats")
                {
                    lock (_stateLock)
                    {
                        _state.ActiveFps = data.TryGetProperty("activeFps", out var fps) ? fps.GetDouble() : 0;
                        _state.CpuUsage = data.TryGetProperty("cpuUsage", out var cpu) ? cpu.GetDouble() : 0;
                        _state.SkippedFrames = data.TryGetProperty("outputSkippedFrames", out var sf) ? sf.GetInt64() : _state.SkippedFrames;
                    }
                    NotifyState();
                }
            }
            else if (op == 5) // Event
            {
                string evType = d.GetProperty("eventType").GetString() ?? "";
                if (!d.TryGetProperty("eventData", out var evData)) return;

                if (evType == "CurrentProgramSceneChanged")
                {
                    string scene = evData.TryGetProperty("sceneName", out var sn) ? (sn.GetString() ?? "") : "";
                    lock (_stateLock) { _state.CurrentScene = scene; }
                    NotifyState();
                    if (!string.IsNullOrWhiteSpace(scene))
                        await SendRequestAsync("GetSceneItemList", new { sceneName = scene }, scene);
                }
                else if (evType == "StreamStateChanged")
                {
                    lock (_stateLock) { _state.IsStreaming = evData.TryGetProperty("outputActive", out var a) && a.GetBoolean(); }
                    NotifyState();
                }
                else if (evType == "RecordStateChanged")
                {
                    lock (_stateLock) { _state.IsRecording = evData.TryGetProperty("outputActive", out var a) && a.GetBoolean(); }
                    NotifyState();
                }
                else if (evType == "ReplayBufferStateChanged")
                {
                    lock (_stateLock) { _state.IsReplayBufferActive = evData.TryGetProperty("outputActive", out var a) && a.GetBoolean(); }
                    NotifyState();
                }
                else if (evType == "InputMuteStateChanged")
                {
                    string name = evData.TryGetProperty("inputName", out var n) ? (n.GetString() ?? "") : "";
                    bool muted = evData.TryGetProperty("inputMuted", out var m) && m.GetBoolean();
                    lock (_stateLock)
                    {
                        if (_audioMap.TryGetValue(name, out var ai)) ai.IsMuted = muted;
                    }
                    NotifyState();
                }
                else if (evType == "InputVolumeChanged")
                {
                    string name = evData.TryGetProperty("inputName", out var n) ? (n.GetString() ?? "") : "";
                    double mul = evData.TryGetProperty("inputVolumeMul", out var vm) ? vm.GetDouble() : 1.0;
                    double db = evData.TryGetProperty("inputVolumeDb", out var vd) ? vd.GetDouble() : 0.0;
                    lock (_stateLock)
                    {
                        if (_audioMap.TryGetValue(name, out var ai))
                        {
                            ai.VolumeMul = mul;
                            ai.VolumeDb = db;
                        }
                    }
                    NotifyState();
                }
                else if (evType == "SceneItemEnableStateChanged")
                {
                    string scene = evData.TryGetProperty("sceneName", out var sn) ? (sn.GetString() ?? "") : "";
                    int itemId = evData.TryGetProperty("sceneItemId", out var idEl) && idEl.TryGetInt32(out int v) ? v : 0;
                    bool en = evData.TryGetProperty("sceneItemEnabled", out var enEl) && enEl.GetBoolean();
                    lock (_stateLock)
                    {
                        if (string.Equals(scene, _state.CurrentScene, StringComparison.OrdinalIgnoreCase))
                        {
                            var found = _state.SceneItems.FirstOrDefault(x => x.SceneItemId == itemId);
                            if (found != null) found.IsEnabled = en;
                        }
                    }
                    NotifyState();
                }
                else if (evType is "SceneListChanged" or "InputCreated" or "InputRemoved")
                {
                    await RefreshAllAsync();
                }
                else if (evType is "SceneItemCreated" or "SceneItemRemoved")
                {
                    string scene;
                    lock (_stateLock) { scene = _state.CurrentScene; }
                    if (!string.IsNullOrWhiteSpace(scene))
                        await SendRequestAsync("GetSceneItemList", new { sceneName = scene }, scene);
                }
            }
        }
        catch { }
    }

    private async Task SendRequestAsync(string requestType, object? requestData = null, string target = "")
    {
        if (_ws == null || _ws.State != WebSocketState.Open || !_state.IsConnected)
            return;

        string reqId = Guid.NewGuid().ToString("N");
        if (!string.IsNullOrEmpty(target))
            _pendingReqs[reqId] = (requestType, target);

        var d = new Dictionary<string, object>
        {
            ["requestType"] = requestType,
            ["requestId"] = reqId
        };
        if (requestData != null)
            d["requestData"] = requestData;

        await SendRawAsync(new { op = 6, d });
    }

    private async Task SendRawAsync(object payload)
    {
        if (_ws == null || _ws.State != WebSocketState.Open) return;

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        await _sendLock.WaitAsync();
        try
        {
            if (_ws != null && _ws.State == WebSocketState.Open)
                await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, _cts?.Token ?? CancellationToken.None);
        }
        catch { }
        finally
        {
            _sendLock.Release();
        }
    }

    private static string ComputeObsAuth(string password, string salt, string challenge)
    {
        static string Sha256B64(string text)
            => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

        var secret = Sha256B64(password + salt);
        return Sha256B64(secret + challenge);
    }

    private void NotifyState()
    {
        ObsStateSnapshot copy;
        lock (_stateLock)
        {
            copy = new ObsStateSnapshot
            {
                IsConnected = _state.IsConnected,
                IsStreaming = _state.IsStreaming,
                IsRecording = _state.IsRecording,
                IsReplayBufferActive = _state.IsReplayBufferActive,
                CurrentScene = _state.CurrentScene,
                Scenes = new List<string>(_state.Scenes),
                AudioInputs = _audioMap.Values
                    .OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(a => new ObsAudioInput
                    {
                        Name = a.Name,
                        Kind = a.Kind,
                        IsMuted = a.IsMuted,
                        VolumeMul = a.VolumeMul,
                        VolumeDb = a.VolumeDb
                    }).ToList(),
                SceneItems = _state.SceneItems
                    .Select(s => new ObsSceneItem
                    {
                        SceneItemId = s.SceneItemId,
                        SourceName = s.SourceName,
                        IsEnabled = s.IsEnabled
                    }).ToList(),
                ActiveFps = _state.ActiveFps,
                CpuUsage = _state.CpuUsage,
                SkippedFrames = _state.SkippedFrames,
                TotalFrames = _state.TotalFrames
            };
        }
        StateUpdated?.Invoke(copy);
    }

    public void Dispose()
    {
        Disconnect();
        _sendLock.Dispose();
    }
}
