using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using MouseKeyb;

namespace MouseKeyb.Tests;

/// <summary>
/// Integration tests for the system tray menu and settings window lifecycle.
/// </summary>
public class TrayMenuTests
{
    /// <summary>
    /// Verifies that:
    /// 1. With "Minimizar ao fechar" enabled, closing the window hides it (remains non-null but invisible), 
    ///    and clicking "Configurações" makes it visible again.
    /// 2. With "Minimizar ao fechar" disabled, closing the window actually closes it (reference becomes null), 
    ///    and clicking "Configurações" recreates and shows the window.
    /// Runs on an STA thread as required by WPF/WinForms.
    /// </summary>
    [Fact]
    public void ClickConfiguracoesMenu_ShouldHandleBothMinimizeAndCloseScenarios()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var app = System.Windows.Application.Current as App ?? new App();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                using var menu = app.CreateContextMenu();
                System.Windows.Forms.ToolStripItem? configItem = null;
                foreach (System.Windows.Forms.ToolStripItem item in menu.Items)
                {
                    if (item.Text == "Configurações")
                    {
                        configItem = item;
                        break;
                    }
                }

                Assert.NotNull(configItem);
                Assert.Null(app.MainWindow);

                // Scenario 1: Minimize to tray is ENABLED (Default)
                configItem.PerformClick();
                Assert.NotNull(app.MainWindow);
                Assert.True(app.MainWindow.IsVisible);

                var mainWindowInstance = app.MainWindow;
                mainWindowInstance.TrayMinimizeCheckBox.IsChecked = true;
                mainWindowInstance.Close();

                Assert.NotNull(app.MainWindow);
                Assert.False(app.MainWindow.IsVisible);

                configItem.PerformClick();
                Assert.NotNull(app.MainWindow);
                Assert.True(app.MainWindow.IsVisible);
                Assert.Same(mainWindowInstance, app.MainWindow);

                // Scenario 2: Minimize to tray is DISABLED
                mainWindowInstance.TrayMinimizeCheckBox.IsChecked = false;
                mainWindowInstance.Close();

                Assert.Null(app.MainWindow);

                configItem.PerformClick();
                Assert.NotNull(app.MainWindow);
                Assert.True(app.MainWindow.IsVisible);
                Assert.NotSame(mainWindowInstance, app.MainWindow);

                // Cleanup
                app.MainWindow.TrayMinimizeCheckBox.IsChecked = false;
                app.MainWindow.Close();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (exception != null)
        {
            throw exception;
        }
    }
}
