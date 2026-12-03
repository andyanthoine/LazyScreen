namespace LazyScreen;

/// <summary>Fenetre "Retirer le bouton de don" : nom/e-mail du don + code recu de l'auteur.</summary>
public class SupporterForm : DarkForm
{
    readonly Settings settings;
    readonly TextBox nameBox, codeBox;
    readonly TextLabel error;
    public bool Unlocked { get; private set; }

    public SupporterForm(Settings settings, Point near)
    {
        this.settings = settings;
        S = Theme.ScaleAt(near);
        Text = "LazyScreen";
        int W = P(460), pad = P(24), inner = W - 2 * pad;
        int y = pad;

        AddLabel("", Theme.IconFont(26 * S), Color.FromArgb(255, 110, 140), pad, y + P(2));
        AddLabel(L.T("Remove the donation button", "Retirer le bouton de don"), Theme.SemiBold(20 * S), Theme.Text, pad + P(42), y);
        y += P(44);

        string msg = L.T(
            "Thank you for supporting LazyScreen! Enter the name or email you used for your PayPal donation, and the code you received.",
            "Merci d'avoir soutenu LazyScreen ! Saisissez le nom ou l'e-mail utilisé pour votre don PayPal, et le code que vous avez reçu.");
        var mf = Theme.UiFont(14 * S);
        var sz = TextRenderer.MeasureText(msg, mf, new Size(inner, 0), TextFormatFlags.WordBreak);
        AddLabel(msg, mf, Theme.TextDim, pad, y, inner, sz.Height + P(4));
        y += sz.Height + P(16);

        AddLabel(L.T("NAME OR EMAIL USED FOR THE DONATION", "NOM OU E-MAIL UTILISÉ POUR LE DON"), Theme.SemiBold(11.5f * S), Theme.TextDim, pad, y);
        y += P(22);
        nameBox = Input(pad, ref y, inner, settings.SupporterName ?? "");
        y += P(8);

        AddLabel(L.T("CODE", "CODE"), Theme.SemiBold(11.5f * S), Theme.TextDim, pad, y);
        y += P(22);
        codeBox = Input(pad, ref y, inner, "");
        codeBox.CharacterCasing = CharacterCasing.Upper;
        codeBox.Font = new Font("Consolas", 16 * S, FontStyle.Regular, GraphicsUnit.Pixel);

        error = AddLabel("", Theme.UiFont(13 * S), Theme.Danger, pad, y + P(4), inner, P(22));
        y += P(32);

        int gap = P(10), bw = (inner - gap) / 2;
        var ok = new DarkButton
        {
            S = S, Text = L.T("Unlock", "Débloquer"), Glyph = Theme.GCheck, Kind = ButtonKind.Accent, Centered = true, TextSize = 15,
            Location = new Point(pad, y), Size = new Size(bw, P(50)),
        };
        ok.Click += (_, _) => TryUnlock();
        var cancel = new DarkButton
        {
            S = S, Text = L.T("Cancel", "Annuler"), Centered = true, TextSize = 15,
            Location = new Point(pad + bw + gap, y), Size = new Size(bw, P(50)),
        };
        cancel.Click += (_, _) => Close();
        Controls.Add(ok);
        Controls.Add(cancel);
        y += P(50) + pad;

        ClientSize = new Size(W, y);
        PlaceNear(near, center: true);
    }

    TextBox Input(int x, ref int y, int w, string value)
    {
        var box = new CardPanel { S = S, Fill = Theme.Surface, BorderColor = Theme.Border, Location = new Point(x, y), Size = new Size(w, P(42)) };
        var tb = new TextBox
        {
            BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.Text,
            Font = Theme.UiFont(15 * S), Text = value,
            Location = new Point(P(12), P(11)), Width = w - P(24),
        };
        tb.GotFocus += (_, _) => { box.BorderColor = Theme.Accent; box.Invalidate(); };
        tb.LostFocus += (_, _) => { box.BorderColor = Theme.Border; box.Invalidate(); };
        tb.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; TryUnlock(); } };
        box.Controls.Add(tb);
        Controls.Add(box);
        y += box.Height;
        return tb;
    }

    void TryUnlock()
    {
        if (!Supporter.IsValid(nameBox.Text, codeBox.Text))
        {
            error.Text = L.T("This code does not match this name / email.", "Ce code ne correspond pas à ce nom / e-mail.");
            return;
        }
        settings.SupporterName = nameBox.Text.Trim();
        settings.SupporterCode = codeBox.Text.Trim();
        settings.Save();
        Unlocked = true;
        Close();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Native.ForceForeground(Handle);
        (string.IsNullOrEmpty(nameBox.Text) ? nameBox : codeBox).Focus();
    }
}
