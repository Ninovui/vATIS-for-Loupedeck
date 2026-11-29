namespace VatisTests;

using System.Text.Json;
using Loupedeck;
using Loupedeck.VatisPlugin.Actions;
using Loupedeck.VatisPlugin.Position;
using Loupedeck.VatisPlugin.Rendering;
using Loupedeck.VatisPlugin.Vatis;

public static partial class Checks
{
    private static int failures;

    public static int Run(string? outputFolder)
    {
        OrderChecks();
        PositionChecks();
        ArtChecks(outputFolder);
        ReadyChecks();
        ClientChecks().GetAwaiter().GetResult();
        OwnAirportChecks().GetAwaiter().GetResult();
        Console.WriteLine(failures == 0 ? "ALL OK" : $"{failures} FAILED");
        return failures;
    }

    private static void Check(string name, bool ok)
    {
        failures += ok ? 0 : 1;
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}");
    }

    private static void Equal(string name, object? expected, object? actual) =>
        Check(Equals(expected, actual) ? name : $"{name}: expected [{expected}] got [{actual}]", Equals(expected, actual));

    private static void OrderChecks()
    {
        var store = new AtisStore();
        void Set(string station, string status, string type = "Combined", bool isNew = false) =>
            store.Update(new AtisValue { Station = station, AtisType = type, NetworkConnectionStatus = status, IsNewAtis = isNew });
        string Order(string? own) => string.Join(" ", store.Ordered(own).Select(a => a.Station + (a.AtisType == "Combined" ? "" : a.AtisType![..1])));

        Set("LFLL", "Disconnected");
        Set("LFMN", "Disconnected");
        Equal("nothing online", "", Order(null));
        Equal("the own airport is there, even offline", "LFMN", Order("lfmn"));
        Set("LFLL", "Observer");
        Set("LFML", "Connected");
        Equal("connected, then observed", "LFML LFLL", Order(null));
        Equal("the own airport comes first, offline", "LFMN LFML LFLL", Order("LFMN"));
        Set("LFMN", "Observer");
        Equal("the own airport comes first, observed", "LFMN LFML LFLL", Order("LFMN"));
        Set("LFMN", "Connected");
        Equal("the own airport comes first, connected", "LFMN LFML LFLL", Order("LFMN"));
        Equal("another own airport", "LFLL LFML LFMN", Order("LFLL"));
        Equal("not in the profile", "LFML LFMN LFLL", Order("LFMM"));
        Set("LFPG", "Connected", "Departure");
        Set("LFPG", "Connected", "Arrival");
        Equal("two ATIS at the own airport", "LFPGA LFPGD LFML LFMN LFLL", Order("LFPG"));
        Check("nothing new", !store.HasNew());
        Set("LFMN", "Connected", "Combined", true);
        Check("new", store.HasNew());
        store.Clear();
        Equal("cleared", "", Order("LFMN"));
    }

    private static void PositionChecks()
    {
        Equal("airport of a position", "LFMN", OwnAirport.ToAirport("LFMN_TWR"));
        Equal("airport of a bare callsign", "LFPG", OwnAirport.ToAirport("lfpg"));
        Equal("no airport", null, OwnAirport.ToAirport(""));

        var stations = new TrackAudioStations();
        bool P(string json) => stations.Process(JsonDocument.Parse(json).RootElement);
        Check("asks for the stations with voice", P("""{"type":"kVoiceConnectedState","value":{"connected":true}}"""));
        P("""{"type":"kStationStates","value":{"stations":[]}}""");
        Equal("none", null, stations.First);
        P("""{"type":"kStationStateUpdate","value":{"callsign":"UNICOM","frequency":1}}""");
        P("""{"type":"kStationAdded","value":{"callsign":"ADVISORY","frequency":122800000}}""");
        P("""{"type":"kStationAdded","value":{"callsign":"OTHER","frequency":121500000}}""");
        P("""{"type":"kStationAdded","value":{"callsign":"LFMN_TWR","frequency":2}}""");
        P("""{"type":"kStationAdded","value":{"callsign":"LFML_APP","frequency":3}}""");
        Equal("the first that came", "LFMN_TWR", stations.First);
        P("""{"type":"kStationStates","value":{"stations":[{"value":{"callsign":"LFML_APP","frequency":3,"tx":true}},{"value":{"callsign":"LFMN_TWR","frequency":2}}]}}""");
        Equal("stays the first", "LFMN_TWR", stations.First);
        P("""{"type":"kFrequencyRemoved","value":{"frequency":2}}""");
        Equal("removed", "LFML_APP", stations.First);
        P("""{"type":"kVoiceConnectedState","value":{"connected":false}}""");
        Equal("voice disconnected", null, stations.First);
        P("""{"type":"kStationStates","value":{"stations":[{"value":{"callsign":"LFLL_GND","frequency":3,"rx":true}},{"value":{"callsign":"LFLL_TWR","frequency":2,"tx":true}}]}}""");
        Equal("already there: the one that transmits", "LFLL_TWR", stations.First);
        Check("unexpected messages", !P("""{"type":"x"}""") && !P("""{"type":"kStationStates","value":{}}"""));
    }

    private static string CenterPixel(BitmapImage image)
    {
        using var bitmap = SkiaSharp.SKBitmap.Decode(image.ToArray());
        return bitmap.GetPixel(3, bitmap.Height / 2).ToString();
    }

    private static void ArtChecks(string? folder)
    {
        string Q(string? altimeter, string? metar = null, string? text = null, Measurement? pressure = null) =>
            AtisArt.Qnh(new AtisValue { Altimeter = altimeter, Metar = metar, TextAtis = text, Pressure = pressure });
        Equal("QNH", "1013", Q("Q1013"));
        Equal("QNH below 1000", "998", Q("Q0998"));
        Equal("altimeter", "29.92", Q("A2992"));
        Equal("QNH of the METAR", "1021", Q(null, "LFMN 290130Z 27010KT CAVOK 12/08 Q1021 NOSIG"));
        Equal("QNH of the ATIS", "1007", Q("", null, "... TEMPERATURE 12 QNH 1007 QFE 1001"));
        Equal("QNH of the pressure", "1015", Q(null, null, null, new Measurement(1015, "HectoPascal")));
        Equal("altimeter of the pressure", "30.01", Q(null, null, null, new Measurement(3001, "MercuryInch")));
        Equal("no QNH", "----", Q(null));

        AtisValue A(string station, string letter, string q, string status, bool isNew = false) => new()
        {
            Station = station, AtisType = "Combined", AtisLetter = letter, Altimeter = q, NetworkConnectionStatus = status, IsNewAtis = isNew,
        };
        var on = A("LFMN", "K", "Q1013", "Connected");
        var images = new List<(string Label, BitmapImage Image)>
        {
            ("Statut : vATIS fermé", AtisArt.Render(AtisArt.DrawStatus(false, []), 144, 144)),
            ("Statut : rien en ligne", AtisArt.Render(AtisArt.DrawStatus(true, []), 144, 144)),
            ("Statut : connecté", AtisArt.Render(AtisArt.DrawStatus(true, [on]), 144, 144)),
            ("Statut : 2 connectés", AtisArt.Render(AtisArt.DrawStatus(true, [on, A("LFML", "B", "", "Connected")]), 144, 144)),
            ("Statut : observé", AtisArt.Render(AtisArt.DrawStatus(true, [A("LFML", "L", "", "Observer")]), 144, 144)),
            ("ATIS connecté par toi", AtisArt.Render(AtisArt.DrawAtis(on, "ATIS 1", true), 144, 144)),
            ("ATIS observé", AtisArt.Render(AtisArt.DrawAtis(A("LFML", "L", "Q0998", "Observer"), "ATIS 2", true), 144, 144)),
            ("Nouvel ATIS (clignote)", AtisArt.Render(AtisArt.DrawAtis(A("LFMN", "L", "Q1012", "Connected", true), "ATIS 1", true), 144, 144)),
            ("Nouvel ATIS : 2e couleur", AtisArt.Render(AtisArt.DrawAtis(A("LFMN", "L", "Q1012", "Connected", true), "ATIS 1", false), 144, 144)),
            ("Terrain contrôlé, hors ligne", AtisArt.Render(AtisArt.DrawAtis(A("LFMN", "A", "", "Disconnected"), "ATIS 1", true), 144, 144)),
            ("Rien à ce numéro", AtisArt.Render(AtisArt.DrawAtis(null, "ATIS 2", true), 144, 144)),
        };
        Check("a new ATIS is brighter, and blinks", images[5..9].Select(i => CenterPixel(i.Image)).Distinct().Count() == 4);

        if (folder is null)
        {
            return;
        }

        const int columns = 5, cell = 200, rowHeight = 190;
        using var sheet = new BitmapBuilder(columns * cell, rowHeight * ((images.Count + columns - 1) / columns));
        sheet.Clear(new BitmapColor(28, 30, 33));

        for (var n = 0; n < images.Count; n++)
        {
            var (x, y) = (n % columns * cell, n / columns * rowHeight);
            sheet.DrawImage(images[n].Image, x + 28, y + 10);
            sheet.DrawText(images[n].Label, x, y + 156, cell, 26, BitmapColor.White, 13);
        }

        File.WriteAllBytes(Path.Combine(folder, "vatis-buttons.png"), sheet.ToArray(BitmapImageFormat.Png));
    }

    // The plugin is never loaded: it connects to nothing.
    private static void ReadyChecks()
    {
        var plugin = new Loupedeck.VatisPlugin.VatisPlugin();
        Check("widget", new ReadyCommand().IsWidget);
        Check("every button draws", new[] { "status", "atis1", "atis8" }.All(id => ReadyCommand.Draw(plugin, id, 90, 90) is { Width: 90 }));
        Check("unknown buttons", new[] { null, "", "atis", "atis0", "atisx" }.All(id => ReadyCommand.Draw(plugin, id, 90, 90) is null));
        plugin.Store.Update(new AtisValue { Station = "LFMN", AtisType = "Combined", AtisLetter = "K", NetworkConnectionStatus = "Connected" });
        Check("without a position, the first connected", plugin.Find(1) is { Station: "LFMN" } && plugin.Find(2) is null);
    }
}
