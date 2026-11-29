namespace Loupedeck.VatisPlugin.Vatis;

using System.Net.WebSockets;
using System.Text;

/// <summary>Keeps a websocket open to the local vATIS, retrying for as long as it is started.</summary>
public sealed class VatisClient
{
    public static readonly Uri DefaultUrl = new("ws://127.0.0.1:49082/");

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    private readonly Uri _url;
    private readonly TimeSpan _retryDelay;
    private readonly Action<String> _logInfo;
    private readonly Action<Exception, String> _logWarning;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private CancellationTokenSource? _cancellation;
    private volatile ClientWebSocket? _socket;

    public VatisClient(
        Action<String> logInfo,
        Action<Exception, String> logWarning,
        Uri? url = null,
        TimeSpan? retryDelay = null)
    {
        this._logInfo = logInfo;
        this._logWarning = logWarning;
        this._url = url ?? DefaultUrl;
        this._retryDelay = retryDelay ?? TimeSpan.FromSeconds(5);
    }

    public event Action? Connected;

    public event Action? Disconnected;

    public event Action<AtisValue>? AtisReceived;

    public Boolean IsConnected => this._socket is not null;

    public void Start()
    {
        if (this._cancellation is not null)
        {
            return;
        }

        this._cancellation = new CancellationTokenSource();
        var token = this._cancellation.Token;
        _ = Task.Run(() => this.RunAsync(token), CancellationToken.None);
    }

    public void Stop()
    {
        this._cancellation?.Cancel();
        this._cancellation = null;
    }

    public void RequestAllAtis() => this.Send(VatisMessage.GetAllAtis());

    public void AcknowledgeAll() => this.Send(VatisMessage.AcknowledgeAll());

    public void Acknowledge(String station, String atisType) => this.Send(VatisMessage.Acknowledge(station, atisType));

    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            using (var socket = new ClientWebSocket())
            {
                await this.RunConnectionAsync(socket, token).ConfigureAwait(false);
            }

            try
            {
                await Task.Delay(this._retryDelay, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task RunConnectionAsync(ClientWebSocket socket, CancellationToken token)
    {
        var wasConnected = false;

        try
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timeout.CancelAfter(ConnectTimeout);
                await socket.ConnectAsync(this._url, timeout.Token).ConfigureAwait(false);
            }

            wasConnected = true;
            this._socket = socket;
            this._logInfo("Connected to vATIS.");
            this.Notify(() => this.Connected?.Invoke());
            await this.ReceiveAsync(socket, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || !wasConnected)
        {
            // Stopping, or no answer in time.
        }
        catch (WebSocketException) when (!wasConnected)
        {
            // Expected whenever vATIS isn't running or has no profile open.
        }
        catch (WebSocketException ex)
        {
            this._logInfo($"vATIS connection lost: {ex.Message}");
        }
        catch (Exception ex)
        {
            this._logWarning(ex, "vATIS connection error.");
        }

        if (wasConnected)
        {
            this._socket = null;
            this._logInfo("Disconnected from vATIS.");
            this.Notify(() => this.Disconnected?.Invoke());
        }
    }

    private async Task ReceiveAsync(ClientWebSocket socket, CancellationToken token)
    {
        var buffer = new Byte[16 * 1024];
        using var message = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, token).ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }

            message.Write(buffer, 0, result.Count);

            if (!result.EndOfMessage)
            {
                continue;
            }

            var json = Encoding.UTF8.GetString(message.GetBuffer(), 0, (Int32)message.Length);
            message.SetLength(0);

            // One bad message must not drop the connection.
            this.Notify(() =>
            {
                if (VatisMessage.ParseAtis(json) is { } atis)
                {
                    this.AtisReceived?.Invoke(atis);
                }
            });
        }
    }

    private void Notify(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            this._logWarning(ex, "Unable to process a vATIS event.");
        }
    }

    private void Send(String message) => _ = Task.Run(async () =>
    {
        if (this._socket is not { } socket)
        {
            return;
        }

        // ClientWebSocket allows a single outstanding send.
        await this._sendLock.WaitAsync().ConfigureAwait(false);

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await socket.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logWarning(ex, "Unable to send a message to vATIS.");
        }
        finally
        {
            this._sendLock.Release();
        }
    });
}
