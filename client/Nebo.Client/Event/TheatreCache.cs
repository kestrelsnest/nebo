using System.IO;
using System.Text.Json;
using Nebo.Client.Core;

namespace Nebo.Client.Event;

/// <summary>Theatres as servers sent them, kept on disk (cache\theatres\&lt;id&gt;.json) so the
/// Event tab can draw a mission's theatre without a connection.</summary>
public static class TheatreCache
{
    private static string Dir => Path.Combine(AppPaths.Cache, "theatres");
    private static string FileOf(string id) => Path.Combine(Dir, string.Concat(id.Split(Path.GetInvalidFileNameChars())) + ".json");

    public static void Save(Theatre theatre)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FileOf(theatre.Id), JsonSerializer.Serialize(theatre));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { AppLog.Write($"theatre cache: {ex.Message}"); }
    }

    public static Theatre? Load(string id)
    {
        try { return File.Exists(FileOf(id)) ? JsonSerializer.Deserialize<Theatre>(File.ReadAllText(FileOf(id))) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }
}
