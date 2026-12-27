using Stokora.Core;
using Stokora.Core.Contracts;
using static Stokora.Desktop.Design.UiCopy;

namespace Stokora.Desktop.Design;

// The query owns filtering and ordering. Only the latest request can update the visible page.
internal sealed class PageNavigator
{
    private readonly TableLayoutPanel host = Theme.Layout(1, 2);
    private readonly TableLayoutPanel bar = Theme.Layout(7, 1);
    private readonly Label position = Theme.Label("", 9, true, Theme.Muted);
    private readonly StoreCommand first, previous, next, last;
    private int current = 1, pages = 1, version;
    internal int Current => current;
    internal Control View => host;
    internal Func<int, Task> Navigate { private get; set; } = _ => Task.CompletedTask;

    internal PageNavigator(string key, Control content)
    {
        Theme.Rows(host, -100, 0);
        host.Controls.Add(content, 0, 0);
        host.Controls.Add(bar, 0, 1);
        Theme.Columns(bar, -50, 36, 78, 138, 78, 36, -50);
        bar.Visible = false;
        position.Name = key + "Page";
        position.AutoSize = false;
        position.Dock = DockStyle.Fill;
        position.TextAlign = ContentAlignment.MiddleCenter;
        bar.Controls.Add(position, 3, 0);
        first = Add("First", 1, "1", Pick("أول صفحة", "İlk sayfa", "First page"), () => 1);
        previous = Add("Previous", 2, Pick("السابق", "Önceki", "Previous"), null, () => current - 1);
        next = Add("Next", 4, Pick("التالي", "Sonraki", "Next"), null, () => current + 1);
        last = Add("Last", 5, "", Pick("آخر صفحة", "Son sayfa", "Last page"), () => pages);

        StoreCommand Add(string id, int col, string title, string? label, Func<int> target)
        {
            var button = new StoreCommand(title, 72)
            {
                Name = key + id, AccessibleName = label ?? title, Dock = DockStyle.Fill,
                Margin = new Padding(2, 5, 2, 1)
            };
            button.Click += async (_, _) => await Navigate(target());
            bar.Controls.Add(button, col, 0);
            return button;
        }
    }

    internal async Task<PagedResult<T>?> ReadAsync<T>(int page, Func<int, Task<PagedResult<T>>> query, bool typing = false)
    {
        int request = ++version;
        bool Stale() => host.IsDisposed || request != version;
        if (Stale()) return null;
        bar.Enabled = false;
        try
        {
            if (typing) await Task.Delay(220);
            if (Stale()) return null;
            while (true)
            {
                var result = await query(page);
                if (Stale()) return null;
                int end = Math.Max(1, (result.TotalCount - 1) / result.PageSize + 1);
                if (page > end) { page = end; continue; } // Last row was removed.
                current = page;
                pages = end;
                first.Enabled = previous.Enabled = current > 1;
                last.Enabled = next.Enabled = current < pages;
                last.Text = pages.ToString();
                position.Text = Pick($"صفحة {page} من {pages}", $"Sayfa {page} / {pages}", $"Page {page} of {pages}");
                host.RowStyles[1].Height = pages > 1 ? 40f * host.DeviceDpi / 96 : 0;
                bar.Visible = pages > 1;
                return result;
            }
        }
        catch (Exception) when (Stale()) { return null; }
        catch (Exception ex)
        {
            Diagnostics.Write("page-query", ex);
            DevExpress.XtraEditors.XtraMessageBox.Show(host.FindForm(), Words.Get("İşlem tamamlanamadı. Yenileyip tekrar deneyin."),
                "Stokora", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
        finally { if (!Stale()) bar.Enabled = true; }
    }

    // Selector lists and printed reports need the complete set, independent of the visible page.
    internal static async Task<List<T>> AllAsync<T>(Func<int, Task<PagedResult<T>>> query)
    {
        List<T> items = [];
        for (int page = 1; ; page++)
        {
            var result = await query(page);
            items.AddRange(result.Items);
            if (items.Count >= result.TotalCount || result.Items.Count == 0) return items;
        }
    }
}
