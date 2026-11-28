using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using TDU2Editor.Services;

namespace TDU2Editor.Pages
{
    public partial class SettingsPage : UserControl
    {
        readonly EditorContext _ctx = EditorContext.Instance;

        public SettingsPage()
        {
            InitializeComponent();
            Loaded += (_, _) => BnkBox.Text = _ctx.BnkDir ?? "";
            PathInfo.Text = BnkLocator.IsBnk(_ctx.BnkDir) ? "valid" : "not found";
        }

        void BrowseClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog { Title = "Select Bnk folder" };
            if (dlg.ShowDialog() == true)
                BnkBox.Text = dlg.FolderName;
        }

        async void ApplyClick(object sender, RoutedEventArgs e)
        {
            string dir = BnkBox.Text.Trim();
            if (!BnkLocator.IsBnk(dir))
            {
                PathInfo.Text = "Invalid path";
                return;
            }
            _ctx.SetBnkDir(dir);
            PathInfo.Text = "Loading …";
            await _ctx.ReloadCatalogAsync();
            PathInfo.Text = "OK. " + _ctx.Ige2Names.Count + " ig2 files";
        }
    }
}
