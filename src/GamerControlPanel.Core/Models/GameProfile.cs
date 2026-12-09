using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace GamerControlPanel.Core.Models;

/// <summary>
/// Settings applied while a game runs. The profile with <see cref="DefaultId"/> is the
/// desktop profile, used when no game is running.
/// </summary>
public partial class GameProfile : ObservableObject
{
    public const string DefaultId = "default";
    public const int MaxNameLength = 64;

    public int SchemaVersion { get; set; } = 1;

    [ObservableProperty] private string _id = "";
    [ObservableProperty] private string _name = "";

    /// <summary>Game this profile belongs to (stage 2). Null for profiles without a game.</summary>
    [ObservableProperty] private string? _gameId;

    public DisplaySettings Display { get; set; } = new();
    public CrosshairSettings Crosshair { get; set; } = new();
    public OverlaySettings Overlay { get; set; } = new();
    public BoostSettings Boost { get; set; } = new();
    public GraphicsSettings Graphics { get; set; } = new();

    /// <summary>Resolution switched to while this profile's game runs (e.g. 4:3 stretched).</summary>
    public ResolutionSettings Resolution { get; set; } = new();

    [JsonIgnore]
    public bool IsDefault => string.Equals(Id, DefaultId, StringComparison.Ordinal);

    partial void OnIdChanged(string value) => OnPropertyChanged(nameof(IsDefault));

    /// <summary>Repairs missing sections and out-of-range values after loading from disk.</summary>
    public void Normalize(string fallbackName)
    {
        Display ??= new DisplaySettings();
        Crosshair ??= new CrosshairSettings();
        Overlay ??= new OverlaySettings();
        Boost ??= new BoostSettings();
        Graphics ??= new GraphicsSettings();
        Resolution ??= new ResolutionSettings();

        Display.Normalize();
        Crosshair.Normalize();
        Overlay.Normalize();
        Boost.Normalize();
        Graphics.Normalize();
        Resolution.Normalize();

        var name = string.IsNullOrWhiteSpace(Name) ? fallbackName : Name.Trim();
        Name = name.Length > MaxNameLength ? name[..MaxNameLength] : name;
    }
}
