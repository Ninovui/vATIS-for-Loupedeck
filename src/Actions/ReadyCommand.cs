namespace Loupedeck.VatisPlugin.Actions;

using System.Collections.Concurrent;
using System.Diagnostics;
using Loupedeck.VatisPlugin.Rendering;
using Loupedeck.VatisPlugin.Vatis;

/// <summary>
/// The status and the ATIS. Number 1 is always the airport being controlled, the others online
/// come next. Each button is a parameter: nothing to set, no name to give.
/// </summary>
public class ReadyCommand : PluginDynamicCommand
{
    public const Int32 AtisCount = 8;

    private const Int32 LongPressMs = 500;
    private const String Status = "status";

    private readonly ConcurrentDictionary<String, Int64> _presses = new();
    private readonly Timer _redraw;
    private readonly RedrawTracker _tracker;

    private readonly ImageKeeper _images;

    public ReadyCommand()
    {
        this._images = new ImageKeeper(this.ActionImageChanged, (exception, message) => this.Plugin.Log.Warning(exception, message));
        this._redraw = new Timer(_ => this._tracker!.Run());

        // Only the image: without this, the name is written over it.
        this.IsWidget = true;
        this.AddParameter(Status, "vATIS status", "");

        for (var i = 1; i <= AtisCount; i++)
        {
            this.AddParameter($"atis{i}", i == 1 ? "ATIS 1 (terrain contrôlé)" : $"ATIS {i}", "");
        }

        var ids = Enumerable.Range(1, AtisCount).Select(i => $"atis{i}").Prepend(Status);
        this._tracker = new RedrawTracker(ids, id => Describe(this.Vatis, id), this.ActionImageChanged);
    }

    internal static BitmapImage? Draw(VatisPlugin plugin, String? parameter, Int32 width, Int32 height) =>
        Describe(plugin, parameter) is { } svg ? AtisArt.Render(svg, width, height) : null;

    protected override Boolean OnLoad()
    {
        this._images.Start();
        this.Vatis.RedrawRequested += this.RequestRedraw;
        this._tracker.Start();
        this.Plugin.Log.Info($"{AtisCount + 1} actions loaded.");
        return true;
    }

    protected override Boolean OnUnload()
    {
        this._images.Stop();
        this.Vatis.RedrawRequested -= this.RequestRedraw;
        this._redraw.Change(Timeout.Infinite, Timeout.Infinite);
        return true;
    }

    protected override void RunCommand(String actionParameter) => this.ShortPress(actionParameter);

    protected override Boolean ProcessTouchEvent(String actionParameter, DeviceTouchEvent touchEvent)
    {
        if (touchEvent.EventType != DeviceTouchEventType.LongPress)
        {
            return false;
        }

        this.LongPress(actionParameter);
        return true;
    }

    // The press is claimed so that the service doesn't run the command right away: whether it
    // is a short or a long one is only known later.
    protected override Boolean ProcessButtonEvent2(String actionParameter, DeviceButtonEvent2 buttonEvent)
    {
        var key = $"{buttonEvent.DeviceId}/{buttonEvent.ControlId}";

        switch (buttonEvent.EventType)
        {
            case DeviceButtonEventType.Press:
                this._presses[key] = Stopwatch.GetTimestamp();
                break;

            case DeviceButtonEventType.LongPress:
                if (this._presses.TryRemove(key, out _))
                {
                    this.LongPress(actionParameter);
                }

                break;

            case DeviceButtonEventType.Release:
                if (this._presses.TryRemove(key, out var start))
                {
                    if (Stopwatch.GetElapsedTime(start).TotalMilliseconds > LongPressMs)
                    {
                        this.LongPress(actionParameter);
                    }
                    else
                    {
                        this.ShortPress(actionParameter);
                    }
                }

                break;
        }

        return true;
    }

    protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
        Number(actionParameter) is { } number ? $"ATIS {number}" : "vATIS status";

    protected override BitmapImage? GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
        this._images.Get(actionParameter, () => this.Draw(actionParameter, imageSize));

    private BitmapImage? Draw(String? actionParameter, PluginImageSize imageSize)
    {
        using var size = new BitmapBuilder(imageSize);
        return Draw(this.Vatis, actionParameter, size.Width, size.Height);
    }

    private static Int32? Number(String? parameter) =>
        parameter is ['a', 't', 'i', 's', .. var digits] && Int32.TryParse(digits, out var number) && number > 0 ? number : null;

    private static String? Describe(VatisPlugin plugin, String? parameter) =>
        parameter == Status ? AtisArt.DrawStatus(plugin.Client.IsConnected, plugin.Store.Online())
        : Number(parameter) is { } number ? AtisArt.DrawAtis(plugin.Find(number), $"ATIS {number}", plugin.BlinkPhase)
        : null;

    private VatisPlugin Vatis => (VatisPlugin)this.Plugin;

    // Acknowledges the new ATIS: the button and vATIS stop blinking.
    private void ShortPress(String? parameter)
    {
        // vATIS compares station names as is, so use the casing it sent.
        if (Number(parameter) is { } number && this.Vatis.Find(number) is { Station: { } station, AtisType: { } atisType })
        {
            this.Vatis.Client.Acknowledge(station, atisType);
        }
    }

    private void LongPress(String? parameter)
    {
        if (parameter == Status)
        {
            this.Vatis.RefreshAll();
        }
        else
        {
            this.Vatis.Client.AcknowledgeAll();
        }
    }

    private void RequestRedraw() => this._redraw.Change(80, Timeout.Infinite);
}
