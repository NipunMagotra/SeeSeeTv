using System.Windows;
using LibVLCSharp.Shared;

namespace CPPlusViewer
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Initialize native LibVLC binaries
            Core.Initialize();

            base.OnStartup(e);
        }
    }
}

