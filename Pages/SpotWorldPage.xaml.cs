using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TDU2Editor.Controls;
using TDU2Editor.Formats;
using TDU2Editor.Services;

namespace TDU2Editor.Pages
{
    public class SpotRow
    {
        public SpotItem Item { get; set; }
        public string Display { get; set; }
        public string Sub { get; set; }
    }

    public partial class SpotWorldPage : UserControl
    {
        readonly EditorContext _ctx = EditorContext.Instance;
        SpotWorldFile _sw;
        string _swPath;
        SpotItem _selected;
        bool _dirty;

        public SpotWorldPage()
        {
            InitializeComponent();
            IslandBox.Items.Add("Ibiza");
            IslandBox.Items.Add("Hawaii");
            IslandBox.SelectedIndex = 0;
            Map.MarkerClicked += OnMarkerClicked;
            Map.MapClicked += OnMapClicked;
            SearchBox.TextChanged += (_, _) => RefreshList();
            Loaded += (_, _) => LoadCalibFields();
        }

        public async Task OnLoadAsync()
        {
            if (_ctx.BnkDir == null) return;
            _swPath = Path.Combine(_ctx.BnkDir, "scenarics", "spotworld.bin");
            if (!File.Exists(_swPath)) { UpdateStatus(); return; }
            var bytes = await Task.Run(() => File.ReadAllBytes(_swPath));
            _sw = SpotWorldFile.Parse(bytes);
            Dispatcher.Invoke(() => { RefreshList(); RefreshMap(); ShowBBox(); LoadCalibFields(); });
        }

        void UpdateStatus()
        {
            if (_sw == null) { ListCountText.Text = "spotworld.bin not found"; return; }
            int groups = 0, starts = 0;
            foreach (var item in _sw.Items)
            {
                if (!OnIsland(item)) continue;
                if (item is SpotGroup) groups++;
                else if (item is SpotEntry) starts++;
            }
            string isl = IslandBox?.SelectedIndex == 1 ? "Hawaii" : "Ibiza";
            ListCountText.Text = $"{groups} groups · {starts} race starts on {isl}" + (_dirty ? " · unsaved" : "");
        }

        // ---------------- Island filter ----------------
        /// <summary>Insel eines Eintrags aus dem MDSC-"isla"-Tag (-1 = keiner).</summary>
        int TagIsland(SpotEntry e)
        {
            var t = e.Mdsc?.Find("isla");
            return t != null && t.HasValue ? t.AsInt : -1;
        }

        /// <summary>Insel eines Items: Eintrag = isla-Tag → Lizenz-DB → umgebende Gruppe; Gruppe = Lizenz-DB → Einträge.</summary>
        int IslandOf(SpotItem item)
        {
            if (item is SpotEntry e)
            {
                int isl = TagIsland(e);
                if (isl >= 0) return isl;
                var li = _ctx.Repository?.Database?.ByHash(e.License);
                if (li != null) return li.Island;
                var g = _sw != null ? FindGroupFor(e) : null;
                if (g != null) return IslandOf(g);
                return -1;
            }
            if (item is SpotGroup grp)
            {
                var li = _ctx.Repository?.Database?.ByHash(grp.License);
                if (li != null) return li.Island;
                if (_sw != null)
                    foreach (var en in _sw.Entries)
                        if (en.License == grp.License)
                        {
                            int isl = TagIsland(en);
                            if (isl >= 0) return isl;
                        }
                return -1;
            }
            return -1;
        }

        /// <summary>Zeigt das Item auf der gewählten Insel? (unbekannte Insel = ja, Casino isla=2 = nein)</summary>
        bool OnIsland(SpotItem item)
        {
            int isl = IslandOf(item);
            return isl < 0 || isl == (IslandBox?.SelectedIndex ?? 0);
        }

        // ---------------- List ----------------
        void RefreshList()
        {
            SpotList.Items.Clear();
            if (_sw == null) { UpdateStatus(); return; }
            string filter = SearchBox.Text?.Trim() ?? "";
            foreach (var item in _sw.Items)
            {
                if (!OnIsland(item)) continue;
                if (item is SpotGroup g)
                {
                    string lic = g.License.ToString("X8");
                    string pos = $"{g.Position.X:0},{g.Position.Z:0}";
                    if (filter.Length > 0 && lic.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                        && pos.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    SpotList.Items.Add(new SpotRow { Item = item, Display = "▣ Group " + lic, Sub = "Pos " + pos });
                }
                else if (item is SpotEntry e)
                {
                    string name = e.Name ?? "";
                    string typ = e.IsEvent ? "Event" : "Challenge";
                    string pos = $"{e.Position.X:0},{e.Position.Z:0}";
                    if (filter.Length > 0 && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0
                        && pos.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    SpotList.Items.Add(new SpotRow
                    {
                        Item = item,
                        Display = "  " + name + "  [" + typ + "]",
                        Sub = "Pos " + pos + "  · Lic " + e.License.ToString("X8")
                    });
                }
            }
            UpdateStatus();
            SelectInList(_selected);
        }

        void SelectInList(SpotItem item)
        {
            if (item == null) return;
            foreach (SpotRow r in SpotList.Items)
                if (ReferenceEquals(r.Item, item)) { SpotList.SelectedItem = r; return; }
        }

        void SpotSelected(object sender, SelectionChangedEventArgs e)
        {
            var row = SpotList.SelectedItem as SpotRow;
            if (row == null) return;
            _selected = row.Item;
            RefreshMap();
            BuildInspector();
        }

        // ---------------- Map ----------------
        void IslandChanged(object sender, SelectionChangedEventArgs e)
        {
            if (Map == null) return;
            Map.SetIsland(IslandBox.SelectedIndex);
            Map.SetMap(MapImages.ForIsland(IslandBox.SelectedIndex));
            LoadCalibFields();
            if (_selected != null && !OnIsland(_selected)) { _selected = null; BuildInspector(); }
            RefreshList();
            RefreshMap();
            ShowBBox();
        }

        void LoadCalibFields()
        {
            if (CalX0Box == null) return;
            var c = _ctx.CalibFor(IslandBox.SelectedIndex);
            CalX0Box.Text = c.X0.ToString("0.#", CultureInfo.InvariantCulture);
            CalZ0Box.Text = c.Z0.ToString("0.#", CultureInfo.InvariantCulture);
            CalWBox.Text = c.W.ToString("0", CultureInfo.InvariantCulture);
            CalHBox.Text = c.H.ToString("0", CultureInfo.InvariantCulture);
        }

        void ApplyCalib(object sender, RoutedEventArgs e)
        {
            if (!double.TryParse(CalX0Box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var x0)) return;
            if (!double.TryParse(CalZ0Box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var z0)) return;
            if (!double.TryParse(CalWBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var w) || w <= 0) return;
            if (!double.TryParse(CalHBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var h) || h <= 0) return;
            var c = _ctx.CalibFor(IslandBox.SelectedIndex);
            c.X0 = x0; c.Z0 = z0; c.W = w; c.H = h;
            _ctx.SaveSettings();
            Map.SetIsland(IslandBox.SelectedIndex);
            RefreshMap();
            Map.FitToLand();
        }

        void ShowBBox()
        {
            if (BBoxText == null) return;
            if (_sw == null) { BBoxText.Text = ""; return; }
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            int count = 0;
            foreach (var e in _sw.Entries)
            {
                if (!OnIsland(e)) continue;
                count++;
                minX = Math.Min(minX, e.Position.X); maxX = Math.Max(maxX, e.Position.X);
                minZ = Math.Min(minZ, e.Position.Z); maxZ = Math.Max(maxZ, e.Position.Z);
            }
            BBoxText.Text = count == 0 ? "Spots bbox: no spots on this island"
                : $"Spots bbox: X {minX:0}..{maxX:0}  Z {minZ:0}..{maxZ:0}";
        }

        void FlipChanged(object sender, RoutedEventArgs e)
        {
            if (Map == null || FlipXToggle == null || FlipYToggle == null) return;
            Map.FlipX = FlipXToggle.IsChecked == true;
            Map.FlipY = FlipYToggle.IsChecked == true;
            Map.InvalidateVisual();
        }

        void ShowAllChanged(object sender, RoutedEventArgs e) => RefreshMap();

        void FitMap(object sender, RoutedEventArgs e) => Map.FitToContents();

        void RefreshMap()
        {
            Map.Markers.Clear();
            Map.Lines.Clear();
            if (_sw == null) return;

            // Selected context: show entries only for the active group (keeps the map clean).
            SpotGroup activeGroup = _selected as SpotGroup ?? FindGroupFor(_selected);
            bool showAll = ShowAllToggle != null && ShowAllToggle.IsChecked == true;

            foreach (var item in _sw.Items)
            {
                if (!OnIsland(item)) continue;
                if (item is SpotGroup g)
                {
                    var m = new MapMarker { World = g.Position, Tag = g, Size = 12, Label = "GRP " + g.License.ToString("X") };
                    m.Fill = System.Windows.Media.Brushes.White;
                    m.Selected = ReferenceEquals(_selected, g);
                    Map.Markers.Add(m);
                }
                else if (item is SpotEntry e)
                {
                    bool isSelected = ReferenceEquals(_selected, e);
                    bool inActive = activeGroup != null && e.License == activeGroup.License;
                    if (!showAll && !isSelected && !inActive) continue;
                    var m = new MapMarker { World = e.Position, Tag = e, Size = isSelected ? 12 : 8 };
                    if (isSelected) m.Label = e.Name;
                    m.Fill = e.IsEvent ? System.Windows.Media.Brushes.Orange : System.Windows.Media.Brushes.Cyan;
                    m.Selected = isSelected;
                    Map.Markers.Add(m);
                }
            }
            Map.InvalidateVisual();
            string isl = IslandBox.SelectedIndex == 1 ? "Hawaii" : "Ibiza";
            int visible = Map.Markers.Count;
            if (_selected != null)
            {
                var p = _selected is SpotGroup sg ? sg.Position : ((SpotEntry)_selected).Position;
                MapInfoText.Text = $"Island: {isl} · {visible} markers shown · selected: {p.X:0},{p.Z:0}";
            }
            else MapInfoText.Text = $"Island: {isl} · {visible} markers shown (select a group to see its starts)";
        }

        void OnMarkerClicked(MapMarker m)
        {
            if (m.Tag is SpotItem item)
            {
                _selected = item;
                SelectInList(item);
                BuildInspector();
                RefreshMap();
            }
        }

        void OnMapClicked(Vector3 world)
        {
            if (_selected == null) return;
            if (_selected is SpotGroup g) g.Position = world;
            else if (_selected is SpotEntry e) e.Position = world;
            _dirty = true;
            RefreshMap();
            BuildInspector();
            RefreshList();
        }

        // ---------------- Inspector ----------------
        void BuildInspector()
        {
            Inspector.Children.Clear();
            if (_selected == null) { InspectorHint.Text = "Nothing selected."; return; }

            if (_selected is SpotGroup g)
            {
                InspectorHint.Text = "Group header (TNOC + ECIL).";
                AddHeader("GROUP");
                AddTextField("License (hex)", g.License.ToString("X8"), v =>
                {
                    if (ulong.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lic))
                    { g.License = lic; _dirty = true; RefreshList(); RefreshMap(); }
                });
                AddPosFields(g.Position, p => { g.Position = p; _dirty = true; RefreshList(); RefreshMap(); });
                AddIntField("Road", (int)g.Road, v => { g.Road = (uint)v; _dirty = true; });
                AddIntField("Piece", (int)g.Piece, v => { g.Piece = (uint)v; _dirty = true; });
                AddFloatField("Heading (rad)", g.Heading, v => { g.Heading = v; _dirty = true; });
            }
            else if (_selected is SpotEntry e)
            {
                InspectorHint.Text = e.IsEvent ? "Event start (TNVE)." : "Race start (2EGI).";
                AddHeader(e.IsEvent ? "EVENT (TNVE)" : "RACE START (2EGI)");
                AddTextField("Name (max 8)", e.Name, v => { e.SetName(v); _dirty = true; RefreshList(); RefreshMap(); });
                AddTextField("License (hex)", e.License.ToString("X8"), v =>
                {
                    if (ulong.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lic))
                    { e.License = lic; _dirty = true; RefreshList(); }
                });
                AddPosFields(e.Position, p => { e.Position = p; _dirty = true; RefreshList(); RefreshMap(); });
                AddIntField("Road", (int)e.Road, v => { e.Road = (uint)v; _dirty = true; });
                AddIntField("Piece", (int)e.Piece, v => { e.Piece = (uint)v; _dirty = true; });
                AddFloatField("Heading (rad)", e.Heading, v => { e.Heading = v; _dirty = true; });

                AddHeader("SETTINGS (MDSC)");
                if (e.Mdsc != null && e.Mdsc.Tags.Count > 0)
                {
                    int n = 0;
                    foreach (var t in e.Mdsc.Tags)
                    {
                        if (n++ >= 30) { AddRow("…", (e.Mdsc.Tags.Count - 30) + " more"); break; }
                        string val = t.HasValue ? t.AsInt.ToString() : BitConverter.ToString(t.Data ?? Array.Empty<byte>());
                        AddRow(t.Name == "" ? "#" : t.Name, val);
                    }
                }
                else AddRow("Note", "No readable MDSC block");
            }

            AddHeader("ACTIONS");
            AddActionRow("Save", "spotworld.bin with .bak backup", SaveFile);
        }

        void SaveFile()
        {
            if (_sw == null || _swPath == null) return;
            try
            {
                FileUtil.WriteAllWithBackup(_swPath, _sw.Write());
                _dirty = false;
                _ctx.ReportStatus("spotworld.bin saved (" + new FileInfo(_swPath).Length + " bytes)");
                UpdateStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save failed:\n" + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ---------------- Add / Delete ----------------
        void AddEntry(object sender, RoutedEventArgs e)
        {
            if (_sw == null) return;
            var pos = _selected is SpotGroup sg ? sg.Position
                    : _selected is SpotEntry se ? se.Position : new Vector3(20000, 0, 18000);
            var entry = SpotEntry.Create("NEWSPOT", false, pos, 0, 0, 0f);
            var group = _selected as SpotGroup ?? FindGroupFor(_selected);
            if (group != null) { entry.License = group.License; _sw.InsertItem(_sw.IndexForNewEntry(group), entry); }
            else _sw.InsertItem(_sw.Items.Count, entry);
            _selected = entry;
            _dirty = true;
            RefreshList(); RefreshMap(); BuildInspector();
        }

        void AddGroup(object sender, RoutedEventArgs e)
        {
            if (_sw == null) return;
            ulong lic = 1;
            foreach (var g in _sw.Groups) if (g.License >= lic) lic = g.License + 1;
            var pos = _selected is SpotGroup sg ? sg.Position : new Vector3(20000, 0, 18000);
            var group = SpotGroup.Create(lic, pos, 0, 0, 0f);
            _sw.InsertItem(_sw.Items.Count, group);
            _selected = group;
            _dirty = true;
            RefreshList(); RefreshMap(); BuildInspector();
        }

        void DeleteItem(object sender, RoutedEventArgs e)
        {
            if (_sw == null || _selected == null) return;
            string label = _selected is SpotEntry se ? se.Name : "group";
            var result = MessageBox.Show($"Delete \"{label}\"?", "Delete",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;
            _sw.RemoveItem(_selected);
            _selected = null;
            _dirty = true;
            RefreshList(); RefreshMap(); BuildInspector();
        }

        SpotGroup FindGroupFor(SpotItem item)
        {
            if (_sw == null || item == null) return null;
            int idx = _sw.Items.IndexOf(item);
            for (int i = idx; i >= 0; i--)
                if (_sw.Items[i] is SpotGroup g) return g;
            return null;
        }

        // ---------------- Field helpers ----------------
        void AddHeader(string text)
        {
            Inspector.Children.Add(new TextBlock
            {
                Text = text,
                Style = (Style)FindResource("Section"),
                Margin = new Thickness(2, 14, 0, 8)
            });
        }

        void AddRow(string k, string v)
        {
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = k, Style = (Style)FindResource("Faint") };
            var lv = new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(lk, 0); Grid.SetColumn(lv, 1);
            grid.Children.Add(lk); grid.Children.Add(lv);
            Inspector.Children.Add(grid);
        }

        void AddTextField(string label, string value, Action<string> apply)
        {
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = label, Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center };
            var tb = new TextBox { Text = value ?? "", Width = 160, Style = (Style)FindResource("NumBox") };
            tb.LostFocus += (_, _) => apply(tb.Text);
            Grid.SetColumn(lk, 0); Grid.SetColumn(tb, 1);
            grid.Children.Add(lk); grid.Children.Add(tb);
            Inspector.Children.Add(grid);
        }

        void AddIntField(string label, int value, Action<int> apply)
        {
            AddTextField(label, value.ToString(CultureInfo.InvariantCulture), v =>
            {
                if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i)) apply(i);
            });
        }

        void AddFloatField(string label, float value, Action<float> apply)
        {
            AddTextField(label, value.ToString("0.####", CultureInfo.InvariantCulture), v =>
            {
                if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) apply(f);
            });
        }

        void AddPosFields(Vector3 pos, Action<Vector3> apply)
        {
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            var lk = new TextBlock { Text = "Position X/Y/Z", Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center };
            var tx = new TextBox { Text = pos.X.ToString("0.#", CultureInfo.InvariantCulture), Style = (Style)FindResource("NumBox"), Margin = new Thickness(0, 0, 4, 0) };
            var ty = new TextBox { Text = pos.Y.ToString("0.#", CultureInfo.InvariantCulture), Style = (Style)FindResource("NumBox"), Margin = new Thickness(0, 0, 4, 0) };
            var tz = new TextBox { Text = pos.Z.ToString("0.#", CultureInfo.InvariantCulture), Style = (Style)FindResource("NumBox") };
            void Apply()
            {
                if (float.TryParse(tx.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                    float.TryParse(ty.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                    float.TryParse(tz.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var z))
                    apply(new Vector3(x, y, z));
            }
            tx.LostFocus += (_, _) => Apply();
            ty.LostFocus += (_, _) => Apply();
            tz.LostFocus += (_, _) => Apply();
            Grid.SetColumn(lk, 0); Grid.SetColumn(tx, 1); Grid.SetColumn(ty, 2); Grid.SetColumn(tz, 3);
            grid.Children.Add(lk); grid.Children.Add(tx); grid.Children.Add(ty); grid.Children.Add(tz);
            Inspector.Children.Add(grid);
        }

        void AddActionRow(string label, string hint, Action action)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 6, 0, 6) };
            var btn = new Button { Content = label, Style = (Style)FindResource("Primary"), Padding = new Thickness(14, 6, 14, 6) };
            btn.Click += (_, _) => action();
            var hintTb = new TextBlock { Text = hint, Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
            panel.Children.Add(btn); panel.Children.Add(hintTb);
            Inspector.Children.Add(panel);
        }
    }
}
