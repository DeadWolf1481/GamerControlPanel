using System.Text;
using GamerControlPanel.Core.Sensitivity;

namespace GamerControlPanel.Core.Tests;

public class SensitivityTests
{
    private static readonly SensitivityGame Cs2 = new() { Id = "cs2", Name = "Counter-Strike 2", Yaw = 0.022, Field = "Sensitivity", Min = 0.01, Max = 8, Decimals = 2 };
    private static readonly SensitivityGame Valorant = new() { Id = "valorant", Name = "Valorant", Yaw = 0.07, Field = "Sensitivity", Min = 0.01, Max = 10, Decimals = 3 };

    [Fact]
    public void The_same_turn_per_centimetre_in_both_games()
    {
        var valorant = SensitivityMath.Convert(1.0, Cs2.Yaw, 800, Valorant.Yaw, 800);

        Assert.Equal(0.3143, valorant, 4);
        Assert.Equal(SensitivityMath.Cm360(1.0, Cs2.Yaw, 800), SensitivityMath.Cm360(valorant, Valorant.Yaw, 800), 9);
        Assert.Equal(51.95, SensitivityMath.Cm360(1.0, Cs2.Yaw, 800), 2);
        Assert.Equal(0.5, SensitivityMath.Convert(1.0, Cs2.Yaw, 400, Cs2.Yaw, 800), 9); // double the DPI, half the sensitivity
        Assert.Equal(800, SensitivityMath.EffectiveDpi(1.0, 800));
    }

    [Fact]
    public void Bad_input_gives_no_number_and_menu_limits_are_kept()
    {
        Assert.True(double.IsNaN(SensitivityMath.Convert(0, Cs2.Yaw, 800, Valorant.Yaw, 800)));
        Assert.True(double.IsNaN(SensitivityMath.Cm360(1, Cs2.Yaw, 0)));
        Assert.Equal(0.314, SensitivityMath.ForMenu(0.31428, Valorant));
        Assert.Null(SensitivityMath.ForMenu(12, Valorant));
        Assert.Null(SensitivityMath.ForMenu(0.001, Cs2));
        Assert.Null(SensitivityMath.ForMenu(double.NaN, Cs2));
    }

    [Fact]
    public void Catalog_skips_invalid_and_duplicate_games()
    {
        const string json = """
            { "updated": "2026-12-09", "games": [
              { "id": "cs2", "name": "Counter-Strike 2", "yaw": 0.022, "field": "Sensitivity", "min": 0.01, "max": 8, "decimals": 2,
                "note": { "tr": "Varsayılan ayarlar", "en": "Default settings" } },
              { "id": "cs2", "name": "Again", "yaw": 0.022, "field": "Sensitivity", "min": 0.01, "max": 8, "decimals": 2 },
              { "id": "bad", "name": "Zero yaw", "yaw": 0, "field": "Sensitivity", "min": 0, "max": 8, "decimals": 2 },
              { "id": "bad2", "name": "Max below min", "yaw": 0.01, "field": "Sensitivity", "min": 5, "max": 1, "decimals": 2 }
            ] }
            """;
        var catalog = new SensitivityCatalog();

        Assert.True(catalog.Load(new MemoryStream(Encoding.UTF8.GetBytes(json)), "test"));

        var game = Assert.Single(catalog.Games);
        Assert.Equal("Varsayılan ayarlar", game.Note!.Get("tr"));
        Assert.Equal("2026-12-09", catalog.Updated);
        Assert.False(new SensitivityCatalog().Load(new MemoryStream(Encoding.UTF8.GetBytes("{ nope")), "bad"));
    }
}
