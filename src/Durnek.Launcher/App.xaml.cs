// Durnek Launcher
// Copyright (c) 2026 Durnek Technologies LLC
// SPDX-License-Identifier: AGPL-3.0-only OR LicenseRef-Durnek-Commercial
// See LICENSE and COMMERCIAL-LICENSE.md in the repository root.

using System.Windows;
using System.Windows.Threading;
using Durnek.Launcher.Core.Patching;

namespace Durnek.Launcher;

/// <summary>Application entry: tidies up after a self-update and catches unexpected errors.</summary>
public partial class App : Application
{
    /// <inheritdoc />
    protected override void OnStartup(StartupEventArgs e)
    {
        // A previous self-update leaves the old exe behind as .old; it can go now.
        SelfUpdater.CleanUpPreviousVersion();

        DispatcherUnhandledException += OnUnhandledException;
        base.OnStartup(e);
    }

    // Last line of defence: show what happened instead of disappearing.
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show($"Something went wrong:\n\n{e.Exception.Message}", "Launcher", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
