using System;
using System.Threading;
using System.Windows;

namespace VolumeIsland
{
    public partial class App : Application
    {
        private Mutex _singleInstanceMutex;
        private MainWindow _mainWindow;

        protected override void OnStartup(StartupEventArgs e)
        {
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "VolumeIsland_SingleInstance_Mutex", out createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }

            base.OnStartup(e);
            _mainWindow = new MainWindow();
            _mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_singleInstanceMutex != null)
            {
                _singleInstanceMutex.ReleaseMutex();
                _singleInstanceMutex.Dispose();
            }
            base.OnExit(e);
        }
    }
}
