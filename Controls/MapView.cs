using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace TDU2Editor.Controls
{
    /// <summary>Markierung auf der Karte (Weltkoordinate Insel-X/Z).</summary>
    public sealed class MapMarker
    {
        public Vector3 World;
        public Brush Fill = Brushes.White;
        public string Label = "";
        public object Tag;
        public bool Selected;
        public double Size = 9;
    }

    /// <summary>Linie zwischen zwei Weltkoordinaten (Route, Deko-Linien).</summary>
    public sealed class MapLine
    {
        public Vector3 From, To;
        public Brush Stroke = Brushes.Cyan;
        public double Thickness = 2;
    }

    /// <summary>
    /// Karten-Anzeige einer Insel (Docs\Hawaii.jpg / Ibiza.jpg) mit Markierungen in Inselkoordinaten.
    /// Maus: Rad = Zoom, Ziehen = Verschieben, Klick = Treffer-Test auf Markierungen.
    /// </summary>
    public sealed class MapView : FrameworkElement
    {
        public readonly List<MapMarker> Markers = new List<MapMarker>();
        public readonly List<MapLine> Lines = new List<MapLine>();

        public ImageSource Map;
        /// <summary>Welt-X/Z der Bild-OBEN-LINKS-Ecke und Weltgröße des Bildes (Land-Ausdehnung).</summary>
        public double OriginX, OriginZ, LandWidth = 43008, LandHeight = 36864;
        public bool FlipX = false;
        public bool FlipY = false;
        public bool ShowGrid = true;
        public double GridSpacing = 1024;

        public event Action<MapMarker> MarkerClicked;
        public event Action<Vector3> MapClicked;

        double _scale = 0.01, _panX, _panY;
        bool _dragging;
        Point _lastMouse;
        MapMarker _hover;

        public MapView()
        {
            Focusable = true;
            Cursor = Cursors.Arrow;
            ClipToBounds = true;
        }

        /// <summary>Island calibration from EditorContext (image origin + world span).</summary>
        public void SetIsland(int island)
        {
            var c = Services.EditorContext.Instance.CalibFor(island);
            OriginX = c.X0; OriginZ = c.Z0;
            LandWidth = c.W; LandHeight = c.H;
        }

        public void FitToLand()
        {
            if (ActualWidth < 10 || ActualHeight < 10) return;
            _scale = Math.Min(ActualWidth / LandWidth, ActualHeight / LandHeight) * 0.96;
            _panX = (ActualWidth - LandWidth * _scale) / 2;
            _panY = (ActualHeight - LandHeight * _scale) / 2;
            InvalidateVisual();
        }

        public void FitToContents()
        {
            if (Markers.Count == 0) { FitToLand(); return; }
            double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;
            foreach (var m in Markers)
            {
                minX = Math.Min(minX, m.World.X); maxX = Math.Max(maxX, m.World.X);
                minZ = Math.Min(minZ, m.World.Z); maxZ = Math.Max(maxZ, m.World.Z);
            }
            double w = Math.Max(maxX - minX, 500), h = Math.Max(maxZ - minZ, 500);
            if (ActualWidth < 10 || ActualHeight < 10) return;
            _scale = Math.Min(ActualWidth / (w * 2.2), ActualHeight / (h * 2.2));
            var c = WorldToScreen(new Vector3((float)((minX + maxX) / 2), 0, (float)((minZ + maxZ) / 2)));
            _panX += ActualWidth / 2 - c.X;
            _panY += ActualHeight / 2 - c.Y;
            InvalidateVisual();
        }

        public void SetMap(ImageSource src)
        {
            Map = src;
            FitToLand();
        }

        public Point WorldToScreen(Vector3 w)
        {
            double wx = w.X - OriginX;
            if (FlipX) wx = LandWidth - wx;
            double wz = FlipY ? (OriginZ + LandHeight) - w.Z : w.Z - OriginZ;
            return new Point(wx * _scale + _panX, wz * _scale + _panY);
        }

        public Vector3 ScreenToWorld(Point p)
        {
            double wx = (p.X - _panX) / _scale;
            if (FlipX) wx = LandWidth - wx;
            wx += OriginX;
            double wz = FlipY ? OriginZ + LandHeight - (p.Y - _panY) / _scale : (p.Y - _panY) / _scale + OriginZ;
            return new Vector3((float)wx, 0, (float)wz);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            var pos = e.GetPosition(this);
            double factor = e.Delta > 0 ? 1.18 : 1 / 1.18;
            double ns = Math.Clamp(_scale * factor, 0.0005, 2.0);
            factor = ns / _scale;
            _panX = pos.X - (pos.X - _panX) * factor;
            _panY = pos.Y - (pos.Y - _panY) * factor;
            _scale = ns;
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Right)
            {
                _dragging = true;
                _lastMouse = e.GetPosition(this);
                CaptureMouse();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var pos = e.GetPosition(this);
            if (_dragging)
            {
                _panX += pos.X - _lastMouse.X;
                _panY += pos.Y - _lastMouse.Y;
                _lastMouse = pos;
                InvalidateVisual();
                return;
            }
            var m = HitTest(pos);
            if (!ReferenceEquals(m, _hover)) { _hover = m; InvalidateVisual(); }
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            var pos = e.GetPosition(this);
            if ((pos - _lastMouse).Length < 3 && e.ChangedButton == MouseButton.Left)
            {
                var m = HitTest(pos);
                if (m != null) MarkerClicked?.Invoke(m);
                else MapClicked?.Invoke(ScreenToWorld(pos));
            }
        }

        MapMarker HitTest(Point p)
        {
            MapMarker best = null;
            double bestD = 12;
            foreach (var m in Markers)
            {
                var s = WorldToScreen(m.World);
                double d = (s - p).Length;
                if (d < bestD + m.Size * 0.5) { bestD = d; best = m; }
            }
            return best;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x0A, 0x0C, 0x0F)), null, new Rect(0, 0, ActualWidth, ActualHeight));

            if (Map != null)
            {
                var tl = WorldToScreen(new Vector3((float)OriginX, 0, (float)OriginZ));
                var br = WorldToScreen(new Vector3((float)(OriginX + LandWidth), 0, (float)(OriginZ + LandHeight)));
                var rect = new Rect(tl, br);
                dc.DrawImage(Map, rect);
                dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 0x37, 0xDD, 0xF5)), 1), rect);
            }

            if (ShowGrid && _scale * GridSpacing > 8)
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(40, 0xFF, 0xFF, 0xFF)), 1);
                for (double x = Math.Ceiling(OriginX / GridSpacing) * GridSpacing; x <= OriginX + LandWidth; x += GridSpacing)
                    dc.DrawLine(pen, WorldToScreen(new Vector3((float)x, 0, (float)OriginZ)), WorldToScreen(new Vector3((float)x, 0, (float)(OriginZ + LandHeight))));
                for (double z = Math.Ceiling(OriginZ / GridSpacing) * GridSpacing; z <= OriginZ + LandHeight; z += GridSpacing)
                    dc.DrawLine(pen, WorldToScreen(new Vector3((float)OriginX, 0, (float)z)), WorldToScreen(new Vector3((float)(OriginX + LandWidth), 0, (float)z)));
            }

            foreach (var l in Lines)
            {
                var pen = new Pen(l.Stroke, l.Thickness) { LineJoin = PenLineJoin.Round };
                dc.DrawLine(pen, WorldToScreen(l.From), WorldToScreen(l.To));
            }

            var tf = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            foreach (var m in Markers)
            {
                var s = WorldToScreen(m.World);
                double r = m.Size / 2 + (ReferenceEquals(m, _hover) ? 2 : 0);
                dc.DrawEllipse(m.Fill, new Pen(Brushes.Black, 1.4), s, r, r);
                if (m.Selected)
                    dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromRgb(0x37, 0xDD, 0xF5)), 2), s, r + 4, r + 4);
                if (!string.IsNullOrEmpty(m.Label) && _scale > 0.004)
                {
                    var ft = new FormattedText(m.Label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, 11,
                        Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                    ft.TextAlignment = TextAlignment.Center;
                    dc.DrawText(ft, new Point(s.X - ft.Width / 2, s.Y + r + 3));
                }
            }
        }
    }
}
