using System.Text.Json;

namespace BubbleAuth.Core.Models;

public sealed class AppSettingsStore(string directory)
{
    private readonly string path = Path.Combine(Path.GetFullPath(directory), "settings.json");

    public AppSettings Load()
    {
        if (!File.Exists(path)) return new AppSettings();
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize<AppSettings>(file) ?? throw new JsonException("Empty settings object.");
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Create(temp)) JsonSerializer.Serialize(stream, settings);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
