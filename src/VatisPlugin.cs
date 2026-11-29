namespace Loupedeck.VatisPlugin;

using Loupedeck.VatisPlugin.Position;
using Loupedeck.VatisPlugin.Vatis;

public class VatisPlugin : Plugin
{
    private const Int32 BlinkMs = 500;

    private readonly Timer _blink;
    private Boolean _wasBlinking;

    /// <summary>Universal plugin: usable from any profile, not only when vATIS has focus.</summary>
    public override Boolean HasNoApplication => true;

    public override Boolean UsesApplicationApiOnly => true;

    internal AtisStore Store { get; } = new();

    internal VatisClient Client { get; }

    internal OwnAirport OwnAirport { get; }

    /// <summary>Alternates while a new ATIS blinks.</summary>
    internal Boolean BlinkPhase { get; private set; } = true;

    /// <summary>Raised when buttons may have to be drawn again.</summary>
    internal event Action? RedrawRequested;

    public VatisPlugin()
    {
        void LogWarning(Exception exception, String message) => this.Log.Warning(exception, message);

        this.Client = new VatisClient(message => this.Log.Info(message), LogWarning);
        this.OwnAirport = new OwnAirport(LogWarning);
        this._blink = new Timer(_ => this.OnBlink());

        this.Client.Connected += this.Client.RequestAllAtis;
        this.Client.Connected += this.RequestRedraw;
        this.Client.Disconnected += this.Store.Clear;
        this.Client.AtisReceived += this.Store.Update;
        this.Store.Changed += this.RequestRedraw;
        this.OwnAirport.Changed += this.RequestRedraw;
    }

    public override void Load()
    {
        this.Client.Start();
        this.OwnAirport.Start();
        this._blink.Change(BlinkMs, BlinkMs);
    }

    public override void Unload()
    {
        this._blink.Change(Timeout.Infinite, Timeout.Infinite);
        this.OwnAirport.Stop();
        this.Client.Stop();
    }

    /// <summary>Number 1 is always the airport being controlled, even if its ATIS is offline.</summary>
    internal AtisValue? Find(Int32 number) => this.Store.Ordered(this.OwnAirport.Value).ElementAtOrDefault(number - 1);

    /// <summary>Forgets everything and asks vATIS for all the stations again.</summary>
    internal void RefreshAll()
    {
        this.Store.Clear();
        this.Client.RequestAllAtis();
    }

    private void RequestRedraw() => this.RedrawRequested?.Invoke();

    private void OnBlink()
    {
        var isBlinking = this.Store.HasNew();

        // One more time once it is over, to draw the buttons as they were.
        if (isBlinking || this._wasBlinking)
        {
            this.BlinkPhase = !isBlinking || !this.BlinkPhase;
            this.RequestRedraw();
        }

        this._wasBlinking = isBlinking;
    }
}
