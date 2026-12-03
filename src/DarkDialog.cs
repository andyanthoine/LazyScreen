namespace LazyScreen;

public record DialogButton(string Text, ButtonKind Kind, string Result, string Glyph = null);

public class DialogResultData
{
    public string Result;
    public string Input;
    public bool Checked;
    public bool Checked2;
}

/// <summary>Boite de dialogue sombre : message, gros boutons, compte a rebours, saisie optionnelle.</summary>
public class DarkDialog : DarkForm
{
    readonly DialogResultData data = new();
    readonly string messageFormat;
    readonly TextLabel messageLabel;
    readonly System.Windows.Forms.Timer timer;
    readonly int totalSeconds;
    int remaining;
    readonly string timeoutResult;
    readonly TextBox input;
    readonly DarkButton check, check2;
    readonly Panel progress;
    int progressFullWidth;

    DarkDialog(Point near, string glyph, Color glyphColor, string title, string message, DialogButton[] buttons,
               int countdown, string timeoutResult, string inputDefault, string checkText, bool checkDefault,
               string check2Text = null, bool check2Default = false)
    {
        S = Theme.ScaleAt(near);
        messageFormat = message;
        totalSeconds = remaining = countdown;
        this.timeoutResult = timeoutResult;
        data.Result = timeoutResult ?? buttons.Last().Result;

        int W = P(buttons.Length >= 3 ? 580 : 440), pad = P(24);
        int y = pad;

        if (glyph != null)
        {
            if (glyph == Theme.GApp) Controls.Add(Theme.AppLogoBox(P(34), pad - P(2), y - P(1)));
            else AddLabel(glyph, Theme.IconFont(28 * S), glyphColor, pad, y);
            AddLabel(title, Theme.SemiBold(20 * S), Theme.Text, pad + P(44), y + P(2));
            y += P(44);
        }
        else
        {
            AddLabel(title, Theme.SemiBold(20 * S), Theme.Text, pad, y);
            y += P(36);
        }

        if (!string.IsNullOrEmpty(message))
        {
            var font = Theme.UiFont(14 * S);
            var sz = TextRenderer.MeasureText(Format(), font, new Size(W - 2 * pad, 0), TextFormatFlags.WordBreak);
            messageLabel = AddLabel(Format(), font, Theme.TextDim, pad, y, W - 2 * pad, sz.Height + P(4));
            y += sz.Height + P(16);
        }

        if (inputDefault != null)
        {
            var box = new CardPanel { S = S, Fill = Theme.Surface, BorderColor = Theme.Accent, Location = new Point(pad, y), Size = new Size(W - 2 * pad, P(42)) };
            input = new TextBox
            {
                BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text,
                Font = Theme.UiFont(15 * S), Text = inputDefault,
                Location = new Point(P(12), P(11)), Width = box.Width - P(24),
            };
            box.Controls.Add(input);
            Controls.Add(box);
            y += box.Height + P(12);
        }

        DarkButton MakeCheck(string text, bool on)
        {
            var c = new DarkButton
            {
                S = S, Text = text, Glyph = Theme.GCheck, Kind = ButtonKind.Ghost, Selected = on,
                Location = new Point(pad, y), Size = new Size(W - 2 * pad, P(40)), TextSize = 13,
            };
            c.GlyphColor = on ? Theme.Accent : Theme.TextDisabled;
            c.Click += (_, _) =>
            {
                c.Selected = !c.Selected;
                c.GlyphColor = c.Selected ? Theme.Accent : Theme.TextDisabled;
                c.Invalidate();
            };
            Controls.Add(c);
            y += c.Height + P(8);
            return c;
        }
        if (checkText != null) check = MakeCheck(checkText, checkDefault);
        if (check2Text != null) check2 = MakeCheck(check2Text, check2Default);
        if (check != null || check2 != null) y += P(4);

        y += P(4);
        int gap = P(10);
        int bw = (W - 2 * pad - gap * (buttons.Length - 1)) / buttons.Length;
        for (int i = 0; i < buttons.Length; i++)
        {
            var b = buttons[i];
            var btn = new DarkButton
            {
                S = S, Text = b.Text, Glyph = b.Glyph, Kind = b.Kind, Centered = true, TextSize = 15,
                Location = new Point(pad + i * (bw + gap), y), Size = new Size(bw, P(52)),
            };
            btn.Click += (_, _) => { data.Result = b.Result; Close(); };
            Controls.Add(btn);
        }
        y += P(52) + pad;

        if (countdown > 0)
        {
            progressFullWidth = W;
            progress = new Panel { BackColor = Theme.Accent, Location = new Point(0, y - P(4)), Size = new Size(W, P(4)) };
            Controls.Add(progress);
            timer = new System.Windows.Forms.Timer { Interval = 1000 };
            timer.Tick += (_, _) =>
            {
                remaining--;
                if (messageLabel != null) messageLabel.Text = Format();
                progress.Width = progressFullWidth * Math.Max(0, remaining) / totalSeconds;
                if (remaining <= 0) { data.Result = timeoutResult; Close(); }
            };
        }

        ClientSize = new Size(W, y);
        PlaceNear(near, center: true);
    }

    string Format() => messageFormat == null ? "" : messageFormat.Replace("{0}", remaining.ToString());

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.ForceForeground(Handle);
        timer?.Start();
        if (input != null) { input.Focus(); input.SelectAll(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && input != null) { data.Result = "ok"; Close(); return; }
        base.OnKeyDown(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer?.Stop();
        data.Input = input?.Text;
        data.Checked = check?.Selected ?? false;
        data.Checked2 = check2?.Selected ?? false;
        base.OnFormClosed(e);
    }

    // ------------------------------------------------------------------ raccourcis

    static DialogResultData Run(DarkDialog d) { d.ShowDialog(); return d.data; }

    /// <summary>L.T("Keep these display settings?", "Garder cette configuration ?") avec retour automatique.</summary>
    public static bool ConfirmKeep(Point near, int seconds = 15)
    {
        var r = Run(new DarkDialog(near, Theme.GMonitor, Theme.Accent, L.T("Keep these display settings?", "Garder cette configuration ?"),
            L.T("If you do nothing, the previous settings come back in {0} s.", "Sans réponse, l'ancienne configuration revient automatiquement dans {0} s."),
            new[]
            {
                new DialogButton(L.T("Keep", "Garder"), ButtonKind.Accent, "keep", Theme.GCheck),
                new DialogButton(L.T("Revert", "Annuler"), ButtonKind.Normal, "revert", Theme.GUndo),
            }, seconds, "revert", null, null, false));
        return r.Result == "keep";
    }

    /// <summary>Ferme la boite depuis le code (par ex. "Annuler" sur le telephone).</summary>
    public void CloseWith(string result) { data.Result = result; Close(); }

    /// <summary>Compte a rebours non bloquant avant de redemarrer / eteindre... : done("go" | "now" | "cancel").</summary>
    public static DarkDialog PcCountdown(Point near, string title, string message, int seconds, Action<string> done)
    {
        var d = new DarkDialog(near, Theme.GPower, Theme.Danger, title, message,
            new[]
            {
                new DialogButton(L.T("Cancel", "Annuler"), ButtonKind.Accent, "cancel", Theme.GUndo),
                new DialogButton(L.T("Now", "Maintenant"), ButtonKind.Normal, "now"),
            }, seconds, "go", null, null, false);
        d.TopMost = true;
        d.FormClosed += (_, _) => done(d.data.Result);
        d.Show();
        return d;
    }

    /// <summary>Erreur attrapee : on affiche le message, et on garde tout le detail (pile d'appels) dans log.txt.</summary>
    public static void Error(Point near, Exception ex, string prefix = null)
    {
        Settings.LogError("affichee a l'utilisateur", ex);
        var r = Run(new DarkDialog(near, "", Theme.Danger, L.T("Oops", "Oups"),
            (prefix ?? "") + ex.Message + L.T("\n\nThe details were saved in log.txt.", "\n\nLes détails sont enregistrés dans log.txt."),
            new[]
            {
                new DialogButton("OK", ButtonKind.Accent, "ok"),
                new DialogButton(L.T("Report the bug", "Signaler le bug"), ButtonKind.Normal, "report", ""),
                new DialogButton(L.T("Copy diagnostic", "Copier le diagnostic"), ButtonKind.Normal, "diag", ""),
            }, 0, null, null, null, false));
        if (r.Result == "report") App.OpenUrl(App.FeedbackUrl);
        else if (r.Result == "diag") CopyDiagnostic(near);
    }

    /// <summary>Copie le rapport de diagnostic dans le presse-papiers et le confirme.</summary>
    public static void CopyDiagnostic(Point near)
    {
        try
        {
            Clipboard.SetText(Diagnostics.Build(Settings.Load()));
            var r = Run(new DarkDialog(near, Theme.GCheck, Theme.Accent, L.T("Copied", "Copié"),
                L.T("The diagnostic info is in the clipboard. Paste it (Ctrl + V) in your bug report on GitHub.\n\nIt contains your screens, sound outputs, settings and the end of the log, but no phone key, email or donor code. Have a quick look before posting.",
                    "Les infos de diagnostic sont dans le presse-papiers. Collez-les (Ctrl + V) dans votre rapport de bug sur GitHub.\n\nElles contiennent vos écrans, sorties son, réglages et la fin du journal, mais aucune clé de téléphone, aucun e-mail ni code donateur. Relisez-les avant de publier."),
                new[] { new DialogButton(L.T("Report the bug", "Signaler le bug"), ButtonKind.Accent, "report", ""), new DialogButton("OK", ButtonKind.Normal, "ok") },
                0, null, null, null, false));
            if (r.Result == "report") App.OpenUrl(App.FeedbackUrl);
        }
        catch (Exception ex) { Settings.LogError("copie du diagnostic", ex); }
    }

    public static void Error(Point near, string message)
    {
        Settings.LogLine("Message d'erreur affiche : " + message);
        Run(new DarkDialog(near, "", Theme.Danger, L.T("Oops", "Oups"), message,
            new[] { new DialogButton("OK", ButtonKind.Normal, "ok") }, 0, null, null, null, false));
    }

    /// <summary>Erreur inattendue (attrapee par le filet global) : renvoie "report", "diag" ou "ok".</summary>
    public static string Crash(Point near, string message)
    {
        var r = Run(new DarkDialog(near, "", Theme.Danger, L.T("Something went wrong", "Un problème est survenu"),
            L.T($"LazyScreen hit an unexpected error, but it keeps running.\n\n{message}\n\nThe details were saved in log.txt. Reporting it helps fix it for everyone.",
                $"LazyScreen a rencontré une erreur inattendue, mais continue de fonctionner.\n\n{message}\n\nLes détails sont enregistrés dans log.txt. Le signaler aide à le corriger pour tout le monde."),
            new[]
            {
                new DialogButton(L.T("Report the bug", "Signaler le bug"), ButtonKind.Accent, "report", ""),
                new DialogButton(L.T("Copy diagnostic", "Copier le diagnostic"), ButtonKind.Normal, "diag", ""),
                new DialogButton("OK", ButtonKind.Normal, "ok"),
            }, 0, null, null, null, false));
        return r.Result;
    }

    /// <summary>Fenetre "A propos" : renvoie "github", "donate" ou "ok".</summary>
    public static string About(Point near, string version)
    {
        var buttons = new List<DialogButton> { new(L.T("GitHub page", "Page GitHub"), ButtonKind.Accent, "github", "") };
        if (!Settings.Load().IsSupporter) buttons.Add(new(L.T("Donate", "Faire un don"), ButtonKind.Normal, "donate", ""));
        buttons.Add(new("OK", ButtonKind.Normal, "ok"));
        var r = Run(new DarkDialog(near, Theme.GApp, Theme.Accent, $"LazyScreen {version}",
            L.T("Switch your main display, turn screens on and off, and move windows between monitors, in one click.\n\nFree for Windows 10 / 11 · © Andy Anthoine\nNews, help and updates on the GitHub page.",
                "Changez d'écran principal, coupez ou rallumez vos écrans et déplacez vos fenêtres, en un clic.\n\nGratuit pour Windows 10 / 11 · © Andy Anthoine\nNouveautés, aide et mises à jour sur la page GitHub."),
            buttons.ToArray(), 0, null, null, null, false));
        return r.Result;
    }

    /// <summary>Explique le don et le retrait du bandeau. Renvoie "paypal", "code" ou "close".</summary>
    public static string DonateInfo(Point near) => Run(CreateDonateInfo(near)).Result;

    internal static DarkDialog CreateDonateInfo(Point near)
    {
        return new DarkDialog(near, "", Color.FromArgb(255, 110, 140),
            L.T("Support LazyScreen", "Soutenir LazyScreen"),
            L.T("LazyScreen is free. If it helps you, a small donation of any amount keeps it going, and removes the donation banner for good:\n\n" +
                "1.  Donate with PayPal (any amount).\n" +
                "2.  You'll receive a personal code by email, at the address of your PayPal account.\n" +
                "3.  Open ⚙ Settings → \"Remove the donation banner…\" and enter that email and the code.\n\n" +
                "Thank you! ♥",
                "LazyScreen est gratuit. S'il vous rend service, un petit don, quel que soit le montant, l'aide à continuer, et retire le bandeau de don pour de bon :\n\n" +
                "1.  Faites un don via PayPal (le montant que vous voulez).\n" +
                "2.  Vous recevez un code personnel par e-mail, à l'adresse de votre compte PayPal.\n" +
                "3.  Ouvrez ⚙ Réglages → « Retirer le bandeau de don… » et saisissez cet e-mail et le code.\n\n" +
                "Merci ! ♥"),
            new[]
            {
                new DialogButton(L.T("Donate", "Faire un don"), ButtonKind.Accent, "paypal", ""),
                new DialogButton(L.T("I have a code", "J'ai un code"), ButtonKind.Normal, "code", ""),
                new DialogButton(L.T("Close", "Fermer"), ButtonKind.Normal, "close"),
            }, 0, null, null, null, false);
    }

    public static void Info(Point near, string glyph, Color glyphColor, string title, string message)
    {
        Run(new DarkDialog(near, glyph, glyphColor, title, message,
            new[] { new DialogButton("OK", ButtonKind.Accent, "ok") }, 0, null, null, null, false));
    }

    public static bool Ask(Point near, string title, string message, string yes, string no = null)
    {
        var r = Run(new DarkDialog(near, null, Theme.Accent, title, message,
            new[] { new DialogButton(yes, ButtonKind.Accent, "yes"), new DialogButton(no ?? L.T("Cancel", "Annuler"), ButtonKind.Normal, "no") },
            0, null, null, null, false));
        return r.Result == "yes";
    }

    public static DialogResultData AskText(Point near, string title, string message, string def, string checkText, bool checkDefault,
                                           string check2Text = null, bool check2Default = false)
    {
        return Run(new DarkDialog(near, null, Theme.Accent, title, message,
            new[] { new DialogButton(L.T("Save", "Enregistrer"), ButtonKind.Accent, "ok", Theme.GCheck), new DialogButton(L.T("Cancel", "Annuler"), ButtonKind.Normal, "cancel") },
            0, null, def, checkText, checkDefault, check2Text, check2Default));
    }
}
