namespace Loupedeck.VatisPlugin.Vatis;

using System.Collections.Concurrent;

/// <summary>Last known ATIS of every station. Buttons read from it when they are drawn.</summary>
public sealed class AtisStore
{
    private readonly ConcurrentDictionary<(String Station, String AtisType), AtisValue> _stations = new();

    private readonly Lock _onlineLock = new();

    // Keys of the stations online, in the order they came online so that buttons don't move.
    private readonly List<(String, String)> _online = [];

    public event Action? Changed;

    /// <summary>
    /// The airport being controlled first, even offline, then the stations online: the ones
    /// connected from this vATIS, then the ones observed. The rest of the profile is ignored.
    /// </summary>
    /// <param name="ownAirport">Null, or not in the profile, when there is none.</param>
    public IReadOnlyList<AtisValue> Ordered(String? ownAirport)
    {
        var online = this.Online().OrderBy(Rank).ToList();

        if (ownAirport is null)
        {
            return online;
        }

        var own = online.Where(IsOwn).OrderBy(TypeRank).ToList();

        if (own.Count == 0)
        {
            own.AddRange(this._stations.Values.Where(IsOwn).OrderBy(TypeRank).Take(1));
        }

        return own.Concat(online.Where(atis => !IsOwn(atis))).ToList();

        Boolean IsOwn(AtisValue atis) => String.Equals(atis.Station?.Trim(), ownAirport, StringComparison.OrdinalIgnoreCase);

        static Int32 Rank(AtisValue atis) => atis.NetworkConnectionStatus == NetworkStatus.Connected ? 0 : 1;

        // An airport may have two: the one of the arrivals is the one to give.
        static Int32 TypeRank(AtisValue atis) => atis.AtisType switch { AtisTypes.Combined => 0, AtisTypes.Arrival => 1, _ => 2 };
    }

    public AtisValue? Find(String? station, String atisType) =>
        station is not null && this._stations.TryGetValue(Key(station, atisType), out var atis) ? atis : null;

    public IReadOnlyList<AtisValue> Online()
    {
        lock (this._onlineLock)
        {
            return this._online.Select(key => this._stations.GetValueOrDefault(key)).OfType<AtisValue>().ToList();
        }
    }

    public Boolean HasNew() => this.Online().Any(atis => atis.IsNewAtis == true);

    public void Update(AtisValue atis)
    {
        if (String.IsNullOrWhiteSpace(atis.Station) || atis.AtisType is null)
        {
            return;
        }

        var key = Key(atis.Station, atis.AtisType);

        lock (this._onlineLock)
        {
            this._stations[key] = atis;

            if (atis.NetworkConnectionStatus is not (NetworkStatus.Connected or NetworkStatus.Observer))
            {
                this._online.Remove(key);
            }
            else if (!this._online.Contains(key))
            {
                this._online.Add(key);
            }
        }

        this.Changed?.Invoke();
    }

    public void Clear()
    {
        lock (this._onlineLock)
        {
            this._stations.Clear();
            this._online.Clear();
        }

        this.Changed?.Invoke();
    }

    private static (String, String) Key(String station, String atisType) =>
        (station.Trim().ToUpperInvariant(), atisType);
}
