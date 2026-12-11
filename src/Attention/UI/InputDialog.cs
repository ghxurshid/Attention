namespace Attention.UI;

/// <summary>Telefon, tasdiqlash kodi va 2FA parol kiritish uchun qorong'i dialog.</summary>
internal sealed class InputDialog : Form
{
    private readonly InputField _field;

    public string Value => _field.Text.Trim();

    public InputDialog(string glyph, string title, string message, bool secret, string placeholder)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Attention";
        Icon = AppIcons.App;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(460, 268);
        BackColor = Theme.Bg;
        TopMost = true;
        KeyPreview = true;

        var icon = new IconBadge(glyph).At(28, 26, 48, 48);
        var titleLbl = Ui.Label(title, 14f, Theme.Text, FontStyle.Bold).At(92, 26);
        var msgLbl = Ui.Label(message, 9.5f, Theme.Muted, maxWidth: 340).At(93, 58);

        _field = new InputField().At(28, 128, 404, 44);
        _field.Box.UseSystemPasswordChar = secret;
        _field.Box.PlaceholderText = placeholder;

        var ok = new FancyButton { Text = "Tasdiqlash", Glyph = "" }.At(282, 198, 150, 42);
        var cancel = new FancyButton { Text = "Bekor qilish", Style = FancyStyle.Secondary }.At(122, 198, 150, 42);
        ok.Click += (_, _) => Accept();
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange([icon, titleLbl, msgLbl, _field, ok, cancel]);
        ResumeLayout(false);
        PerformLayout();
    }

    private void Accept()
    {
        if (Value.Length == 0) { _field.Box.Focus(); return; }
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Accept(); }
        else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        base.OnKeyDown(e);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkChrome(this); }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
        _field.Box.Focus();
    }

    /// <summary>Telegram'dan so'ralgan ma'lumot turi uchun tayyor dialog.</summary>
    public static string? Ask(IWin32Window? owner, string what)
    {
        var (glyph, title, message, secret, placeholder) = what switch
        {
            "phone_number" => ("", "Telefon raqam", "Telegram akkauntingizga bog'langan raqamni xalqaro formatda kiriting.", false, "+998 90 123 45 67"),
            "verification_code" => ("", "Tasdiqlash kodi", "Telegram ilovangizga (yoki SMS orqali) yuborilgan kodni kiriting.", false, "12345"),
            "password" => ("", "Ikki bosqichli parol", "Akkauntingizda 2FA yoqilgan. Bulutli parolingizni kiriting.", true, "Parol"),
            "email" => ("", "Email", "Telegram tasdiqlash uchun email so'ramoqda.", false, "you@example.com"),
            "email_verification_code" => ("", "Email kodi", "Emailingizga yuborilgan kodni kiriting.", false, "Kod"),
            "first_name" => ("", "Ism", "Yangi akkaunt uchun ismingizni kiriting.", false, "Ism"),
            "last_name" => ("", "Familiya", "Familiyangiz (ixtiyoriy).", false, "Familiya"),
            _ => ("", what, $"Telegram \"{what}\" ma'lumotini so'ramoqda.", false, ""),
        };
        using var dlg = new InputDialog(glyph, title, message, secret, placeholder);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg.Value : null;
    }

    private sealed class IconBadge(string glyph) : PaintedControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Theme.HighQuality(e.Graphics);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            using var path = Theme.Round(r, 14);
            using var br = new System.Drawing.Drawing2D.LinearGradientBrush(r, Theme.Accent, Theme.Accent2, 45f);
            e.Graphics.FillPath(br, path);
            TextRenderer.DrawText(e.Graphics, glyph, Theme.Icon(16f), ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
