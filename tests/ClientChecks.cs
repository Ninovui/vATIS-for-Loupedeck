namespace VatisTests;

using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using Loupedeck.VatisPlugin.Position;
using Loupedeck.VatisPlugin.Vatis;

/// <summary>Runs the client against a fake vATIS.</summary>
public static partial class Checks
{
    private static async Task ClientChecks()
    {
        Equal("other messages ignored", null, VatisMessage.ParseAtis("""{"type":"stations","value":[]}"""));

        var received = new BlockingCollection<string>();
        var store = new AtisStore();
        var client = new VatisClient(
            _ => { },
            (e, m) => Console.WriteLine($"     (logged) {m} {e.GetType().Name}"),
            new Uri("ws://127.0.0.1:49099/"),
            TimeSpan.FromMilliseconds(200));
        int connections = 0, disconnections = 0;
        client.Connected += () => { connections++; client.RequestAllAtis(); };
        client.Disconnected += () => { disconnections++; store.Clear(); };
        client.AtisReceived += store.Update;
        client.Start();

        string? Next() => received.TryTake(out var m, 8000) ? m : null;
        static async Task<bool> Until(Func<bool> f)
        {
            for (var i = 0; i < 160 && !f(); i++)
            {
                await Task.Delay(50);
            }

            return f();
        }

        await Task.Delay(600);
        Check("not connected without vATIS", !client.IsConnected && connections == 0);

        using var server = new HttpListener();
        server.Prefixes.Add("http://127.0.0.1:49099/");
        server.Start();
        var socket = await Accept(server, received);
        Equal("getAtis on connect", """{"type":"getAtis"}""", Next());

        async Task Send(string text, bool split = false)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            var cut = split ? bytes.Length / 2 : 0;

            if (split)
            {
                await socket.SendAsync(bytes.AsMemory(0, cut), WebSocketMessageType.Text, false, default);
            }

            await socket.SendAsync(bytes.AsMemory(cut), WebSocketMessageType.Text, true, default);
        }

        await Send("not json");
        await Send(
            """{"type":"atis","value":{"id":"1","station":"LFPG","atisType":"Departure","atisLetter":"K","altimeter":"Q1013","isNewAtis":true,"networkConnectionStatus":"Connected","pressure":{"actualValue":1013,"actualUnit":"HectoPascal"},"ceiling":null,"textAtis":"é"}}""",
            true);
        Check("atis received, after a bad one and in fragments", await Until(() =>
            store.Find("lfpg ", "Departure") is { AtisLetter: "K", IsNewAtis: true, Pressure.ActualValue: 1013 }));
        Check("type is part of the key", store.Find("LFPG", "Combined") is null);

        client.Acknowledge("LFPG", "Departure");
        Equal("acknowledge one", """{"type":"acknowledgeAtisUpdate","value":{"station":"LFPG","atisType":"Departure"}}""", Next());
        client.AcknowledgeAll();
        Equal("acknowledge all", """{"type":"acknowledgeAtisUpdate"}""", Next());

        socket.Abort();
        Check("reset on disconnect", await Until(() => disconnections == 1 && store.Find("LFPG", "Departure") is null));
        await Accept(server, received);
        Equal("reconnects", """{"type":"getAtis"}""", Next());
        client.Stop();
        Check("stops", await Until(() => !client.IsConnected));
    }

    private static async Task<WebSocket> Accept(HttpListener server, BlockingCollection<string> received)
    {
        var context = await (await server.GetContextAsync()).AcceptWebSocketAsync(null);
        _ = Task.Run(async () =>
        {
            var buffer = new byte[4096];

            try
            {
                while (true)
                {
                    var result = await context.WebSocket.ReceiveAsync(buffer, default);

                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    received.Add(Encoding.UTF8.GetString(buffer, 0, result.Count));
                }
            }
            catch (Exception)
            {
                // The connection was aborted by the test.
            }
        });
        return context.WebSocket;
    }

    // vacs wins over TrackAudio, whose station is used when vacs is closed.
    private static async Task OwnAirportChecks()
    {
        var own = new OwnAirport((e, m) => Console.WriteLine($"     (logged) {m} {e.Message}"), new Uri("ws://127.0.0.1:49095/ws"), new Uri("ws://127.0.0.1:49096/ws"), TimeSpan.FromMilliseconds(200));
        var changes = new BlockingCollection<string>();
        own.Changed += () => changes.Add(own.Value ?? "-");
        string Next() => changes.TryTake(out var value, 8000) ? value : "nothing";

        using var trackAudio = new HttpListener();
        trackAudio.Prefixes.Add("http://127.0.0.1:49096/");
        trackAudio.Start();
        var messages = new BlockingCollection<string>();
        own.Start();
        var track = await Accept(trackAudio, messages);
        Equal("asks TrackAudio", """{"type":"kGetVoiceConnectedState"}""", messages.TryTake(out var first, 8000) ? first : null);
        static Task Send(WebSocket socket, string json) => socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, default);
        await Send(track, """{"type":"kVoiceConnectedState","value":{"connected":true}}""");
        Equal("asks its stations", """{"type":"kGetStationStates"}""", messages.TryTake(out var second, 8000) ? second : null);
        await Send(track, """{"type":"kStationAdded","value":{"callsign":"LFSB_TWR","frequency":118300000}}""");
        Equal("station of TrackAudio", "LFSB", Next());

        using var vacs = new HttpListener();
        vacs.Prefixes.Add("http://127.0.0.1:49095/");
        vacs.Start();
        var asked = new BlockingCollection<string>();
        var vacsSocket = await Accept(vacs, asked);
        var sent = Enumerable.Range(0, 4).Select(_ => asked.TryTake(out var m, 8000) ? m : "").ToList();
        Check("asks vacs", sent.Count(m => m.Contains("subscribe")) == 3 && sent[3].Contains("remote_get_session_state"));
        await Send(vacsSocket, """{"type":"response","id":"state","ok":true,"data":{"connectionState":"connected","sessionInfo":{"client":{"id":"1","displayName":"LFMN_APP"}}}}""");
        Equal("position of vacs", "LFMN", Next());
        await Send(vacsSocket, """{"type":"event","name":"signaling:connected","payload":{"client":{"displayName":"LFPG_N_TWR"}}}""");
        Equal("another position", "LFPG", Next());
        await Send(vacsSocket, """{"type":"event","name":"signaling:disconnected","payload":null}""");
        Equal("back to TrackAudio", "LFSB", Next());
        track.Abort();
        Equal("TrackAudio closed", "-", Next());
        own.Stop();
    }
}
