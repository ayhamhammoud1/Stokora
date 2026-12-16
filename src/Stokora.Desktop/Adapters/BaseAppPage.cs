using Stokora.Core.Contracts;
using Stokora.Desktop.Design;

namespace Stokora.Desktop.Adapters;

/// <summary>
/// Shared base lifecycle for modular v2 screens with double-buffered rendering,
/// theme synchronization, and permission-aware session updates.
/// </summary>
internal abstract class BaseAppPage : UserControl
{
    protected BaseAppPage()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        DoubleBuffered = true;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = ThemeTokens.Canvas;
    }

    public virtual void ApplyTheme()
    {
        BackColor = ThemeTokens.Canvas;
        Invalidate(true);
    }

    public virtual void OnSessionChanged(UserSessionDto session) => ApplyTheme();
}
