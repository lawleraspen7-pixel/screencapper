using System.IO;
using System.Text.Json;
using ScreenCapper.Models;

namespace ScreenCapper.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _settingsPath;

    public SettingsService()
    {
        var appFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ScreenCapper");

        _settingsPath = Path.Combine(appFolder, "settings.json");
    }

    public CaptureSettings Load()
    {
        var defaults = CreateDefaultSettings();

        if (!File.Exists(_settingsPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
            Directory.CreateDirectory(defaults.OutputFolder);
            Save(defaults);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath);
            var loaded = JsonSerializer.Deserialize<CaptureSettings>(json);
            if (loaded is null)
            {
                return defaults;
            }

            if (string.IsNullOrWhiteSpace(loaded.OutputFolder))
            {
                loaded.OutputFolder = defaults.OutputFolder;
            }

            Directory.CreateDirectory(loaded.OutputFolder);
            return loaded;
        }
        catch
        {
            Directory.CreateDirectory(defaults.OutputFolder);
            return defaults;
        }
    }

    public void Save(CaptureSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        Directory.CreateDirectory(settings.OutputFolder);
        var json = JsonSerializer.Serialize(settings, SerializerOptions);
        File.WriteAllText(_settingsPath, json);
    }

    private static CaptureSettings CreateDefaultSettings()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "ScreenCapper");

        return new CaptureSettings
        {
            OutputFolder = folder
        };
    }
}
