using System.Windows;
using System.Windows.Controls;
using TDU2Editor.Services;

namespace TDU2Editor
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();

            var ctx = EditorContext.Instance;
            ctx.StatusChanged += msg => Dispatcher.Invoke(() => StatusLine.Text = msg);
            ctx.BusyChanged += (busy, msg) => Dispatcher.Invoke(() =>
            {
                StatusDot.Fill = (System.Windows.Media.Brush)FindResource(busy ? "Warn" : "Ok");
                StatusText.Text = msg;
            });

            NavRaces.Checked += (_, _) => ShowPage(PageRaces);
            NavSpots.Checked += (_, _) => ShowPage(PageSpots);
            NavSettings.Checked += (_, _) => ShowPage(PageSettings);

            Loaded += async (_, _) =>
            {
                BnkPathText.Text = ctx.BnkDir ?? "No Bnk folder found";
                StatusLine.Text = "Loaded: " + (ctx.BnkDir ?? "?");
                await ctx.EnsureCatalogAsync();
                await PageRaces.OnCatalogReadyAsync();
                await PageSpots.OnLoadAsync();
            };
            Closing += (_, _) => { ctx.SaveSettings(); };
        }

        void ShowPage(FrameworkElement page)
        {
            PageRaces.Visibility = Visibility.Collapsed;
            PageSpots.Visibility = Visibility.Collapsed;
            PageSettings.Visibility = Visibility.Collapsed;
            page.Visibility = Visibility.Visible;
        }
    }
}
