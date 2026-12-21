using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SpireSim2.Core;
using SpireSim2.GameData;

namespace SpireSim2.Workbench.Wpf;

public partial class ScenarioEditor : Window
{
    public sealed record CardChoice(CardId Id, string Label);
    // WPF selection needs instance identity, including for identical cards/enemies.
    public sealed class DraftRow<T>(T value)
    {
        public T Value { get; } = value;
        public string Name => Value is ScenarioCard card ? DisplayNames.Card(card.CardId) : "";
    }
    private readonly ObservableCollection<DraftRow<ScenarioCard>> deck = new();
    private readonly ObservableCollection<DraftRow<ScenarioEnemy>> enemies = new();
    private readonly ObservableCollection<DraftRow<ScenarioBuff>> buffs = new();
    private readonly CardChoice[] choices = ScenarioBuilder.AllowedCards
        .Select(id => new CardChoice(id, DisplayNames.Card(id) +
            (id == CardId.GiantRock ? " (generated)" : id == CardId.UnplayableStatus ? " (test status)" : ""))).ToArray();
    private bool ready;
    public ScenarioDefinition? Result { get; private set; }

    public ScenarioEditor(ScenarioDefinition template, string? notice = null)
    {
        InitializeComponent();
        ScenarioBuilder.Validate(template);
        if (notice is not null) TemplateNotice.Text = notice;
        NameInput.Text = template.Name;
        Set(SeedInput, template.Seed);
        ShuffleInput.IsChecked = template.ShuffleDeck;
        var p = template.Player;
        Set(PlayerMaxHp, p.MaxHp); Set(PlayerHp, p.Hp);
        Set(PlayerStrength, p.Strength); Set(PlayerDexterity, p.Dexterity);
        Set(PlayerWeak, p.Weak); Set(PlayerVulnerable, p.Vulnerable); Set(PlayerStars, p.Stars);
        OpeningEnergy.Text = p.OpeningEnergy?.ToString(CultureInfo.InvariantCulture) ?? "";
        OpeningBlock.Text = p.OpeningBlock?.ToString(CultureInfo.InvariantCulture) ?? "";
        foreach (var enemy in template.Enemies) enemies.Add(new(enemy));
        foreach (var card in template.Deck) deck.Add(new(card));
        foreach (var buff in template.StartingBuffs) buffs.Add(new(buff));
        DeckGrid.ItemsSource = deck;
        EnemyGrid.ItemsSource = enemies;
        BuffGrid.ItemsSource = buffs;
        BuffPicker.ItemsSource = ScenarioBuilder.AllowedBuffs;
        BuffPicker.SelectedIndex = 0;
        ready = true;
        RefreshCards();
        RefreshCounts();
        EditorStatus.Text = "Changes are local to this draft.";
    }

    private static void Set(TextBox box, int value) => box.Text = value.ToString(CultureInfo.InvariantCulture);
    private static void Set(TextBox box, ulong value) => box.Text = value.ToString(CultureInfo.InvariantCulture);
    private static int Int(TextBox box, string label, int min, int max)
    {
        if (!int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ||
            value < min || value > max)
            throw new InvalidDataException($"{label}: enter an integer between {min} and {max}.");
        return value;
    }
    private static int Modifier(TextBox box, string label, bool signed = false) =>
        Int(box, label, signed ? -ScenarioBuilder.MaxModifier : 0, ScenarioBuilder.MaxModifier);
    private static int? Optional(TextBox box, string label) =>
        string.IsNullOrWhiteSpace(box.Text) ? null : Modifier(box, label);

    private ScenarioDefinition BuildDraft()
    {
        if (EnemyGrid.SelectedItem is DraftRow<ScenarioEnemy> selected && ReadEnemy() != selected.Value)
            throw new InvalidDataException("Enemy fields changed. Update selected or Add before saving/starting.");
        if (!ulong.TryParse(SeedInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            throw new InvalidDataException("Seed must be an unsigned 64-bit integer.");
        var player = new ScenarioPlayer(Int(PlayerMaxHp, "Max HP", 1, ScenarioBuilder.MaxHp),
            Int(PlayerHp, "Current HP", 1, ScenarioBuilder.MaxHp),
            Modifier(PlayerStrength, "Strength", true), Modifier(PlayerDexterity, "Dexterity", true),
            Modifier(PlayerWeak, "Weak"), Modifier(PlayerVulnerable, "Vulnerable"),
            Modifier(PlayerStars, "Stars"), Optional(OpeningEnergy, "Opening energy"), Optional(OpeningBlock, "Opening block"));
        var result = new ScenarioDefinition
        {
            Name = NameInput.Text.Trim(), Seed = seed, ShuffleDeck = ShuffleInput.IsChecked == true,
            Player = player, Enemies = enemies.Select(r => r.Value).ToArray(), Deck = deck.Select(r => r.Value).ToArray(),
            StartingBuffs = buffs.Select(r => r.Value).ToArray()
        };
        ScenarioBuilder.Validate(result);
        return result;
    }

    private void RefreshCounts()
    {
        DeckTitle.Text = $"Deck ({deck.Count} cards)";
        EnemyCountText.Text = $"Test enemies ({enemies.Count})";
    }

    private void RefreshCards()
    {
        var selected = CardPicker.SelectedItem as CardChoice;
        string search = CardFilter.Text.Trim();
        var visible = choices.Where(c => c.Label.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            c.Id.ToString().Contains(search, StringComparison.OrdinalIgnoreCase)).ToArray();
        CardPicker.ItemsSource = visible;
        CardPicker.SelectedItem = visible.FirstOrDefault(c => c.Id == selected?.Id) ?? visible.FirstOrDefault();
    }

    private void CardFilter_Changed(object sender, TextChangedEventArgs e)
    {
        if (ready) RefreshCards();
    }

    private void RunDraftEdit(Action edit)
    {
        try { edit(); RefreshCounts(); EditorStatus.Text = "Draft updated."; }
        catch (Exception ex) { EditorStatus.Text = ex.Message; }
    }

    private void AddCard_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() =>
    {
        if (CardPicker.SelectedItem is not CardChoice card) throw new InvalidDataException("Choose a card.");
        int count = Int(QuantityInput, "Quantity", 1, ScenarioBuilder.MaxDeckSize);
        if (deck.Count + count > ScenarioBuilder.MaxDeckSize) throw new InvalidDataException("Deck limit exceeded.");
        for (int i = 0; i < count; i++) deck.Add(new(new ScenarioCard(card.Id, AddUpgraded.IsChecked == true)));
        DeckGrid.SelectedIndex = deck.Count - 1;
        DeckGrid.ScrollIntoView(DeckGrid.SelectedItem);
    });

    private void ToggleUpgrade_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() =>
    {
        int i = Selected(DeckGrid, "card");
        deck[i] = new(deck[i].Value with { Upgraded = !deck[i].Value.Upgraded });
        DeckGrid.SelectedIndex = i;
    });
    private void RemoveCard_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Remove(deck, DeckGrid, "card"));
    private void ClearDeck_Click(object sender, RoutedEventArgs e) => RunDraftEdit(deck.Clear);
    private void CardUp_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(deck, DeckGrid, -1, "card"));
    private void CardDown_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(deck, DeckGrid, 1, "card"));

    private ScenarioEnemy ReadEnemy()
    {
        int maxHp = Int(EnemyMaxHp, "Enemy max HP", 1, ScenarioBuilder.MaxHp);
        return new(maxHp, Int(EnemyHp, "Enemy HP", 1, maxHp),
            Modifier(EnemyStrength, "Enemy strength", true), Modifier(EnemyBlock, "Enemy block"),
            Modifier(EnemyWeak, "Enemy weak"), Modifier(EnemyVulnerable, "Enemy vulnerable"));
    }
    private void AddEnemy_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() =>
    {
        if (enemies.Count == ScenarioBuilder.MaxEnemies) throw new InvalidDataException("Enemy limit exceeded.");
        enemies.Add(new(ReadEnemy()));
        EnemyGrid.SelectedIndex = enemies.Count - 1;
    });
    private void UpdateEnemy_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() =>
    {
        int i = Selected(EnemyGrid, "enemy");
        enemies[i] = new(ReadEnemy());
        EnemyGrid.SelectedIndex = i;
    });
    private void Enemy_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EnemyGrid.SelectedItem is not DraftRow<ScenarioEnemy> row) return;
        var enemy = row.Value;
        Set(EnemyMaxHp, enemy.MaxHp); Set(EnemyHp, enemy.Hp);
        Set(EnemyStrength, enemy.Strength); Set(EnemyBlock, enemy.Block);
        Set(EnemyWeak, enemy.Weak); Set(EnemyVulnerable, enemy.Vulnerable);
    }
    private void RemoveEnemy_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Remove(enemies, EnemyGrid, "enemy"));
    private void EnemyUp_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(enemies, EnemyGrid, -1, "enemy"));
    private void EnemyDown_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(enemies, EnemyGrid, 1, "enemy"));

    private void Buff_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (BuffGrid.SelectedItem is not DraftRow<ScenarioBuff> row) return;
        var buff = row.Value;
        BuffPicker.SelectedItem = buff.BuffId;
        Set(BuffAmount, buff.Amount);
    }
    private void AddBuff_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() =>
    {
        if (BuffPicker.SelectedItem is not BuffId id) throw new InvalidDataException("Choose a buff.");
        var buff = new ScenarioBuff(id, Int(BuffAmount, "Amount", 1, ScenarioBuilder.MaxModifier));
        int index = -1;
        for (int i = 0; i < buffs.Count; i++) if (buffs[i].Value.BuffId == id) { index = i; break; }
        if (index >= 0) buffs[index] = new(buff);
        else { buffs.Add(new(buff)); index = buffs.Count - 1; }
        BuffGrid.SelectedIndex = index;
    });
    private void RemoveBuff_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Remove(buffs, BuffGrid, "buff"));
    private void BuffUp_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(buffs, BuffGrid, -1, "buff"));
    private void BuffDown_Click(object sender, RoutedEventArgs e) => RunDraftEdit(() => Move(buffs, BuffGrid, 1, "buff"));

    private static int Selected(DataGrid grid, string label) =>
        grid.SelectedIndex >= 0 ? grid.SelectedIndex : throw new InvalidDataException($"Select a {label} row.");

    private static void Remove<T>(ObservableCollection<T> list, DataGrid grid, string label)
    {
        int i = Selected(grid, label);
        list.RemoveAt(i);
        grid.SelectedIndex = Math.Min(i, list.Count - 1);
    }
    private static void Move<T>(ObservableCollection<T> list, DataGrid grid, int delta, string label)
    {
        int i = Selected(grid, label), target = i + delta;
        if (target < 0 || target >= list.Count) return;
        list.Move(i, target);
        grid.SelectedIndex = target;
        grid.ScrollIntoView(grid.SelectedItem);
    }

    internal static SaveFileDialog ScenarioSaveDialog() => new()
    {
        Filter = "SpireSim2 scenario (*.scenario.json)|*.scenario.json|JSON files (*.json)|*.json",
        DefaultExt = ".scenario.json", AddExtension = true, OverwritePrompt = true
    };
    private void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var scenario = BuildDraft();
            var dialog = ScenarioSaveDialog();
            if (dialog.ShowDialog(this) != true) return;
            ScenarioJson.SaveFile(dialog.FileName, scenario);
            EditorStatus.Text = $"Saved {Path.GetFileName(dialog.FileName)}. Active combat unchanged.";
        }
        catch (Exception ex) { EditorStatus.Text = ex.Message; }
    }
    private void Start_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var scenario = BuildDraft();
            // Check the actual opening effect chain before dismissing the dialog.
            _ = ScenarioBuilder.CreateStarted(new CombatSimulator(StarterData.Create()), scenario);
            Result = scenario;
            DialogResult = true;
        }
        catch (Exception ex) { Result = null; EditorStatus.Text = ex.Message; }
    }
}
