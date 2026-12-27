using System.Windows;

namespace TarkovHelper.Windows;

public partial class WinterBalanceWindow : Window
{
    public sealed record Round(string Name, string Damage, string Penetration, string ArmorDamage);

    // English Wiki Ballistics 369114 -> 372464, checked against 1.4.0.0.49581.
    public static IReadOnlyList<Round> Rounds { get; } =
    [
        new("5.7×28  SS190", "49 → 47", "37 → 42", "43 → 45"),
        new("5.7×28  L191", "53 → 51", "33 → 38", "41"),
        new("5.7×28  SS201 · 신규", "55", "30", "35"),
        new("5.7×28  SB193", "59 → 52", "27 → 24", "37 → 30"),
        new("5.7×28  SS197SR", "62 → 64", "25 → 20", "22"),
        new("5.7×28  R37.X", "81 → 78", "11 → 14", "9 → 12"),
        new("5.7×28  SS198LF", "70", "17", "19"),
        new("5.7×28  R37.F", "98", "8", "7"),
        new("9×19  PBP gzh", "44", "39 → 41", "55 → 67")
    ];

    public WinterBalanceWindow()
    {
        InitializeComponent();
        Ammo.ItemsSource = Rounds;
    }
}
