using Microsoft.UI.Xaml;
using System;
using Microsoft.Windows.AppLifecycle;
using System.Linq;
using Windows.ApplicationModel.Activation;
using Windows.Storage;

namespace Skrib
{
    // Application entry point. Handles single-instance redirection and file activation (.txt / .md).
    public partial class App : Application
    {
        private Window? _window;

        public App()
        {
            InitializeComponent();
        }

        // Invoked when the application is launched (including via .txt / .md file association).
        protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            try
            {
                // Register (or find) the main instance so a second launch redirects instead of opening a new window.
                var mainInstance = AppInstance.FindOrRegisterForKey("SkribMain");
                var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();

                if (!mainInstance.IsCurrent)
                {
                    // Forward the path ourselves: a relative argument ("Skrib.exe notes.md")
                    // is only meaningful against this process's working directory, which the
                    // redirected activation does not carry. Absolute here, it opens the same
                    // document from the running instance.
                    var ownPath = CommandLineHelper.ToAbsolutePath(
                        GetPathFromArgs(activatedArgs) ?? GetPathFromProcessCommandLine());
                    if (ownPath != null)
                    {
                        LaunchHandoff.Write(ownPath);
                    }

                    // Redirect this activation to the running instance, then exit.
                    // Kill is deliberate: Application.Current.Exit() is unreliable before
                    // any window exists in this process, and the activation was already
                    // handed to the main instance.
                    await mainInstance.RedirectActivationToAsync(activatedArgs);
                    System.Diagnostics.Process.GetCurrentProcess().Kill();
                    return;
                }

                mainInstance.Activated += OnAppActivated;

                var window = new MainWindow();
                _window = window;
                window.Activate();

                string[] launchArgs = activatedArgs.Kind == ExtendedActivationKind.Launch
                    && activatedArgs.Data is ILaunchActivatedEventArgs launchPayload
                    ? CommandLineHelper.Split(launchPayload.Arguments).ToArray()
                    : Array.Empty<string>();
                bool offerBackup = BackupFile.WantsOffer(launchArgs)
                    || BackupFile.WantsOffer(Environment.GetCommandLineArgs()[1..]);

                var fileToOpen = GetFileFromArgs(activatedArgs);
                if (fileToOpen != null)
                {
                    await window.OpenFileFromStorageFileAsync(fileToOpen);
                    if (offerBackup) await window.OfferBackupRestoreAsync();
                    return;
                }

                // Command line: "Skrib.exe notes.md" or a shortcut carrying a path.
                // The activation arguments cover a packaged launch; the process command
                // line covers an unpackaged (Project profile) launch.
                var pathToOpen = GetPathFromArgs(activatedArgs) ?? GetPathFromProcessCommandLine();
                if (pathToOpen != null)
                {
                    await window.OpenFileFromPathAsync(pathToOpen);
                    if (offerBackup) await window.OfferBackupRestoreAsync();
                }
            }
            catch (Exception ex)
            {
                // async void: an unobserved exception would crash the app with no trace.
                System.Diagnostics.Debug.Write($"Error launching Skrib: {ex.Message}");
            }
        }

        // Handles activations redirected from a second instance (e.g. double-click on a file
        // while running, or "Skrib.exe notes.md" from a terminal).
        private void OnAppActivated(object? sender, AppActivationArguments args)
        {
            if (_window is not MainWindow mainWindow) return;

            var file = GetFileFromArgs(args);
            // The handoff wins over the payload: the launching process resolved the path
            // against its own working directory, while the payload can only carry the raw
            // argument ("notes.md"), which would resolve against ours instead.
            var path = file == null ? LaunchHandoff.Take() ?? GetPathFromArgs(args) : null;
            if (file == null && path == null)
            {
                return;
            }

            // Switch back to the UI thread before touching the window.
            _window.DispatcherQueue.TryEnqueue(async () =>
            {
                try
                {
                    if (file != null) await mainWindow.OpenFileFromStorageFileAsync(file);
                    else await mainWindow.OpenFileFromPathAsync(path!);
                }
                catch (Exception ex)
                {
                    // async void lambda: log instead of crashing on an unobserved failure.
                    System.Diagnostics.Debug.Write($"Error opening activated file: {ex.Message}");
                }
            });
        }

        // Extracts the first storage file from file activation args, if any.
        private static StorageFile? GetFileFromArgs(AppActivationArguments args)
        {
            if (args.Kind == ExtendedActivationKind.File
                && args.Data is IFileActivatedEventArgs fileArgs)
            {
                return fileArgs.Files.OfType<StorageFile>().FirstOrDefault();
            }
            return null;
        }

        // Deliberately outside any open path: only a launch that asks for it (see
        // BackupFile.OfferRestoreFlag) offers a backup, never a normal open, which would
        // turn every launch into a dialog.
        // Extracts a supported file path from a launch activation's arguments.
        private static string? GetPathFromArgs(AppActivationArguments args)
        {
            if (args.Kind == ExtendedActivationKind.Launch
                && args.Data is ILaunchActivatedEventArgs launchArgs)
            {
                return CommandLineHelper.FindFilePath(CommandLineHelper.Split(launchArgs.Arguments));
            }
            return null;
        }

        // Falls back to the process command line, which is what an unpackaged launch carries.
        private static string? GetPathFromProcessCommandLine()
        {
            try
            {
                return CommandLineHelper.FindFilePath(Environment.GetCommandLineArgs()[1..]);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.Write($"Error reading the command line: {ex.Message}");
                return null;
            }
        }
    }
}