using System;
using System.Drawing;
using System.Windows.Forms;
using DataverseProcessMapper.Models;

namespace DataverseProcessMapper.UI
{
    /// <summary>
    /// Right-hand panel showing the selected node's details (inputs,
    /// expressions, run-after). Long values word-wrap onto multiple lines and
    /// the pane widens itself (within limits) to fit the content.
    /// </summary>
    public class NodeDetailsPane : Panel
    {
        private const int MinWidth = 260;
        private const int MaxWidthCap = 520;

        private readonly Label _title;
        private readonly Label _subtitle;
        private readonly DataGridView _grid;
        private readonly Label _hint;
        private readonly Button _fxbButton;
        private readonly ToolStripMenuItem _copyMenuItem;
        private readonly ToolStripMenuItem _fxbMenuItem;
        private readonly Font _monoFont = new Font("Consolas", 8.25f);
        private readonly Font _titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private string _fetchXml; // first complete fetchXml on the selected node

        /// <summary>Raised when the user asks to open a fetchXml in FetchXML Builder.</summary>
        public event Action<string> FetchXmlRequested;

        /// <summary>The clipboard and message boxes; tests replace them.</summary>
        public DesktopServices Services { get; set; } = DesktopServices.Default;

        public NodeDetailsPane()
        {
            BackColor = Color.White;
            Padding = new Padding(8, 8, 8, 8);

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                RowHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                BackgroundColor = Color.White,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(233, 235, 238),
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText,
                ScrollBars = ScrollBars.Vertical,
                EnableHeadersVisualStyles = true
            };

            var colProp = new DataGridViewTextBoxColumn
            {
                HeaderText = "Property",
                Width = 92,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colProp.DefaultCellStyle.ForeColor = Color.DimGray;
            colProp.DefaultCellStyle.WrapMode = DataGridViewTriState.True;

            var colValue = new DataGridViewTextBoxColumn
            {
                HeaderText = "Value",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colValue.DefaultCellStyle.WrapMode = DataGridViewTriState.True;

            _grid.Columns.Add(colProp);
            _grid.Columns.Add(colValue);

            // Right-click: copy the value, or send a fetchXml to FetchXML Builder.
            _copyMenuItem = new ToolStripMenuItem("Copy value", null, (s, e) =>
            {
                var value = CurrentValue();
                if (string.IsNullOrEmpty(value)) return;
                var desktop = Services ?? DesktopServices.Default;
                try
                {
                    desktop.SetClipboardText(value);
                }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    desktop.ShowMessage(this, "Could not copy to the clipboard: another program is using it. Try again.",
                        "Copy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
            _fxbMenuItem = new ToolStripMenuItem("Open in FetchXML Builder", null, (s, e) =>
            {
                var value = CurrentValue();
                if (IsCompleteFetchXml(value)) FetchXmlRequested?.Invoke(value);
            });
            _menu.Items.Add(_copyMenuItem);
            _menu.Items.Add(_fxbMenuItem);
            _menu.Opening += (s, e) =>
            {
                _copyMenuItem.Enabled = !string.IsNullOrEmpty(CurrentValue());
                _fxbMenuItem.Enabled = IsCompleteFetchXml(CurrentValue());
            };
            _grid.ContextMenuStrip = _menu;
            _grid.CellMouseDown += (s, e) =>
            {
                // Right-click selects the row under the cursor before the menu opens.
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
                    _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[Math.Max(0, e.ColumnIndex)];
            };

            _hint = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Select a step in the diagram\nto see its details.",
                ForeColor = Color.Gray,
                TextAlign = ContentAlignment.MiddleCenter
            };

            _subtitle = new Label
            {
                Dock = DockStyle.Top,
                ForeColor = Color.Gray,
                AutoEllipsis = true,
                Height = 18
            };

            _title = new Label
            {
                Dock = DockStyle.Top,
                Font = _titleFont,
                AutoEllipsis = true,
                Height = 22
            };

            _fxbButton = new Button
            {
                Dock = DockStyle.Bottom,
                Height = 30,
                Text = "Open fetchXml in FetchXML Builder",
                Visible = false
            };
            _fxbButton.Click += (s, e) =>
            {
                if (_fetchXml != null) FetchXmlRequested?.Invoke(_fetchXml);
            };

            Controls.Add(_grid);
            Controls.Add(_hint);
            Controls.Add(_fxbButton);
            Controls.Add(_subtitle);
            Controls.Add(_title);

            SetNode(null);
        }

        public void SetNode(ProcessNode node)
        {
            if (node == null)
            {
                _title.Text = "Details";
                _subtitle.Text = "";
                _grid.Rows.Clear();
                _grid.Visible = false;
                _hint.Visible = true;
                _fetchXml = null;
                _fxbButton.Visible = false;
                return;
            }

            _title.Text = node.Label?.Replace("\n", " ") ?? "";
            _subtitle.Text = string.IsNullOrEmpty(node.Subtitle) ? node.Kind.ToString() : node.Subtitle;

            _grid.SuspendLayout();
            _grid.Rows.Clear();
            if (node.Details != null)
            {
                foreach (var kv in node.Details)
                {
                    // A grid row can't lay out a 50 KB schema, so the cell shows
                    // the start of a long value; the row keeps the whole of it
                    // for Copy value and FetchXML Builder.
                    int row = _grid.Rows.Add(kv.Key, Parsing.DetailText.ForDisplay(kv.Value) ?? "");
                    _grid.Rows[row].Tag = kv.Value;
                    // Pretty-printed XML (multi-line) reads better in monospace.
                    if (kv.Value != null && kv.Value.IndexOf('\n') >= 0)
                        _grid.Rows[row].Cells[1].Style.Font = _monoFont;
                }
            }
            if (_grid.Rows.Count == 0)
            {
                _grid.Rows.Add("No details", "This step has no recorded inputs.");
            }
            _grid.ResumeLayout();
            _grid.ClearSelection();

            _hint.Visible = false;
            _grid.Visible = true;

            // Surface a one-click FXB hand-off when the step queries with fetchXml.
            _fetchXml = null;
            if (node.Details != null)
            {
                foreach (var kv in node.Details)
                {
                    if (IsCompleteFetchXml(kv.Value)) { _fetchXml = kv.Value; break; }
                }
            }
            _fxbButton.Visible = _fetchXml != null;

            AutoFitWidth(node);
        }

        /// <summary>The whole value of the selected row, not the shortened text the cell shows.</summary>
        private string CurrentValue()
            => _grid.CurrentRow?.Tag as string ?? _grid.CurrentRow?.Cells[1].Value as string;

        /// <summary>True for a fetchXml value that wasn't truncated (safe to reuse).</summary>
        private static bool IsCompleteFetchXml(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            if (Parsing.DetailText.IsCut(value)) return false; // truncated — would be invalid XML
            return value.TrimStart().StartsWith("<fetch", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Sizes the property column to the longest key and widens the pane to
        /// fit the longest value line (so most values need no wrapping), bounded
        /// by MinWidth and roughly half the parent's width.
        /// </summary>
        private void AutoFitWidth(ProcessNode node)
        {
            if (node?.Details == null || Parent == null) return;

            int longestKey = 0;
            int longestValue = 0;
            foreach (var kv in node.Details)
            {
                if (!string.IsNullOrEmpty(kv.Key))
                {
                    int kw = TextRenderer.MeasureText(kv.Key, _grid.Font).Width;
                    if (kw > longestKey) longestKey = kw;
                }
                var shown = Parsing.DetailText.ForDisplay(kv.Value);
                if (!string.IsNullOrEmpty(shown))
                {
                    // Multi-line values (pretty-printed XML): the widest LINE is
                    // what matters, not the whole string laid out end to end.
                    bool multiline = shown.IndexOf('\n') >= 0;
                    var font = multiline ? _monoFont : _grid.Font;
                    foreach (var line in shown.Split('\n'))
                    {
                        int vw = TextRenderer.MeasureText(line.TrimEnd('\r'), font).Width;
                        if (vw > longestValue) longestValue = vw;
                    }
                }
            }

            // Property column: fit the longest key, capped at 210px (wraps beyond).
            int propWidth = Math.Max(70, Math.Min(longestKey + 14, 210));
            _grid.Columns[0].Width = propWidth;

            int chrome = Padding.Horizontal + propWidth +
                         SystemInformation.VerticalScrollBarWidth + 16;
            int desired = longestValue + chrome;

            int maxAllowed = Math.Min(MaxWidthCap, Parent.ClientSize.Width / 2);
            Width = Math.Max(MinWidth, Math.Min(desired, maxAllowed));
        }

        protected override void Dispose(bool disposing)
        {
            // Children first — they still reference the fonts while disposing.
            base.Dispose(disposing);
            if (disposing)
            {
                _menu.Dispose();
                _monoFont.Dispose();
                _titleFont.Dispose();
            }
        }
    }
}
