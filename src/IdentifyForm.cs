namespace LazyScreen;

/// <summary>Grand numero affiche au centre d'un ecran pendant quelques secondes.</summary>
public class IdentifyForm : DarkForm
{
    readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };

    public IdentifyForm(MonitorInfo m)
    {
        var center = new Point(m.Bounds.X + m.Bounds.Width / 2, m.Bounds.Y + m.Bounds.Height / 2);
        S = Theme.ScaleAt(center);
        int W = P(300), H = P(230);
        AddLabel(m.Number.ToString(), Theme.SemiBold(110 * S), m.Primary ? Theme.Accent : Theme.Text, 0, P(10), W, P(150))
            .TextAlign = ContentAlignment.MiddleCenter;
        AddLabel(m.Name, Theme.UiFont(18 * S, FontStyle.Bold), Theme.Text, P(10), P(160), W - P(20), P(28))
            .TextAlign = ContentAlignment.MiddleCenter;
        AddLabel((m.Primary ? L.T("Main · ", "Principal · ") : "") + $"{m.Bounds.Width}×{m.Bounds.Height} · {m.RefreshText}", Theme.UiFont(13 * S), Theme.TextDim, P(10), P(190), W - P(20), P(24))
            .TextAlign = ContentAlignment.MiddleCenter;
        ClientSize = new Size(W, H);
        Location = new Point(center.X - W / 2, center.Y - H / 2);
        timer.Tick += (_, _) => Close();
        foreach (Control c in Controls) c.Click += (_, _) => Close();
        Click += (_, _) => Close();
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnShown(EventArgs e) { base.OnShown(e); timer.Start(); }
    protected override void OnFormClosed(FormClosedEventArgs e) { timer.Dispose(); base.OnFormClosed(e); }
}
