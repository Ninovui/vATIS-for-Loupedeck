namespace Loupedeck.VatisPlugin.Rendering;

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Loupedeck.VatisPlugin.Vatis;

/// <summary>Draws the buttons: the station, the letter and the QNH. The color tells the state.</summary>
public static partial class AtisArt
{
    public const String Connected = "#1a5599";
    public const String Observed = "#3a5a66";
    public const String New = "#ffd800";
    public const String NewOther = "#ff5a00";
    public const String Offline = "#17191c";
    public const String Alert = "#c01c28";
    public const String Good = "#0b7d36";

    /// <param name="placeholder">Shown when there is no station.</param>
    /// <param name="phase">Alternates while a new ATIS blinks.</param>
    public static String DrawAtis(AtisValue? atis, String placeholder, Boolean phase)
    {
        var isOnline = atis?.NetworkConnectionStatus is NetworkStatus.Connected or NetworkStatus.Observer;
        var isNew = isOnline && atis?.IsNewAtis == true;
        var background = isNew ? phase ? New : NewOther
            : atis?.NetworkConnectionStatus == NetworkStatus.Connected ? Connected
            : isOnline ? Observed
            : Offline;
        var color = isNew && phase ? "#000000" : isOnline ? "#ffffff" : "#6d7278";
        var svg = Open(background);

        if (atis is null)
        {
            Text(svg, placeholder, 72, 82, 28, 132, color);
            return svg.Append("</svg>").ToString();
        }

        Text(svg, (atis.Station ?? placeholder).ToUpperInvariant(), 72, 30, 22, 132, color);
        Text(svg, isOnline ? atis.AtisLetter ?? "-" : "OFF", 72, 84, 54, 132, color);
        Text(svg, isOnline ? Qnh(atis) : "----", 72, 130, 42, 136, color);
        return svg.Append("</svg>").ToString();
    }

    /// <summary>State of vATIS as a whole.</summary>
    public static String DrawStatus(Boolean isOpen, IReadOnlyList<AtisValue> online)
    {
        var connected = online.Where(atis => atis.NetworkConnectionStatus == NetworkStatus.Connected).ToList();
        var (background, state) = !isOpen ? (Alert, "CLOSED")
            : connected.Count == 1 ? (Good, connected[0].Station ?? "1 ATIS")
            : connected.Count > 1 ? (Good, $"{connected.Count} ATIS")
            : online.Count > 0 ? (Observed, $"OBS {online.Count}")
            : (Alert, "DISC");

        var svg = Open(background);
        svg.Append("<g transform='translate(42 8) scale(2.5)' fill='#ffffff'><path d='M6.5 18.5h11a4 4 0 0 0 .5-8 6 6 0 0 0-11.5-1.3A4.7 4.7 0 0 0 6.5 18.5z'/>");

        if (background == Alert)
        {
            svg.Append("<path d='M4 3l17 18' stroke='#000000' stroke-width='2.5' fill='none'/>");
        }

        svg.Append("</g>");
        Text(svg, "vATIS", 72, 98, 24, 132, "#ffffff");
        Text(svg, state, 72, 130, 28, 132, "#ffffff");
        return svg.Append("</svg>").ToString();
    }

    /// <summary>The pressure from vATIS, or else from the METAR or the ATIS it publishes.</summary>
    public static String Qnh(AtisValue atis)
    {
        var text = Altimeter().Match(atis.Altimeter ?? "") is { Success: true } altimeter ? altimeter
            : Altimeter().Match(atis.Metar ?? "") is { Success: true } metar ? metar
            : null;

        if (text is not null)
        {
            var digits = text.Groups[2].Value;
            return text.Groups[1].Value == "A" ? $"{digits[..2]}.{digits[2..]}" : digits.TrimStart('0');
        }

        if (atis.Pressure is { ActualValue: > 0 } pressure)
        {
            return pressure.ActualUnit == Units.MercuryInch
                ? (pressure.ActualValue / (pressure.ActualValue > 100 ? 100 : 1)).ToString("00.00", CultureInfo.InvariantCulture)
                : pressure.ActualValue.ToString("0", CultureInfo.InvariantCulture);
        }

        return SpokenQnh().Match(atis.TextAtis ?? "") is { Success: true } spoken ? spoken.Groups[1].Value : "----";
    }

    [GeneratedRegex(@"\b([QA])\s?(\d{4})\b")]
    private static partial Regex Altimeter();

    [GeneratedRegex(@"\bQNH\D{0,3}(\d{3,4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SpokenQnh();

    private static StringBuilder Open(String background)
    {
        var svg = new StringBuilder();
        svg.Append("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 144 144'>");

        // The service takes a single color SVG for an icon and repaints it white.
        svg.Append("<rect width='0' height='0' fill='#010203'/><rect width='0' height='0' fill='#030201'/>");
        svg.Append(CultureInfo.InvariantCulture, $"<rect width='144' height='144' fill='{background}'/>");
        return svg.Append("<rect width='144' height='5' fill='#ffffff' fill-opacity='0.18'/><rect y='139' width='144' height='5' fill='#000000' fill-opacity='0.25'/>");
    }

    private static void Text(StringBuilder svg, String text, Int32 x, Int32 y, Int32 size, Int32 maximumWidth, String color)
    {
        // Verdana bold is about 0.75 times as wide as high.
        var fit = Math.Max(10, Math.Min(size, (Int32)(maximumWidth / (Math.Max(1, text.Length) * 0.75))));
        svg.Append(CultureInfo.InvariantCulture, $"<text x='{x}' y='{y}' font-family='Verdana' font-weight='bold' font-size='{fit}' text-anchor='middle' fill='{color}'>{WebUtility.HtmlEncode(text)}</text>");
    }

    /// <summary>The image of a description.</summary>
    public static BitmapImage Render(String svg, Int32 width, Int32 height)
    {
        using var builder = new BitmapBuilder(width, height);
        builder.Clear(BitmapColor.Black);
        using var image = BitmapImage.FromSvg(svg.Replace("<svg ", $"<svg width='{width}' height='{height}' ")) ?? throw new FormatException("Invalid SVG.");
        builder.DrawImage(image, 0, 0, width, height);
        return builder.ToImage();
    }
}
