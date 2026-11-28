using System.IO;
using Nebo.Client.Core;
using Nebo.Client.Map.Gpu;
using SkiaSharp;

namespace Nebo.Client.Dev;

/// <summary>Development aid: <c>Nebo.Client.exe --milsheet &lt;png&gt;</c> draws every ground and
/// ship symbol class (Mil2525) for each identity on a dark map tone, as the map draws them, then
/// exits. No connection needed.</summary>
public static class MilSheet
{
    public static bool TryRun(string[] args)
    {
        if (args.Length < 2 || args[0] != "--milsheet") return false;
        string?[] ground = [null, "sam_lr", "sam_mr", "sam_sr", "sam", "aaa", "manpads", "ewr", "tank", "ifv", "artillery", "mlrs", "ssm", "infantry", "logistics"];
        string?[] ships = [null, "carrier", "cruiser", "destroyer", "frigate", "patrol", "amphibious", "cargo", "submarine"];
        var rows = new (SymbolKind Kind, string? Cls)[ground.Length + ships.Length];
        for (int i = 0; i < ground.Length; i++) rows[i] = (SymbolKind.Ground, ground[i]);
        for (int i = 0; i < ships.Length; i++) rows[ground.Length + i] = (SymbolKind.Ship, ships[i]);
        Identity[] ids = [Identity.Hostile, Identity.Friendly, Identity.Unknown];
        SKColor[] inks = [SKColor.Parse("#FF5A4F"), SKColor.Parse("#4DA3FF"), SKColor.Parse("#FFD84A")];
        const int cell = 44, label = 110, scale = 2;
        var w = label + ids.Length * cell;
        var h = rows.Length * cell;
        using var surface = SKSurface.Create(new SKImageInfo(w * scale, h * scale));
        var c = surface.Canvas;
        c.Scale(scale);
        c.Clear(SKColor.Parse("#20262d"));
        for (int r = 0; r < rows.Length; r++)
        {
            var y = r * cell + cell / 2f;
            Text.Draw(c, $"{rows[r].Kind} {rows[r].Cls ?? "(none)"}", 6, y - 7, SKColor.Parse("#cfd6de"), null, Text.Face.Regular, 11);
            for (int i = 0; i < ids.Length; i++)
                Mil2525.Draw(c, rows[r].Kind, rows[r].Cls, ids[i], new SKPoint(label + i * cell + cell / 2f, y), inks[i], SKColor.Parse("#C0101418"), 1.6f);
        }
        using var png = surface.Snapshot().Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(args[1], png.ToArray());
        return true;
    }
}
