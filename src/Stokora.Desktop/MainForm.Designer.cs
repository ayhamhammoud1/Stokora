using Stokora.Desktop.Design;

namespace Stokora.Desktop;

partial class MainForm
{
    private TableLayoutPanel _shellRoot = null!;
    private TableLayoutPanel workspace = null!;
    private Panel sidebar = null!;
    private Panel toolbar = null!;
    private Panel content = null!;
    private Label status = null!;

    private void InitializeComponent()
    {
        SuspendLayout();
        DoubleBuffered = true;
        _shellRoot = Theme.Layout(2, 1);
        Theme.Columns(_shellRoot, ThemeTokens.SidebarExpandedWidth, -100);
        workspace = Theme.Layout(1, 3);
        Theme.Rows(workspace, 58, -100, 30);
        sidebar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = ThemeTokens.SidebarBg };
        toolbar = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 1), BackColor = ThemeTokens.Surface };
        content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = ThemeTokens.Canvas };
        status = Theme.Label("", 8.5f, color: ThemeTokens.TextMuted);
        status.Dock = DockStyle.Fill;
        status.AutoSize = false;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Padding = new Padding(24, 0, 24, 0);
        workspace.Controls.Add(toolbar, 0, 0);
        workspace.Controls.Add(content, 0, 1);
        workspace.Controls.Add(status, 0, 2);
        _shellRoot.Controls.Add(sidebar, 0, 0);
        _shellRoot.Controls.Add(workspace, 1, 0);
        // ThemeWave requires MainForm to contain a single root control (_shellRoot).
        Controls.Add(_shellRoot);
        BackColor = ThemeTokens.Canvas;
        Font = Theme.Font();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1390, 900);
        MinimumSize = new Size(1020, 690);
        Text = Stokora.Core.Words.Get("Stokora | Envanter Yönetimi");
        KeyPreview = true;
        ResumeLayout(performLayout: true);
    }
}
