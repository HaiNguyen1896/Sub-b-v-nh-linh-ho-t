using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BuVenhMoRong.Core;

namespace BuVenhMoRong.UI
{
    /// <summary>
    /// Sửa thông số subassembly: ô nhập theo nhóm bên trái, hình mặt cắt assembly + hình nêm bù vênh bên phải,
    /// vẽ lại ngay khi gõ. Lưu thì người gọi ghi Result vào Properties của subassembly.
    /// </summary>
    public sealed class ParamWindow : Window
    {
        private static readonly Brush BadBack = DiagramKit.Frozen(new SolidColorBrush(Color.FromRgb(0xFF, 0xE3, 0xE3)));

        private readonly Dictionary<string, TextBox> _boxes = new();
        private readonly Dictionary<string, CheckBox> _checks = new();
        private readonly SectionDiagram _section = new();
        private readonly WedgeDiagram _wedge = new();
        private readonly TextBlock _errors = new() { Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0x00, 0x20)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        private readonly Button _save = new() { Content = "Lưu", Padding = new Thickness(18, 4, 18, 4), Margin = new Thickness(0, 0, 6, 0), IsDefault = true };
        private readonly Button _saveRebuild = new() { Content = "Lưu và rebuild corridor", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly SectionSpec _base;

        public SectionSpec Result { get; private set; }
        public bool RebuildRequested { get; private set; }

        /// <param name="target">Mô tả đối tượng đang sửa, hiện ở đầu cửa sổ.</param>
        public ParamWindow(SectionSpec initial, string target)
        {
            _base = initial.Clone();
            Title = "Thông số bù vênh - cạp mở rộng";
            Width = 1320; Height = 860; MinWidth = 900; MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false; UseLayoutRounding = true;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 12.5;

            var root = new DockPanel { Margin = new Thickness(12) };
            Content = root;

            var head = new TextBlock { Text = target, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Foreground = Brushes.DimGray };
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

            // Nút
            var buttons = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            var reset = new Button { Content = "Về mặc định", Padding = new Thickness(12, 4, 12, 4) };
            reset.Click += (_, _) => Fill(new SectionSpec { Bim = BimMode });   // giữ tab đang mở
            DockPanel.SetDock(reset, Dock.Left); buttons.Children.Add(reset);
            var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = "Hủy", Padding = new Thickness(18, 4, 18, 4), IsCancel = true };
            _saveRebuild.Click += (_, _) => TrySave(true);
            _save.Click += (_, _) => TrySave(false);
            right.Children.Add(_saveRebuild); right.Children.Add(_save); right.Children.Add(cancel);
            buttons.Children.Add(right);
            DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
            DockPanel.SetDock(_errors, Dock.Bottom); root.Children.Add(_errors);

            // Ô nhập
            var form = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
            foreach (var (title, names) in ParamCatalog.Groups)
            {
                var grid = new Grid { Margin = new Thickness(4) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(78) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                foreach (var p in names.Select(ParamCatalog.Find).Where(p => p != null))
                {
                    int row = grid.RowDefinitions.Count;
                    grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var label = new TextBlock { Text = p.Display, ToolTip = p.Description + "\n(" + p.Name + ")", VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 6, 3) };
                    Grid.SetRow(label, row); grid.Children.Add(label);
                    bool oldW = p.Name == "DefaultOldWidth";
                    if (oldW) _oldWidthRow.Add(label);
                    if (p.Kind == ParamKind.YesNo)
                    {
                        var cb = new CheckBox { VerticalAlignment = VerticalAlignment.Center, ToolTip = p.Description };
                        cb.Checked += (_, _) => Refresh(); cb.Unchecked += (_, _) => Refresh();
                        Grid.SetRow(cb, row); Grid.SetColumn(cb, 1); grid.Children.Add(cb);
                        _checks[p.Name] = cb;
                        continue;
                    }
                    var tb = new TextBox { Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(3, 1, 3, 1), TextAlignment = TextAlignment.Right, ToolTip = p.Description };
                    tb.TextChanged += (_, _) => Refresh();
                    Grid.SetRow(tb, row); Grid.SetColumn(tb, 1); grid.Children.Add(tb);
                    var unit = new TextBlock
                    {
                        Text = p.Kind switch { ParamKind.Grade => "dốc", ParamKind.SlopeRatio => "1:n", _ => "m" },
                        ToolTip = p.Kind == ParamKind.Grade ? "Ghi dạng thập phân: -0.02 = -2%" : null,
                        Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0)
                    };
                    Grid.SetRow(unit, row); Grid.SetColumn(unit, 2); grid.Children.Add(unit);
                    if (oldW) { _oldWidthRow.Add(tb); _oldWidthRow.Add(unit); }
                    _boxes[p.Name] = tb;
                }
                form.Children.Add(new GroupBox { Header = title, Content = grid, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(2) });
                if (title == "Bù vênh") { AddLevelEditors(form); AddBimEditor(form); }
            }
            var scroll = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var leftCol = new DockPanel { Width = 480 };
            BuildModeTabs();
            var modeBox = new StackPanel();
            modeBox.Children.Add(_mode); modeBox.Children.Add(_modeHint);
            DockPanel.SetDock(modeBox, Dock.Top); leftCol.Children.Add(modeBox); leftCol.Children.Add(scroll);
            DockPanel.SetDock(leftCol, Dock.Left); root.Children.Add(leftCol);

            // Hình
            var pics = new Grid();
            pics.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.35, GridUnitType.Star) });
            pics.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var b1 = Framed("Mặt cắt assembly", _section);
            var b2 = Framed("Nêm bù vênh theo cấp", _wedge);
            b2.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(b2, 1);
            pics.Children.Add(b1); pics.Children.Add(b2);
            root.Children.Add(pics);

            Fill(initial);
        }

        // ---- Chạy BIM: ranh cấp ----
        private readonly TabControl _mode = new() { BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 0, 8, 6), Padding = new Thickness(0) };
        private readonly TextBlock _modeHint = new() { Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 4, 4, 2) };
        private readonly List<UIElement> _oldWidthRow = new();   // "bề rộng đường cũ": ẩn khi Chạy BIM
        private GroupBox _bimGroup;
        private readonly TextBox[] _ranhX = new TextBox[BimLayout.Slots];
        private readonly ComboBox[] _kindBoxes = new ComboBox[BimLayout.Slots + 1];   // ô cuối: mép mặt đường
        private readonly int[] _kinds = new int[BimLayout.Slots + 1];
        private string _kindSig;

        private bool BimMode => _mode.SelectedIndex == 1;

        private void BuildModeTabs()
        {
            _mode.Items.Add(new TabItem { Header = "  Chạy mới  " });
            _mode.Items.Add(new TabItem { Header = "  Chạy BIM  " });
            _mode.SelectedIndex = 0;
            _mode.SelectionChanged += (_, e) => { if (ReferenceEquals(e.OriginalSource, _mode)) ApplyMode(); };
        }

        private void ApplyMode()
        {
            bool bim = BimMode;
            foreach (var e in _oldWidthRow) e.Visibility = bim ? Visibility.Collapsed : Visibility.Visible;
            if (_bimGroup != null) _bimGroup.Visibility = bim ? Visibility.Visible : Visibility.Collapsed;
            _modeHint.Text = bim
                ? "Chạy BIM: cấp bù vênh theo ranh đã duyệt (target Ranh_01..Ranh_10), mặt đường dốc đều từ cao độ tim tới cao độ mép (target CaoDoMep)."
                : "Chạy mới: tự chọn cấp bù vênh theo ΔH tại từng điểm trên mặt cắt.";
            Refresh();
        }

        private void AddBimEditor(StackPanel form)
        {
            var p = new StackPanel { Margin = new Thickness(4) };
            p.Children.Add(new TextBlock
            {
                Text = "Mỗi ranh: bề rộng tính từ tim (dùng khi không gán target Ranh_01..Ranh_10 trong corridor; 0 = không dùng) " +
                       "và loại kết cấu của đoạn từ ranh trước tới ranh đó. Ranh tự xếp theo bề rộng, loại chọn tùy ý. " +
                       "Mép mặt đường: target NewRoadEdge (bề rộng, không có thì lấy 'Bề rộng nửa đường mới') và CaoDoMep " +
                       "(cao độ, không có thì lấy dốc ngang).",
                Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6)
            });
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i <= BimLayout.Slots; i++)
            {
                int k = i;
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                bool edge = i == BimLayout.Slots;
                var label = new TextBlock
                {
                    Text = edge ? "Tới mép mặt đường" : $"Ranh {i + 1}",
                    ToolTip = edge ? "Đoạn từ ranh cuối tới mép mặt đường" : $"Target {BimLayout.TargetName(i)}",
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 6, 2)
                };
                Grid.SetRow(label, i); grid.Children.Add(label);
                if (!edge)
                {
                    var tb = new TextBox { Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(3, 1, 3, 1), TextAlignment = TextAlignment.Right, ToolTip = "Bề rộng từ tim, 0 = không dùng" };
                    tb.TextChanged += (_, _) => Refresh();
                    Grid.SetRow(tb, i); Grid.SetColumn(tb, 1); grid.Children.Add(tb);
                    var unit = new TextBlock { Text = "m", Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 0, 0, 0) };
                    Grid.SetRow(unit, i); Grid.SetColumn(unit, 2); grid.Children.Add(unit);
                    _ranhX[i] = tb;
                }
                var cb = new ComboBox { Margin = new Thickness(edge ? 0 : 4, 2, 0, 2), ToolTip = "Loại kết cấu của đoạn" };
                cb.SelectionChanged += (_, _) =>
                {
                    if (_filling || cb.SelectedItem is not ComboBoxItem it) return;
                    _kinds[k] = (int)it.Tag;
                    Refresh();
                };
                Grid.SetRow(cb, i); Grid.SetColumn(cb, edge ? 1 : 3);
                if (edge) Grid.SetColumnSpan(cb, 3);
                grid.Children.Add(cb);
                _kindBoxes[i] = cb;
            }
            p.Children.Add(grid);
            _bimGroup = new GroupBox { Header = "Ranh cấp (Chạy BIM)", Content = p, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(2), Visibility = Visibility.Collapsed };
            form.Children.Add(_bimGroup);
        }

        /// <summary>Dựng lại danh sách loại đoạn khi tên / số cấp đổi; giữ loại đang chọn của từng ranh.</summary>
        private void UpdateKindBoxes(LevelingTable t, bool force = false)
        {
            string sig = string.Join("|", t.Tiers.Select((q, i) => BimLayout.KindName(i + 1, t)));
            if (!force && sig == _kindSig) return;
            _kindSig = sig;
            bool was = _filling;
            _filling = true;
            for (int i = 0; i < _kindBoxes.Length; i++)
            {
                var cb = _kindBoxes[i];
                if (cb == null) continue;
                cb.Items.Clear();
                var items = new List<(int Kind, string Text)> { (BimLayout.NewWork, "Làm mới (cạp mở rộng)") };
                items.AddRange(t.Tiers.Select((q, n) => (n + 1, $"{n + 1}. {BimLayout.KindName(n + 1, t)}")));
                if (_kinds[i] < 0) items.Insert(0, (_kinds[i], "(chưa chọn)"));
                else if (_kinds[i] > t.Tiers.Count) items.Add((_kinds[i], $"Cấp {_kinds[i]} (không có)"));
                foreach (var (kind, text) in items)
                {
                    var it = new ComboBoxItem { Content = text, Tag = kind };
                    cb.Items.Add(it);
                    if (kind == _kinds[i]) cb.SelectedItem = it;
                }
            }
            _filling = was;
        }

        /// <summary>Xóa / đổi thứ tự cấp: loại đoạn của các ranh đi theo cấp (không trỏ nhầm sang cấp khác).</summary>
        private void RemapKinds(Func<int, int> map)
        {
            for (int i = 0; i < _kinds.Length; i++)
                if (_kinds[i] != BimLayout.NewWork) _kinds[i] = map(_kinds[i]);
            _kindSig = null;
        }

        private void FillBim(SectionSpec s)
        {
            var l = s.Layout ?? BimLayout.Default();
            for (int i = 0; i < BimLayout.Slots; i++)
            {
                _ranhX[i].Text = l.X[i].ToString("0.###", CultureInfo.InvariantCulture);
                _kinds[i] = l.Kind[i];
            }
            _kinds[BimLayout.Slots] = l.KindEdge;
            _mode.SelectedIndex = s.Bim ? 1 : 0;
            UpdateKindBoxes(s.Levels ?? LevelingTable.Default(), true);
        }

        private void ReadBim(SectionSpec s, List<string> bad)
        {
            s.Bim = BimMode;
            s.Layout = new BimLayout();
            for (int i = 0; i < BimLayout.Slots; i++)
            {
                bool ok = Num.TryParse(_ranhX[i].Text, out double v);
                _ranhX[i].Background = ok ? Brushes.White : BadBack;
                if (ok) s.Layout.X[i] = v; else if (s.Bim) bad.Add($"Ranh {i + 1}");
                s.Layout.Kind[i] = _kinds[i];
            }
            s.Layout.KindEdge = _kinds[BimLayout.Slots];
        }

        // ---- Bảng cấp bù vênh ----
        private sealed class MatRow { public TextBox Code, Name; public string Linked; }   // Linked: mã các cấp đang dùng
        private sealed class TierRow { public TextBox Name, Layers, Bv; public TextBlock Info; }

        private readonly List<MatRow> _mats = new();
        private readonly List<TierRow> _tiers = new();
        private readonly StackPanel _matPanel = new(), _tierPanel = new();

        private void AddLevelEditors(StackPanel form)
        {
            var mp = new StackPanel { Margin = new Thickness(4) };
            mp.Children.Add(new TextBlock
            {
                Text = "Mã dùng trong shape code: <Mã>_TangCuong (lớp nguyên dày), <Mã>_BuVenh (lớp bù vênh).",
                Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4)
            });
            mp.Children.Add(_matPanel);
            var addMat = new Button { Content = "+ Vật liệu", Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            addMat.Click += (_, _) => { var t = ReadLevels(new List<string>()); t.Materials.Add(new LevelMaterial { Code = "VL" + (t.Materials.Count + 1), Name = "Vật liệu mới" }); SetLevels(t); };
            mp.Children.Add(addMat);
            form.Children.Add(new GroupBox { Header = "Vật liệu bù vênh", Content = mp, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(2) });

            var tp = new StackPanel { Margin = new Thickness(4) };
            tp.Children.Add(new TextBlock
            {
                Text = "Cấp xếp theo ΔH tăng dần. Lớp nguyên dày ghi dạng \"HHBR 0.10 + CPDD_L1 0.15\" (m), từ trên xuống; " +
                       "ngưỡng ΔH của cấp = tổng chiều dày các lớp đó. Cấp đầu không có lớp nguyên dày. Xóa một cấp = bỏ cấp đó, " +
                       "cấp trước sẽ bù vênh tới ngưỡng của cấp sau.",
                Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4)
            });
            tp.Children.Add(_tierPanel);
            var addTier = new Button { Content = "+ Cấp", Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            addTier.Click += (_, _) =>
            {
                var t = ReadLevels(new List<string>());
                var last = t.Tiers.LastOrDefault();
                var nt = new LevelTierDef { Name = $"Cấp {t.Tiers.Count + 1}", Bv = last?.Bv ?? t.Materials.FirstOrDefault()?.Code ?? "" };
                // gợi ý: thêm một lớp nguyên dày dưới các lớp của cấp cuối
                if (last != null) nt.Layers.AddRange(last.Layers.Select(l => new LevelLayer { M = l.M, H = l.H }));
                nt.Layers.Add(new LevelLayer { M = nt.Bv, H = 0.10 });
                t.Tiers.Add(nt);
                SetLevels(t);
            };
            tp.Children.Add(addTier);
            form.Children.Add(new GroupBox { Header = "Các cấp bù vênh", Content = tp, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(2) });
        }

        private static Button SmallButton(string text, string tip) =>
            new() { Content = text, ToolTip = tip, Width = 24, Margin = new Thickness(2, 2, 0, 2), Padding = new Thickness(0) };

        private static TextBox Box(string text, string tip) =>
            new() { Text = text ?? "", ToolTip = tip, Margin = new Thickness(0, 2, 4, 2), Padding = new Thickness(3, 1, 3, 1) };

        /// <summary>Dựng lại các dòng vật liệu / cấp từ bảng.</summary>
        private void SetLevels(LevelingTable t)
        {
            bool was = _filling;
            _filling = true;
            _mats.Clear(); _matPanel.Children.Clear();
            foreach (var m in t.Materials)
            {
                var row = new MatRow { Code = Box(m.Code, "Mã vật liệu: chữ không dấu, số, gạch dưới"), Name = Box(m.Name, "Tên hiển thị") };
                row.Code.Width = 90;
                var g = new DockPanel();
                var del = SmallButton("×", "Xóa vật liệu");
                del.Click += (_, _) => { var tb = ReadLevels(new List<string>()); tb.Materials.RemoveAt(_mats.IndexOf(row)); SetLevels(tb); };
                DockPanel.SetDock(row.Code, Dock.Left); DockPanel.SetDock(del, Dock.Right);
                g.Children.Add(row.Code); g.Children.Add(del); g.Children.Add(row.Name);
                row.Linked = m.Code;
                row.Code.TextChanged += (_, _) => { if (!_filling) RenameInTiers(row); Refresh(); };
                row.Name.TextChanged += (_, _) => Refresh();
                _mats.Add(row); _matPanel.Children.Add(g);
            }

            _tiers.Clear(); _tierPanel.Children.Clear();
            foreach (var tier in t.Tiers)
            {
                var row = new TierRow
                {
                    Name = Box(tier.Name, "Tên cấp"),
                    Layers = Box(LevelingTable.FormatLayers(tier.Layers), "Lớp nguyên dày, ví dụ: HHBR 0.10 + CPDD_L1 0.15"),
                    Bv = Box(tier.Bv, "Mã vật liệu bù vênh"),
                    Info = new TextBlock { Foreground = Brushes.Gray, FontSize = 11, Margin = new Thickness(2, 0, 0, 4) },
                };
                row.Name.Width = 64; row.Bv.Width = 74;
                var line = new DockPanel();
                var up = SmallButton("↑", "Đưa lên"); var down = SmallButton("↓", "Đưa xuống"); var del = SmallButton("×", "Xóa cấp");
                up.Click += (_, _) => MoveTier(_tiers.IndexOf(row), -1);
                down.Click += (_, _) => MoveTier(_tiers.IndexOf(row), +1);
                del.Click += (_, _) => { var tb = ReadLevels(new List<string>()); int at = _tiers.IndexOf(row) + 1; tb.Tiers.RemoveAt(at - 1); RemapKinds(k => k == at ? -1 : k > at ? k - 1 : k); SetLevels(tb); };
                var bvLabel = new TextBlock { Text = "BV:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 3, 0) };
                DockPanel.SetDock(row.Name, Dock.Left);
                foreach (var e in new UIElement[] { del, down, up, row.Bv, bvLabel }) { DockPanel.SetDock(e, Dock.Right); line.Children.Add(e); }
                line.Children.Add(row.Name);
                line.Children.Add(row.Layers);
                foreach (var b in new[] { row.Name, row.Layers, row.Bv }) b.TextChanged += (_, _) => Refresh();
                var block = new StackPanel();
                block.Children.Add(line); block.Children.Add(row.Info);
                _tiers.Add(row); _tierPanel.Children.Add(block);
            }
            _filling = was;
            Refresh();
        }

        /// <summary>Đổi mã vật liệu: sửa theo ở ô lớp nguyên dày và ô BV của mọi cấp.</summary>
        private void RenameInTiers(MatRow row)
        {
            string from = row.Linked, to = row.Code.Text.Trim();
            if (string.IsNullOrEmpty(from) || to == from) return;
            // chưa đổi khi mã mới rỗng, sai cú pháp hoặc trùng vật liệu khác (gõ dở): tránh gộp nhầm hai vật liệu;
            // giữ mã cũ đang liên kết, gõ tiếp thành mã hợp lệ thì đổi một lần
            if (!System.Text.RegularExpressions.Regex.IsMatch(to, "^[A-Za-z][A-Za-z0-9_]*$")) return;
            if (_mats.Any(m => m != row && (m.Code.Text.Trim() == to || m.Code.Text.Trim() == from))) return;
            var word = new System.Text.RegularExpressions.Regex("(?<![A-Za-z0-9_])" + System.Text.RegularExpressions.Regex.Escape(from) + "(?![A-Za-z0-9_])");
            _filling = true;
            foreach (var t in _tiers)
            {
                if (t.Bv.Text.Trim() == from) t.Bv.Text = to;
                t.Layers.Text = word.Replace(t.Layers.Text, to);
            }
            _filling = false;
            row.Linked = to;
        }

        private void MoveTier(int i, int d)
        {
            var t = ReadLevels(new List<string>());
            int j = i + d;
            if (i < 0 || j < 0 || j >= t.Tiers.Count) return;
            (t.Tiers[i], t.Tiers[j]) = (t.Tiers[j], t.Tiers[i]);
            RemapKinds(k => k == i + 1 ? j + 1 : k == j + 1 ? i + 1 : k);
            SetLevels(t);
        }

        /// <summary>Đọc bảng cấp từ ô nhập; ô lớp nguyên dày sai cú pháp được tô đỏ và ghi vào bad.</summary>
        private LevelingTable ReadLevels(List<string> bad)
        {
            var t = new LevelingTable();
            foreach (var m in _mats) t.Materials.Add(new LevelMaterial { Code = m.Code.Text.Trim(), Name = m.Name.Text.Trim() });
            for (int i = 0; i < _tiers.Count; i++)
            {
                var r = _tiers[i];
                bool ok = LevelingTable.TryParseLayers(r.Layers.Text, out var layers, out string err);
                r.Layers.Background = ok ? Brushes.White : BadBack;
                if (!ok) bad.Add($"cấp {i + 1}: {err}");
                t.Tiers.Add(new LevelTierDef { Name = r.Name.Text.Trim(), Layers = layers, Bv = r.Bv.Text.Trim() });
            }
            return t;
        }

        /// <summary>Ghi khoảng ΔH tính ra dưới mỗi cấp.</summary>
        private void ShowTierRanges(LevelingTable t)
        {
            for (int i = 0; i < _tiers.Count && i < t.Tiers.Count; i++)
            {
                double from = LevelingTable.Start(t.Tiers[i]);
                double to = i + 1 < t.Tiers.Count ? LevelingTable.Start(t.Tiers[i + 1]) : double.PositiveInfinity;
                string F(double v) => (v * 100).ToString("0.#", CultureInfo.InvariantCulture);
                _tiers[i].Info.Text = double.IsInfinity(to)
                    ? $"ΔH ≥ {F(from)} cm: bù vênh {t.NameOf(t.Tiers[i].Bv)} không giới hạn"
                    : to > from
                        ? $"ΔH {F(from)} – {F(to)} cm: bù vênh {t.NameOf(t.Tiers[i].Bv)} tới {F(to - from)} cm"
                        : $"ΔH từ {F(from)} cm: phải nhỏ hơn ngưỡng của cấp sau ({F(to)} cm)";
            }
        }

        private static Border Framed(string title, FrameworkElement content)
        {
            var dp = new DockPanel();
            var t = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 4) };
            DockPanel.SetDock(t, Dock.Top); dp.Children.Add(t); dp.Children.Add(content);
            return new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0xDD, 0xDD, 0xDD)), BorderThickness = new Thickness(1), Padding = new Thickness(6), Child = dp };
        }

        private bool _filling;

        private void Fill(SectionSpec s)
        {
            _filling = true;
            foreach (var p in ParamCatalog.All)
            {
                if (_checks.TryGetValue(p.Name, out var cb)) cb.IsChecked = p.Get(s) != 0;
                else if (_boxes.TryGetValue(p.Name, out var tb)) tb.Text = Format(p, p.Get(s));
            }
            FillBim(s);
            _filling = false;
            SetLevels((s.Levels ?? LevelingTable.Default()).Clone());   // vẽ lại luôn
            ApplyMode();
        }

        private static string Format(ParamDef p, double v) =>
            v.ToString(p.Kind == ParamKind.Grade ? "0.####" : "0.###", CultureInfo.InvariantCulture);

        /// <summary>Đọc ô nhập ra thông số; ô không phải số được tô đỏ và ghi vào bad.</summary>
        private SectionSpec Read(List<string> bad)
        {
            var s = _base.Clone();
            foreach (var p in ParamCatalog.All)
            {
                if (_checks.TryGetValue(p.Name, out var cb)) { p.Set(s, cb.IsChecked == true ? 1 : 0); continue; }
                if (!_boxes.TryGetValue(p.Name, out var tb)) continue;
                bool ok = Num.TryParse(tb.Text, out double v);
                tb.Background = ok ? Brushes.White : BadBack;
                if (ok) p.Set(s, v);
                else if (tb.IsEnabled) bad.Add(p.Display);
            }
            s.Levels = ReadLevels(bad);
            ReadBim(s, bad);
            return s;
        }

        private void Refresh()
        {
            if (_filling) return;
            bool verge = _checks[ParamCatalog.VergeParam].IsChecked == true;
            foreach (string n in ParamCatalog.VergeNames) _boxes[n].IsEnabled = verge;
            var bad = new List<string>();
            var s = Read(bad);
            ShowTierRanges(s.Levels);
            UpdateKindBoxes(s.Levels);
            string err = bad.Count > 0 ? "Ô nhập sai: " + string.Join(", ", bad) : s.Validate();
            _errors.Text = err ?? "";
            _errors.Visibility = err == null ? Visibility.Collapsed : Visibility.Visible;
            _save.IsEnabled = _saveRebuild.IsEnabled = err == null;
            _section.SetSpec(s, err);
            _wedge.SetSpec(s, err);
        }

        private void TrySave(bool rebuild)
        {
            var bad = new List<string>();
            var s = Read(bad);
            if (bad.Count > 0 || s.Validate() != null) { Refresh(); return; }
            Result = s;
            RebuildRequested = rebuild;
            DialogResult = true;
        }
    }
}
