using System;
using System.Threading;
using System.Windows;

namespace VolumeIsland
{
    public partial class App : Application
    {
        private Mutex _singleInstanceMutex;
        private MainWindow _mainWindow;
        private EventWaitHandle _menuEvent;
        private RegisteredWaitHandle _menuWait;

        protected override void OnStartup(StartupEventArgs e)
        {
            if (Array.IndexOf(e.Args, "--preview") >= 0)
            {
                base.OnStartup(e);
                _mainWindow = new MainWindow(preview: true);
                _mainWindow.Show();
                return;
            }

            _menuEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "VolumeIsland_ShowMenu");
            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "VolumeIsland_SingleInstance_Mutex", out createdNew);
            if (!createdNew)
            {
                _menuEvent.Set();
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                Shutdown();
                return;
            }

            base.OnStartup(e);
            _mainWindow = new MainWindow();
            _mainWindow.Show();
            _menuWait = ThreadPool.RegisterWaitForSingleObject(_menuEvent, (state, timedOut) =>
                Dispatcher.BeginInvoke(new Action(_mainWindow.ShowMenu)), null, Timeout.Infinite, false);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_menuWait != null) _menuWait.Unregister(null);
            if (_menuEvent != null) _menuEvent.Dispose();
            if (_singleInstanceMutex != null)
            {
                _singleInstanceMutex.ReleaseMutex();
                _singleInstanceMutex.Dispose();
            }
            base.OnExit(e);
        }
    }
}
