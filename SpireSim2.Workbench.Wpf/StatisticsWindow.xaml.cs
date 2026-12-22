using System.Windows;
using System.Windows.Controls;

namespace SpireSim2.Workbench.Wpf;

public partial class StatisticsWindow : Window
{
    private readonly CombatSession session;
    private CombatStatisticsView? view;
    private long observedRevision = -1;

    public StatisticsWindow(CombatSession session)
    {
        this.session = session;
        InitializeComponent();
        GroupingPicker.SelectedIndex = 0;
        Synchronize();
    }

    private static string Percent(double? value) => value is double n ? n.ToString("P1") : "—";
    private static string Number(double? value) => value is double n ? n.ToString("F2") : "—";

    public void Synchronize()
    {
        if (observedRevision == session.Revision) return;
        observedRevision = session.Revision;
        view = session.GetStatistics();
        var v = view;
        var t = v.Total;
        CoverageText.Text = $"{session.ScenarioName} · Turn {session.Turn} · {session.Outcome} · {v.RecordedDecisions:N0} recorded decisions · " +
            (v.FromCombatStart ? "From combat start" : $"Partial: from checkpoint at turn {v.OriginTurn} (prior draws/effects unknown)");
        EnergyText.Text = $"Drawn {t.Drawn:N0} · Executions {t.Executions:N0}\n" +
            $"Chosen {t.Chosen:N0} · Autoplay {t.AutoPlayed:N0} · Reshuffles {v.Reshuffles:N0}\n" +
            $"Energy available {v.EnergyAvailable:N0} · Paid {t.EnergySpent:N0}\n" +
            $"Expired {v.EnergyExpired:N0} · Other removed {v.EnergyRemoved:N0} · Remaining {v.RemainingEnergy:N0}\n" +
            $"Energy used {Percent(v.EnergyUseFraction)}";
        if (v.StartingEnergy != 0 || v.OpeningEnergyAdjustment != 0)
            EnergyText.Text += $"\nStarting {v.StartingEnergy:N0} · Setup adjustment {v.OpeningEnergyAdjustment:+#;-#;0}";
        DamageText.Text = $"Calculated {t.Damage:N0}\n" +
            $"Enemy HP lost {t.EnemyHp:N0} · Enemy block {t.EnemyBlock:N0}\n" +
            $"Overkill {t.Overkill:N0}\n" +
            $"HP damage / paid energy {Number(v.DamagePerEnergy)}\n" +
            $"Incoming calculated damage {v.IncomingDamage:N0}";
        BlockText.Text = $"Gained {t.BlockGained:N0} · Absorbed {v.BlockAbsorbed:N0}\n" +
            $"Expired {v.BlockExpired:N0} · Remaining {v.RemainingBlock:N0}\n" +
            $"Block used {Percent(v.BlockUseFraction)} · Gain / energy {Number(v.BlockPerEnergy)}\n" +
            $"HP lost to damage {v.IncomingHpLost:N0} · Other loss {v.OtherHpLost:N0}\nHP gained {v.HpGained:N0}";
        if (v.StartingBlock != 0 || v.OpeningBlockAdjustment != 0)
            BlockText.Text += $"\nStarting {v.StartingBlock:N0} · Setup adjustment {v.OpeningBlockAdjustment:+#;-#;0}";
        var u = v.Unattributed;
        UnattributedText.Text = $"Unattributed direct effects (no card identity): enemy HP {u.EnemyHp:N0} · enemy block {u.EnemyBlock:N0} · overkill {u.Overkill:N0} · block gained {u.BlockGained:N0}.";
        ReconciliationText.Text = v.EnergyBalanceDifference == 0 && v.BlockBalanceDifference == 0
            ? "Energy and block balances reconcile with the current state."
            : $"Unreconciled change: energy {v.EnergyBalanceDifference:+#;-#;0}, block {v.BlockBalanceDifference:+#;-#;0}. Some changes may not be observed.";
        UpdateRows();
    }

    private void GroupingChanged(object sender, SelectionChangedEventArgs e) => UpdateRows();

    private void UpdateRows()
    {
        if (view is null || CardGrid is null) return;
        CardGrid.ItemsSource = GroupingPicker.SelectedIndex == 1 ? view.ByInstance : view.ByDefinition;
    }
}
