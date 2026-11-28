// Frame and icon geometry from milsymbol (https://github.com/spatialillusions/milsymbol),
// Copyright (c) Måns Beckman, MIT License: see THIRD-PARTY-NOTICES.md.
using Nebo.Client.Core;
using SkiaSharp;

namespace Nebo.Client.Map.Gpu;

/// <summary>Ground units and ships as MIL-STD-2525 / APP-6 unit symbols, frame only: the frame
/// gives identity and domain (hostile diamond, friendly rectangle on land and circle at sea,
/// unknown quatrefoil; submarines the lower half), the icon inside the class the server sends
/// (<see cref="Unit.Cls"/>). Geometry ported from milsymbol 2.x (MIT, Måns Beckman), in its
/// 200×200 symbol space centred on (100, 100); no class draws the bare frame.</summary>
public static class Mil2525
{
    private static readonly float Scale = MapStyle.Number("symbols.mil.scale");

    /// <summary>Half the height of a symbol on screen (DIPs): where labels below it start.</summary>
    public static float HalfHeight => 72 * Scale;

    private enum Domain { Land, Sea, Sub }

    private abstract record Part;
    private sealed record Line(string D) : Part;           // stroked
    private sealed record Solid(string D) : Part;          // filled and stroked
    private sealed record Ring(float R, bool Fill) : Part; // circle at the centre
    private sealed record Label(string Text, float Y, float Size) : Part;

    // Frames: [domain][identity] (Hostile, Friendly, Unknown).
    private const string Diamond = "M100,28 L172,100 100,172 28,100 Z";
    private const string Quatrefoil = "M63,63 C63,20 137,20 137,63 C180,63 180,137 137,137 C137,180 63,180 63,137 C20,137 20,63 63,63 Z";
    private static readonly Dictionary<(Domain, Identity), string> Frames = new()
    {
        [(Domain.Land, Identity.Hostile)] = Diamond,
        [(Domain.Land, Identity.Friendly)] = "M25,50 L175,50 175,150 25,150 Z",
        [(Domain.Land, Identity.Unknown)] = Quatrefoil,
        [(Domain.Sea, Identity.Hostile)] = Diamond,
        [(Domain.Sea, Identity.Friendly)] = "M40,100 A60,60 0 1 0 160,100 A60,60 0 1 0 40,100 Z",
        [(Domain.Sea, Identity.Unknown)] = Quatrefoil,
        [(Domain.Sub, Identity.Hostile)] = "M45,50 L45,130 100,180 155,130 155,50",
        [(Domain.Sub, Identity.Friendly)] = "M45,50 C45,150 85,170 100,170 115,170 155,150 155,50",
        [(Domain.Sub, Identity.Unknown)] = "M65,50 C10,50 15,140 65,140 65,190 135,190 135,140 185,140 190,50 135,50",
    };

    // Air defence dome and infantry cross: they follow the frame.
    private static readonly Dictionary<Identity, string> Dome = new()
    {
        [Identity.Hostile] = "M70,140 C70,115 130,115 130,140",
        [Identity.Friendly] = "M25,150 C25,110 175,110 175,150",
        [Identity.Unknown] = "M55,135 C65,115 135,115 145,135",
    };
    private static readonly Dictionary<Identity, string> Cross = new()
    {
        [Identity.Hostile] = "M60,70 L140,130 M60,130 L140,70",
        [Identity.Friendly] = "M25,50 L175,150 M25,150 L175,50",
        [Identity.Unknown] = "M50,65 L150,135 M50,135 L150,65",
    };

    private const string Missile = "M90,120 L90,90 C90,80 110,80 110,90 L110,120";
    private const string Oval = "M125,80 C150,80 150,120 125,120 L75,120 C50,120 50,80 75,80 Z";

    /// <summary>Icon parts per class; the lines "dome" and "cross" stand for the identity's own.</summary>
    private static readonly Dictionary<string, Part[]> Icons = new()
    {
        ["sam_lr"] = [new Line("dome"), new Line(Missile), new Line("M90,90 L110,90 M90,97 L110,97 M90,104 L110,104")],
        ["sam_mr"] = [new Line("dome"), new Line(Missile), new Line("M90,90 L110,90 M90,97 L110,97")],
        ["sam_sr"] = [new Line("dome"), new Line(Missile), new Line("M90,90 L110,90")],
        ["sam"] = [new Line("dome"), new Line(Missile)],
        ["aaa"] = [new Line("dome"), new Line("M100,80 L100,120 M92,90 L92,110 M108,90 L108,110")],
        ["manpads"] = [new Line("dome"), new Line(Missile),
            new Line("M85,80 L115,80 C120.54,80 125,84.46 125,90 L125,95 C125,100.54 120.54,105 115,105 L85,105 C79.46,105 75,100.54 75,95 L75,90 C75,84.46 79.46,80 85,80 Z"),
            new Label("S", 101, 20)],
        ["ewr"] = [new Line("M72,95 L102,70 102,95 132,70 M70,70 C70,105 85,120 120,120")],
        ["tank"] = [new Line(Oval)],
        ["ifv"] = [new Line("cross"), new Line(Oval)],
        ["artillery"] = [new Ring(15, true)],
        ["mlrs"] = [new Ring(15, true), new Line("M85,75 L100,60 115,75 M85,67 L100,52 115,67")],
        ["ssm"] = [new Line(Missile + " M100,120 L100,80"), new Label("T", 145, 30)],
        ["infantry"] = [new Line("cross")],
        ["logistics"] = [new Ring(20, false), new Line("M100,80 L100,120 M81,90.5 L119,109.5 M81,109.5 L119,90.5")],
        ["carrier"] = [new Solid("M80,100 L100,120 120,100 100,100 100,80 80,80 Z")],
        ["cruiser"] = [new Label("CC", 115, 42)],
        ["destroyer"] = [new Label("DD", 115, 42)],
        ["frigate"] = [new Label("FF", 115, 42)],
        ["amphibious"] = [new Label("LS", 115, 42)],
        ["patrol"] = [new Solid("M80,100 L100,120 120,100 110,100 110,80 90,80 90,100 Z")],
        ["cargo"] = [new Line("M75,100 L75,65 125,65 125,100 145,100 130,135 70,135 55,100 Z"), new Label("CA", 115, 30)],
        ["submarine"] = [new Solid("M75,110 L65,100 75,90 75,80 125,80 125,90 135,100 125,110 Z")],
    };

    private static readonly Dictionary<string, SKPath> Paths = [];

    private static SKPath PathOf(string d)
    {
        if (!Paths.TryGetValue(d, out var path)) Paths[d] = path = SKPath.ParseSvgPathData(d);
        return path;
    }

    private static readonly SKPaint StrokePaint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
    private static readonly SKPaint FillPaint = new() { IsAntialias = true, Style = SKPaintStyle.Fill };

    /// <summary>True when the class is one this draws an icon for.</summary>
    public static bool Knows(string? cls) => cls is not null && Icons.ContainsKey(cls);

    /// <summary>Draws the symbol centred on <paramref name="p"/>: a dark halo, then the frame and
    /// icon in <paramref name="ink"/>, lines <paramref name="width"/> DIPs wide.</summary>
    public static void Draw(SKCanvas canvas, SymbolKind kind, string? cls, Identity identity, SKPoint p, SKColor ink, SKColor halo, float width)
    {
        var domain = kind == SymbolKind.Ship ? (cls == "submarine" ? Domain.Sub : Domain.Sea) : Domain.Land;
        var parts = cls is not null && Icons.TryGetValue(cls, out var icon) ? icon : [];
        canvas.Save();
        canvas.Translate(p.X - 100 * Scale, p.Y - 100 * Scale);
        canvas.Scale(Scale);
        // Halo first under everything, so the symbol reads on imagery and on busy maps.
        if (halo.Alpha > 0) Layer(canvas, domain, identity, parts, halo, (width + 2.2f) / Scale, haloPass: true);
        Layer(canvas, domain, identity, parts, ink, width / Scale, haloPass: false);
        canvas.Restore();
    }

    private static void Layer(SKCanvas canvas, Domain domain, Identity identity, Part[] parts, SKColor color, float stroke, bool haloPass)
    {
        StrokePaint.Color = color;
        StrokePaint.StrokeWidth = stroke;
        FillPaint.Color = color;
        canvas.DrawPath(PathOf(Frames[(domain, identity)]), StrokePaint);
        foreach (var part in parts)
        {
            switch (part)
            {
                case Line l:
                    canvas.DrawPath(PathOf(l.D == "dome" ? Dome[identity] : l.D == "cross" ? Cross[identity] : l.D), StrokePaint);
                    break;
                case Solid s:
                    if (!haloPass) canvas.DrawPath(PathOf(s.D), FillPaint);
                    canvas.DrawPath(PathOf(s.D), StrokePaint);
                    break;
                case Ring r:
                    if (r.Fill && !haloPass) canvas.DrawCircle(100, 100, r.R, FillPaint);
                    canvas.DrawCircle(100, 100, r.R, StrokePaint);
                    break;
                case Label t:
                    var font = Text.Font(Text.Face.Bold, t.Size);
                    var x = 100 - font.MeasureText(t.Text) / 2;
                    if (haloPass) canvas.DrawText(t.Text, x, t.Y, font, StrokePaint);
                    else canvas.DrawText(t.Text, x, t.Y, font, FillPaint);
                    break;
            }
        }
    }
}
