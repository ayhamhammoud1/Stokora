using Stokora.Core;
namespace Stokora.Desktop;

partial class MainForm
{
    private TableLayoutPanel shell = null!;
    private TableLayoutPanel workspace = null!;
    private Panel sidebar = null!;
    private Panel toolbar = null!;
    private Panel content = null!;
    private Label status = null!;

    private void InitializeComponent()
    {
        SuspendLayout();
        shell = Theme.Layout(2, 1);
        Theme.Columns(shell, 226, -100);
        workspace = Theme.Layout(1, 3);
        Theme.Rows(workspace, 59, -100, 30);
        sidebar = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Night };
        toolbar = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 1), BackColor = Theme.Surface };
        content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Canvas };
        status = Theme.Label("", 8.5f, color: Theme.Muted);
        status.Dock = DockStyle.Fill;
        status.AutoSize = false;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Padding = new Padding(28, 0, 0, 0);
        workspace.Controls.Add(toolbar, 0, 0);
        workspace.Controls.Add(content, 0, 1);
        workspace.Controls.Add(status, 0, 2);
        shell.Controls.Add(sidebar, 0, 0);
        shell.Controls.Add(workspace, 1, 0);
        Controls.Add(shell);
        BackColor = Theme.Canvas;
        Font = Theme.Font();
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1390, 900);
        MinimumSize = new Size(1010, 690);
        Text = Words.Get("Stokora | Envanter Yönetimi");
        KeyPreview = true;
        ResumeLayout(performLayout: true);
    }
}
