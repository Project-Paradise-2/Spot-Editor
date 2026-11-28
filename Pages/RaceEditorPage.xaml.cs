using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TDU2Editor.Controls;
using TDU2Editor.Formats;
using TDU2Editor.Racing;
using TDU2Editor.Services;
using TDU2Editor.Vehicles;

namespace TDU2Editor.Pages
{
    public class RaceRow
    {
        public string Display { get; set; }
        public string Sub { get; set; }
        public string Name { get; set; }
    }

    public partial class RaceEditorPage : UserControl
    {
        readonly EditorContext _ctx = EditorContext.Instance;
        RaceRepository _repo;
        CarDatabase _cars;
        readonly List<RaceRow> _rows = new List<RaceRow>();
        TDU2RaceInfo _selected;
        Ige2File _ig2;
        string _ig2Path;
        int _selectedCp = -1;
        Ige2Rec _selectedVehi;

        Brush _colRoute, _colStart, _colLine, _colCones, _colGate, _colBrake, _colVehicle;

        public RaceEditorPage()
        {
            InitializeComponent();
            Loaded += (_, _) => Init();
            GridToggle.Unchecked += (_, _) => { Map.ShowGrid = false; Map.InvalidateVisual(); };
            GridToggle.Checked += (_, _) => { Map.ShowGrid = true; Map.InvalidateVisual(); };
            DecorsToggle.Unchecked += (_, _) => Redraw();
            DecorsToggle.Checked += (_, _) => Redraw();
            OpponentsToggle.Unchecked += (_, _) => Redraw();
            OpponentsToggle.Checked += (_, _) => Redraw();
            Map.MarkerClicked += OnMarkerClicked;
            IslandBox.SelectionChanged += (_, _) => ApplyFilter();
            SearchBox.TextChanged += (_, _) => ApplyFilter();

            _colRoute = (Brush)TryFindResource("ColRoute") ?? Brushes.Cyan;
            _colStart = (Brush)TryFindResource("ColStart") ?? Brushes.White;
            _colLine = (Brush)TryFindResource("ColLine") ?? Brushes.Yellow;
            _colCones = (Brush)TryFindResource("ColCones") ?? Brushes.OrangeRed;
            _colGate = (Brush)TryFindResource("ColGate") ?? Brushes.LimeGreen;
            _colBrake = (Brush)TryFindResource("ColBrake") ?? Brushes.Red;
            _colVehicle = (Brush)TryFindResource("ColVehicle") ?? Brushes.DodgerBlue;
        }

        object TryFindResource(string key)
        {
            try { return FindResource(key); } catch { return null; }
        }

        void OnMarkerClicked(MapMarker m)
        {
            if (m.Tag is int i) SelectCheckpoint(i);
            else if (m.Tag is Ige2Rec v) SelectVehicle(v);
        }

        void SelectVehicle(Ige2Rec v)
        {
            _selectedVehi = v;
            _selectedCp = -1;
            Redraw();
            BuildInspector();
        }

        public async Task OnCatalogReadyAsync()
        {
            _repo = _ctx.Repository;
            _cars = _ctx.Cars;
            await BuildList();
        }

        void Init()
        {
            IslandBox.Items.Clear();
            IslandBox.Items.Add("All (Ibiza/Hawaii)");
            IslandBox.Items.Add("Ibiza");
            IslandBox.Items.Add("Hawaii");
            IslandBox.SelectedIndex = 0;
            Map.SetIsland(0);
            Map.SetMap(MapImages.ForIsland(0));
            Map.FitToLand();
        }

        void FlipChanged(object sender, RoutedEventArgs e)
        {
            if (Map == null || FlipXToggle == null || FlipYToggle == null) return;
            Map.FlipX = FlipXToggle.IsChecked == true;
            Map.FlipY = FlipYToggle.IsChecked == true;
            Map.InvalidateVisual();
        }

        async Task BuildList()
        {
            _rows.Clear();
            if (_repo == null || _repo.Database == null) return;
            await Task.Run(() =>
            {
                AddList(_repo.SchoolRaces(0, '\0'));
                AddList(_repo.SchoolRaces(1, '\0'));
                AddChamps(_repo.Database.Championships(0));
                AddChamps(_repo.Database.Championships(1));
            });
            ApplyFilter();
        }

        void AddList(List<RaceDefinition> list)
        {
            foreach (var def in list)
            {
                string cat = def.School == 'A' ? "Asphalt" : def.School == 'B' ? "Dirt" : def.School == 'C' ? "Classic" : "";
                _rows.Add(new RaceRow
                {
                    Name = def.Name,
                    Display = def.Name.ToUpperInvariant(),
                    Sub = (def.IsCircuit ? "Circuit" : "Point-to-point") + (cat != "" ? " · " + cat : "")
                });
            }
        }

        void AddChamps(List<LicenseInfo> list)
        {
            foreach (var l in list)
                foreach (var f in l.ChallengeFiles)
                    if (!_rows.Any(r => string.Equals(r.Name, f, StringComparison.OrdinalIgnoreCase)))
                        _rows.Add(new RaceRow { Name = f, Display = f.ToUpperInvariant(), Sub = l.IsChampionship ? "Championship" : "License" });
        }

        void ApplyFilter()
        {
            var list = new List<RaceRow>();
            foreach (var r in _rows)
            {
                if (!string.IsNullOrEmpty(SearchBox.Text))
                {
                    if (r.Name.IndexOf(SearchBox.Text, StringComparison.OrdinalIgnoreCase) < 0
                        && r.Display.IndexOf(SearchBox.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                }
                int isl = IslandBox.SelectedIndex;
                if (isl > 0)
                {
                    var lic = _repo?.LicenseFor(r.Name);
                    int id = lic?.Island ?? -1;
                    if (id < 0)
                    {
                        var ig = _repo?.LoadIge2(r.Name);
                        id = ig?.Island ?? -1;
                    }
                    if ((isl == 1 && id != 0) || (isl == 2 && id != 1)) continue;
                }
                list.Add(r);
            }
            RaceList.ItemsSource = list;
            ListCountText.Text = list.Count + " results";
        }

        async void RaceSelected(object sender, SelectionChangedEventArgs e)
        {
            var sel = RaceList.SelectedItem as RaceRow;
            if (sel == null) return;
            await LoadRace(sel.Name);
        }

        async Task LoadRace(string name)
        {
            if (_repo == null) return;
            _ctx.ReportBusy(true, "Loading " + name);
            try
            {
                await Task.Run(() =>
                {
                    var lic = _repo.LicenseFor(name);
                    var ig = _repo.ReloadIge2(name);
                    var def = _repo.Build(name, lic);
                    var info = new TDU2RaceInfo();
                    info.Set(name, def, ig, lic, _cars);
                    _ig2Path = Path.Combine(_repo.Ige2Dir, name.ToLowerInvariant() + ".ig2");
                    Dispatcher.Invoke(() => { _selected = info; _ig2 = ig; _selectedCp = -1; _selectedVehi = null; ShowRace(); });
                });
            }
            finally { _ctx.ReportBusy(false, "Ready"); }
        }

        void ShowRace()
        {
            if (_selected == null || _selected.Race == null)
            {
                InspectorHint.Text = "Could not load race data.";
                return;
            }
            int isl = _selected.Ig2?.Island ?? _selected.Race.Island;
            Map.SetIsland(isl);
            Map.SetMap(MapImages.ForIsland(isl));
            Redraw();
            BuildInspector();
            MapInfoText.Text = $"Island: {(isl == 1 ? "Hawaii" : isl == 0 ? "Ibiza" : "?")} · Checkpoints: {_selected.Race.Checkpoints.Count} · Deco: {_selected.Ig2?.Decors.Count ?? 0} · Vehicles: {_selected.Ig2?.Vehicles.Count ?? 0} · Length: {_selected.Race.Length:0} m";
            Map.FitToContents();
        }

        void Redraw()
        {
            Map.Markers.Clear();
            Map.Lines.Clear();
            if (_selected == null || _selected.Race == null) return;

            var cps = _selected.Race.Checkpoints;
            for (int i = 0; i < cps.Count; i++)
            {
                var c = cps[i];
                var m = new MapMarker { World = c.Position, Tag = i, Size = 8 };
                if (c.IsStart) { m.Label = "START"; m.Fill = _colStart; }
                else if (c.IsFinish) { m.Label = "FINISH"; m.Fill = Brushes.Orange; }
                else if (c.IsBrakingZone) { m.Label = "BRK"; m.Fill = _colBrake; }
                else { m.Label = i.ToString(); m.Fill = c.Kind == 1 ? _colCones : c.Kind == 2 ? _colGate : _colLine; }
                m.Selected = _selectedCp == i;
                Map.Markers.Add(m);
            }

            if (DecorsToggle.IsChecked == true && _selected.Ig2 != null)
            {
                var d = _selected.Ig2.Decors;
                for (int i = 0; i < d.Count; i++)
                {
                    var a = d[i];
                    if (a.Placement != 0) continue;
                    var fw = a.Forward; fw.Y = 0f;
                    if (fw.LengthSquared() < 1e-6f) fw = new Vector3(0f, 0f, 1f);
                    Map.Lines.Add(new MapLine { From = a.Position, To = a.Position + Vector3.Normalize(fw) * 16, Stroke = _colCones, Thickness = 1.6 });
                }
            }

            if (OpponentsToggle.IsChecked == true && _selected.Ig2 != null)
            {
                foreach (var v in _selected.Ig2.Vehicles)
                {
                    var m = new MapMarker { World = v.Position, Label = "VEHI", Fill = _colVehicle, Size = 7, Tag = v };
                    m.Selected = ReferenceEquals(_selectedVehi, v);
                    Map.Markers.Add(m);
                }
            }
            Map.InvalidateVisual();
        }

        void SelectCheckpoint(int idx)
        {
            _selectedCp = idx;
            _selectedVehi = null;
            Redraw();
            BuildInspector();
        }

        void FitMap(object sender, RoutedEventArgs e) => Map.FitToContents();

        // ---------------- Inspector (editable) ----------------
        void BuildInspector()
        {
            Inspector.Children.Clear();
            if (_selected == null || _ig2 == null)
            {
                InspectorHint.Text = "No race loaded.";
                return;
            }
            InspectorHint.Text = "Edit values below — changes apply on LostFocus. Save writes the .ig2 file.";

            AddHeader("RACE FILE");
            AddRow("File", _selected.File + ".ig2");
            AddRow("Length", (_selected.Race?.Length ?? 0).ToString("0") + " m");

            AddHeader("CAR");
            AddCarCombo();

            AddHeader("SETTINGS");
            AddIntField("Laps (nblp)", _ig2.Int("nblp"), v => SetSetting("nblp", v));
            AddIntField("Mode (gmth)", (int)_ig2.Mode, v => SetSetting("gmth", v));
            AddIntField("Circuit (#)", _ig2.Int("#"), v => SetSetting("#", v));
            AddIntField("Gold time ms (timG)", _ig2.Int("timG"), v => SetSetting("timG", v));
            AddIntField("Silver ms (timS)", _ig2.Int("timS"), v => SetSetting("timS", v));
            AddIntField("Bronze ms (timB)", _ig2.Int("timB"), v => SetSetting("timB", v));
            AddIntField("Bots (NbIA)", _ig2.Int("NbIA"), v => SetSetting("NbIA", v));
            AddIntField("Reward (rewm)", _ig2.Int("rewm"), v => SetSetting("rewm", v));

            var cps = _ig2.Checkpoints;
            if (_selectedVehi != null)
            {
                AddHeader("VEHICLE (VEHI)");
                AddRow("Car", _selected.CarLabel(_selectedVehi.CarId));
                AddIntField("Car ID (VSph)", _selectedVehi.CarId, v => { _selectedVehi.VehiSetting("VSph")?.SetInt(v); _ig2.Dirty = true; });
                AddFloatField("Max speed (m/s)", _selectedVehi.MaxSpeed, v =>
                {
                    var t = _selectedVehi.VehiSetting("Spmx");
                    if (t != null) { t.SetInt((int)(v * 1000)); _ig2.Dirty = true; }
                });
                AddIntField("Start CP (Stch)", _selectedVehi.StartCheckpoint, v => { _selectedVehi.VehiSetting("Stch")?.SetInt(v); _ig2.Dirty = true; });
            }
            else if (_selectedCp >= 0 && _selectedCp < cps.Count)
            {
                AddHeader("CHECKPOINT " + _selectedCp);
                var rec = cps[_selectedCp];
                AddRow("Position", $"{rec.Position.X:0.0},{rec.Position.Y:0.0},{rec.Position.Z:0.0}");
                AddFloatField("Width (m)", rec.Width, v => { rec.Width = v; _ig2.Dirty = true; Redraw(); });
                AddIntField("GateKind (0-3)", (int)rec.GateKind, v => { rec.GateKind = (uint)v; _ig2.Dirty = true; Redraw(); });
            }
            else AddHeader("CHECKPOINTS (" + cps.Count + ") / VEHICLES (" + (_selected.Ig2?.Vehicles.Count ?? 0) + ") — click marker");

            AddHeader("ALL TAGS (MDSC) — editable");
            if (_ig2.Mdsc != null)
            {
                foreach (var t in _ig2.Mdsc.Tags)
                    AddTagField(t);
            }

            AddHeader("ACTIONS");
            AddActionRow("Save", _selected.File + ".ig2 with .bak backup", SaveIge2);
        }

        void AddCarCombo()
        {
            if (_cars == null || _cars.Cars.Count == 0) { AddRow("Car", _selected.CarName); return; }
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = "Vehicle (VMod)", Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center };
            var cb = new ComboBox { Width = 210, MaxDropDownHeight = 320 };
            int sel = -1;
            var sorted = _cars.Cars.OrderBy(c => c.Brand).ThenBy(c => c.ModelName).ToList();
            for (int i = 0; i < sorted.Count; i++)
            {
                var c = sorted[i];
                string label = (c.Brand + " " + c.ModelName).Trim() + "  [" + c.Id + "]";
                cb.Items.Add(label);
                if (c.Id == _ig2.Int("VMod")) sel = i;
            }
            if (sel >= 0) cb.SelectedIndex = sel;
            else cb.Text = _selected.CarName;
            cb.SelectionChanged += (_, _) =>
            {
                if (cb.SelectedIndex >= 0 && cb.SelectedIndex < sorted.Count)
                    SetSetting("VMod", sorted[cb.SelectedIndex].Id);
            };
            Grid.SetColumn(lk, 0); Grid.SetColumn(cb, 1);
            grid.Children.Add(lk); grid.Children.Add(cb);
            Inspector.Children.Add(grid);
        }

        void AddTagField(Ige2Tag t)
        {
            string name = t.Name == "" ? "#" : t.Name;
            if (t.HasValue && t.Data.Length <= 8)
            {
                int cur = t.AsInt;
                AddIntField(name + $" [g{t.Group} f{t.Flags}]", cur, v => { t.SetInt(v); _ig2.Dirty = true; });
            }
            else
            {
                string val = t.Data != null && t.Data.Length > 0 ? BitConverter.ToString(t.Data) : "";
                AddRow(name + $" [g{t.Group} f{t.Flags}]", val);
            }
        }

        void SetSetting(string tag, int value)
        {
            var t = _ig2.EnsureSetting(tag);
            if (t != null) { t.SetInt(value); _ig2.Dirty = true; }
        }

        void SaveIge2()
        {
            if (_ig2 == null || _ig2Path == null) return;
            try
            {
                FileUtil.WriteAllWithBackup(_ig2Path, _ig2.Write());
                _repo?.PutIge2(_selected.File, _ig2);
                _ctx.ReportStatus(_selected.File + ".ig2 saved (" + new FileInfo(_ig2Path).Length + " bytes)");
                InspectorHint.Text = "Saved: " + _selected.File + ".ig2";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save failed:\n" + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = k, Style = (Style)FindResource("Faint") };
            var lv = new TextBlock { Text = v, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(lk, 0); Grid.SetColumn(lv, 1);
            grid.Children.Add(lk); grid.Children.Add(lv);
            Inspector.Children.Add(grid);
        }

        void AddIntField(string label, int value, Action<int> apply)
        {
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = label, Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center };
            var tb = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture), Width = 110, Style = (Style)FindResource("NumBox") };
            tb.LostFocus += (_, _) => { if (int.TryParse(tb.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) apply(v); };
            Grid.SetColumn(lk, 0); Grid.SetColumn(tb, 1);
            grid.Children.Add(lk); grid.Children.Add(tb);
            Inspector.Children.Add(grid);
        }

        void AddFloatField(string label, float value, Action<float> apply)
        {
            var grid = new Grid { Margin = new Thickness(2, 4, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lk = new TextBlock { Text = label, Style = (Style)FindResource("Faint"), VerticalAlignment = VerticalAlignment.Center };
            var tb = new TextBox { Text = value.ToString("0.##", CultureInfo.InvariantCulture), Width = 110, Style = (Style)FindResource("NumBox") };
            tb.LostFocus += (_, _) => { if (float.TryParse(tb.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) apply(v); };
            Grid.SetColumn(lk, 0); Grid.SetColumn(tb, 1);
            grid.Children.Add(lk); grid.Children.Add(tb);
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
