using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerControlPanel.Core.Diagnostics;
using GamerControlPanel.Core.Localization;
using GamerControlPanel.Core.Sensitivity;
using GamerControlPanel.Core.Storage;

namespace GamerControlPanel.App.ViewModels;

/// <summary>One game in the "every game" table.</summary>
public sealed record SensitivityRow(string Name, string Field, string Value, bool OutOfRange, bool IsSource, bool IsTarget, bool IsMediumConfidence, string Note)
{
    public string? NoteTip => Note.Length > 0 ? Note : null;
}

/// <summary>
/// Mouse sensitivity converter: the same mouse movement turns the same amount in every game
/// (cm/360). Plain arithmetic; nothing is read from or written to any game.
/// </summary>
public sealed partial class SensitivityViewModel : ObservableObject
{
    private readonly SensitivityCatalog _catalog;
    private readonly SettingsService _settings;
    private bool _loading;

    [ObservableProperty] private SensitivityGame? _fromGame;
    [ObservableProperty] private SensitivityGame? _toGame;
    [ObservableProperty] private string _sensitivityText = "";
    [ObservableProperty] private string _dpiText = "";
    [ObservableProperty] private string _toDpiText = "";

    [ObservableProperty] private string _resultText = "";
    [ObservableProperty] private string _resultField = "";
    [ObservableProperty] private string _resultWarning = "";
    [ObservableProperty] private string _turnText = "";
    [ObservableProperty] private string _edpiText = "";
    [ObservableProperty] private string _inputError = "";
    [ObservableProperty] private string _fromNote = "";
    [ObservableProperty] private string _toNote = "";
    [ObservableProperty] private bool _hasResult;

    public SensitivityViewModel(SensitivityCatalog catalog, SettingsService settings)
    {
        _catalog = catalog;
        _settings = settings;
        Games = catalog.Games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        var current = settings.Current;
        _loading = true;
        FromGame = catalog.Find(current.SensitivityFromGame) ?? Games.FirstOrDefault();
        ToGame = catalog.Find(current.SensitivityToGame) ?? Games.FirstOrDefault(g => g != FromGame);
        SensitivityText = current.SensitivityValue.ToString("0.#####", CultureInfo.InvariantCulture);
        DpiText = current.SensitivityDpi.ToString(CultureInfo.InvariantCulture);
        ToDpiText = current.SensitivityToDpi.ToString(CultureInfo.InvariantCulture);
        _loading = false;
        Localizer.Instance.LanguageChanged += (_, _) => Recalculate();
        Recalculate();
    }

    public IReadOnlyList<SensitivityGame> Games { get; }

    public bool HasGames => Games.Count > 0;

    public ObservableCollection<SensitivityRow> AllGames { get; } = [];

    public string SourceText => Localizer.Format("Sensitivity.Source", _catalog.Updated ?? "?");

    public string? SourceDetails => _catalog.Source;

    partial void OnFromGameChanged(SensitivityGame? value) => Recalculate();

    partial void OnToGameChanged(SensitivityGame? value) => Recalculate();

    partial void OnSensitivityTextChanged(string value) => Recalculate();

    partial void OnDpiTextChanged(string value)
    {
        // The same mouse in both games, unless the player changes the second DPI.
        if (!_loading && ToDpiText == _lastDpiText)
        {
            ToDpiText = value;
        }

        _lastDpiText = value;
        Recalculate();
    }

    private string _lastDpiText = "";

    partial void OnToDpiTextChanged(string value) => Recalculate();

    [RelayCommand]
    private void Swap()
    {
        if (FromGame is null || ToGame is null || !HasResult)
        {
            return;
        }

        var result = ResultText;
        var dpi = DpiText;
        _loading = true;
        (FromGame, ToGame) = (ToGame, FromGame);
        SensitivityText = result;
        DpiText = ToDpiText;
        _lastDpiText = DpiText;
        ToDpiText = dpi;
        _loading = false;
        Recalculate();
    }

    [RelayCommand]
    private void Copy()
    {
        if (!HasResult)
        {
            return;
        }

        try
        {
            Clipboard.SetText(ResultText);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            Log.Warn("Could not copy the sensitivity to the clipboard.", ex);
        }
    }

    private void Recalculate()
    {
        if (_loading)
        {
            return;
        }

        var language = Localizer.Instance.CurrentLanguage;
        FromNote = NoteFor(FromGame, language);
        ToNote = NoteFor(ToGame, language);
        AllGames.Clear();
        HasResult = false;
        ResultText = ResultField = ResultWarning = TurnText = EdpiText = "";

        if (FromGame is not { } from || ToGame is not { } to)
        {
            InputError = "";
            return;
        }

        if (!TryNumber(SensitivityText, out var sensitivity) || sensitivity <= 0 || sensitivity > 1000)
        {
            InputError = Localizer.Get("Sensitivity.BadSensitivity");
            return;
        }

        if (!TryNumber(DpiText, out var dpi) || dpi < 50 || dpi > 64000 || !TryNumber(ToDpiText, out var toDpi) || toDpi < 50 || toDpi > 64000)
        {
            InputError = Localizer.Get("Sensitivity.BadDpi");
            return;
        }

        InputError = "";
        Save(sensitivity, (int)Math.Round(dpi), (int)Math.Round(toDpi));

        var culture = CultureInfo.GetCultureInfo(language == "tr" ? "tr-TR" : "en-US");
        var converted = SensitivityMath.Convert(sensitivity, from.Yaw, dpi, to.Yaw, toDpi);
        var forMenu = SensitivityMath.ForMenu(converted, to);
        HasResult = double.IsFinite(converted);
        ResultText = Format(forMenu ?? converted, to.ShownDecimals);
        ResultField = Localizer.Format("Sensitivity.ResultField", to.Name, to.Field);
        ResultWarning = forMenu is null && HasResult
            ? Localizer.Format("Sensitivity.OutOfRange", Format(to.Min ?? 0, to.ShownDecimals), to.Max is { } max ? Format(max, to.ShownDecimals) : "?")
            : "";

        var cm = SensitivityMath.Cm360(sensitivity, from.Yaw, dpi);
        TurnText = Localizer.Format("Sensitivity.Turn", cm.ToString("0.#", culture), (cm / SensitivityMath.CmPerInch).ToString("0.#", culture));
        EdpiText = Localizer.Format("Sensitivity.Edpi",
            from.Name, SensitivityMath.EffectiveDpi(sensitivity, dpi).ToString("0.##", culture),
            to.Name, SensitivityMath.EffectiveDpi(forMenu ?? converted, toDpi).ToString("0.##", culture));

        foreach (var game in Games)
        {
            var value = SensitivityMath.Convert(sensitivity, from.Yaw, dpi, game.Yaw, toDpi);
            var menu = SensitivityMath.ForMenu(value, game);
            AllGames.Add(new SensitivityRow(game.Name, game.Field, Format(menu ?? value, game.ShownDecimals), menu is null, game == from, game == to,
                game.IsMediumConfidence, NoteFor(game, language)));
        }
    }

    /// <summary>The game's caveat, after "not fully confirmed" when its sources disagree a little.</summary>
    private static string NoteFor(SensitivityGame? game, string language)
    {
        if (game is null)
        {
            return "";
        }

        var note = game.Note?.Get(language) ?? "";
        return game.IsMediumConfidence ? Localizer.Get("Sensitivity.Medium") + (note.Length > 0 ? " " + note : "") : note;
    }

    private void Save(double sensitivity, int dpi, int toDpi)
    {
        var current = _settings.Current;
        current.SensitivityFromGame = FromGame?.Id ?? current.SensitivityFromGame;
        current.SensitivityToGame = ToGame?.Id ?? current.SensitivityToGame;
        current.SensitivityValue = sensitivity;
        current.SensitivityDpi = dpi;
        current.SensitivityToDpi = toDpi;
    }

    /// <summary>Accepts "0.5" and "0,5" (Turkish keyboards).</summary>
    internal static bool TryNumber(string? text, out double value) =>
        double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value);

    /// <summary>As typed into the game: a dot, the game's decimals, no trailing zeros.</summary>
    private static string Format(double value, int decimals) =>
        double.IsFinite(value) ? value.ToString("0." + new string('#', Math.Max(decimals, 1)), CultureInfo.InvariantCulture) : "—";
}
