namespace Loupedeck.VatisPlugin.Position;

using System.Text.Json;

/// <summary>
/// The airport being controlled, which vATIS doesn't know: the position in vacs, or else the
/// station in TrackAudio. Both are only listened to.
/// </summary>
public sealed class OwnAirport
{
    private static readonly String[] VacsEvents = ["signaling:connected", "signaling:disconnected", "auth:unauthenticated"];

    private readonly JsonSocket _vacs;
    private readonly JsonSocket _trackAudio;
    private readonly TrackAudioStations _stations = new();
    private String? _vacsCallsign;
    private String? _last;

    public OwnAirport(Action<Exception, String> logWarning, Uri? vacsUrl = null, Uri? trackAudioUrl = null, TimeSpan? retryDelay = null)
    {
        this._vacs = new JsonSocket(vacsUrl ?? new Uri("ws://127.0.0.1:9600/ws"), logWarning, retryDelay);
        this._trackAudio = new JsonSocket(trackAudioUrl ?? new Uri("ws://localhost:49080/ws"), logWarning, retryDelay);

        this._vacs.Connected += () =>
        {
            foreach (var name in VacsEvents)
            {
                this._vacs.Send(JsonSerializer.Serialize(new { type = "subscribe", @event = name }));
            }

            this._vacs.Send(JsonSerializer.Serialize(new { type = "invoke", id = "state", cmd = "remote_get_session_state", args = new { } }));
        };
        this._vacs.Disconnected += () => this.SetVacs(null);
        this._vacs.MessageReceived += this.OnVacsMessage;

        this._trackAudio.Connected += () => this._trackAudio.Send("""{"type":"kGetVoiceConnectedState"}""");
        this._trackAudio.Disconnected += () =>
        {
            this._stations.Clear();
            this.Notify();
        };
        this._trackAudio.MessageReceived += message =>
        {
            if (this._stations.Process(message))
            {
                this._trackAudio.Send("""{"type":"kGetStationStates"}""");
            }

            this.Notify();
        };
    }

    public event Action? Changed;

    /// <summary>LFMN for LFMN_TWR, null when not controlling.</summary>
    public String? Value => ToAirport(this._vacsCallsign) ?? ToAirport(this._stations.First);

    public static String? ToAirport(String? callsign) =>
        callsign?.Split('_', '-') is [{ Length: > 0 } airport, ..] ? airport.ToUpperInvariant() : null;

    public void Start()
    {
        this._vacs.Start();
        this._trackAudio.Start();
    }

    public void Stop()
    {
        this._vacs.Stop();
        this._trackAudio.Stop();
    }

    private static String? Callsign(JsonElement session) =>
        session.ValueKind == JsonValueKind.Object
        && session.TryGetProperty("client", out var client)
        && client.ValueKind == JsonValueKind.Object
        && client.TryGetProperty("displayName", out var name)
        && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;

    private void OnVacsMessage(JsonElement message)
    {
        var name = message.TryGetProperty("name", out var property) ? property.GetString() : null;

        if (name == "signaling:connected" && message.TryGetProperty("payload", out var payload))
        {
            this.SetVacs(Callsign(payload));
        }
        else if (name is not null)
        {
            this.SetVacs(null);
        }
        else if (message.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object && data.TryGetProperty("sessionInfo", out var session))
        {
            this.SetVacs(Callsign(session));
        }
    }

    private void SetVacs(String? callsign)
    {
        this._vacsCallsign = callsign;
        this.Notify();
    }

    private void Notify()
    {
        var value = this.Value;

        if (value != this._last)
        {
            this._last = value;
            this.Changed?.Invoke();
        }
    }
}

/// <summary>Stations of TrackAudio. The one of the controller is the first that came.</summary>
public sealed class TrackAudioStations
{
    private readonly Lock _lock = new();
    private readonly List<(String Callsign, Int64 Frequency)> _stations = [];

    public String? First
    {
        get
        {
            lock (this._lock)
            {
                return this._stations.Count > 0 ? this._stations[0].Callsign : null;
            }
        }
    }

    public void Clear()
    {
        lock (this._lock)
        {
            this._stations.Clear();
        }
    }

    /// <summary>Returns true when the stations have to be asked.</summary>
    public Boolean Process(JsonElement message)
    {
        if (message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty("type", out var type)
            || !message.TryGetProperty("value", out var value)
            || value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        lock (this._lock)
        {
            switch (type.GetString())
            {
                case "kVoiceConnectedState":
                    if (value.TryGetProperty("connected", out var connected) && connected.ValueKind == JsonValueKind.True)
                    {
                        return true;
                    }

                    this._stations.Clear();
                    break;

                case "kStationStates" when value.TryGetProperty("stations", out var list) && list.ValueKind == JsonValueKind.Array:
                    this.Replace(list);
                    break;

                case "kStationAdded":
                case "kStationStateUpdate":
                    this.Update(value);
                    break;

                case "kFrequencyRemoved":
                    this._stations.RemoveAll(station => station.Frequency == Frequency(value));
                    break;
            }
        }

        return false;
    }

    private static Int64 Frequency(JsonElement value) =>
        value.TryGetProperty("frequency", out var frequency) && frequency.ValueKind == JsonValueKind.Number ? (Int64)frequency.GetDouble() : 0;

    private static Boolean Flag(JsonElement value, String name) =>
        value.TryGetProperty(name, out var flag) && flag.ValueKind == JsonValueKind.True;

    // Already there before this plugin: in no order, the own one is most likely the one that transmits.
    private void Replace(JsonElement list)
    {
        var known = this._stations.Select(station => station.Callsign).ToList();
        var values = list.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Object)
            .Select(item => item.GetProperty("value"))
            .OrderBy(value => known.IndexOf(Callsign(value) ?? "") is >= 0 and var index ? index : Int32.MaxValue)
            .ThenByDescending(value => Flag(value, "tx"))
            .ThenByDescending(value => Flag(value, "rx"))
            .ToList();
        this._stations.Clear();

        foreach (var value in values)
        {
            this.Update(value);
        }
    }

    private static String? Callsign(JsonElement value) =>
        value.TryGetProperty("callsign", out var callsign) && callsign.ValueKind == JsonValueKind.String ? callsign.GetString() : null;

    private void Update(JsonElement value)
    {
        // These are always there, or have no callsign of their own.
        if (Callsign(value) is not { Length: > 0 } callsign
            || callsign is "UNICOM" or "ADVISORY" or "GUARD" or "MANUAL"
            || Frequency(value) is 121_500_000 or 122_800_000)
        {
            return;
        }

        var index = this._stations.FindIndex(station => station.Callsign == callsign);
        var frequency = Frequency(value);

        if (frequency == 0 || (value.TryGetProperty("isAvailable", out var available) && available.ValueKind == JsonValueKind.False))
        {
            if (index >= 0)
            {
                this._stations.RemoveAt(index);
            }
        }
        else if (index >= 0)
        {
            this._stations[index] = (callsign, frequency);
        }
        else
        {
            this._stations.Add((callsign, frequency));
        }
    }
}
