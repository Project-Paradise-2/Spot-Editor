using System.IO;
using System.Windows;
using TDU2Editor.Services;

namespace TDU2Editor
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if (e.Args.Length > 0 && e.Args[0] == "--verify")
            {
                int rc = 1;
                try { rc = Verify.Run(e.Args); }
                catch (System.Exception ex) { File.WriteAllText(Verify.ReportPath, "EXCEPTION: " + ex); }
                Shutdown(rc);
                return;
            }
            var w = new MainWindow();
            MainWindow = w;
            w.Show();
        }
    }
}
