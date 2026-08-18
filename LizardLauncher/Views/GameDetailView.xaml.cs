using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using LizardLauncher.Localization;
using LizardLauncher.Models;
using LizardLauncher.Services;

namespace LizardLauncher.Views;

public partial class GameDetailView : System.Windows.Controls.UserControl
{
    public ILauncherShell? Shell { get; set; }

    private GameCandidate? _game;
    private const int LogTailMaxBytes = 384000;

    public GameDetailView()
    {
        InitializeComponent();
        CopyHooksCheck.IsChecked = true;
    }

    private static string GameDir(GameCandidate g) =>
        Path.GetDirectoryName(g.ExePath) ?? g.GameRoot;

    private static string SessionPathFor(GameCandidate g) =>
        Path.Combine(GameDir(g), "LizardSession.log");

    private static string HooksPathFor(GameCandidate g) =>
        Path.Combine(GameDir(g), "LizardHooks.txt");

    private string HooksPath => HooksPathFor(_game!);
    private string SessionLogPath => SessionPathFor(_game!);

    public void Configure(GameCandidate game)
    {
        _game = game;
        ApplyUiStrings();
        RefreshSummaryFields();
        RefreshLogs();
        ReloadConfigFromDisk(silent: true);
    }

    public void RefreshFromShell()
    {
        if (_game == null)
            return;

        var g = Shell?.Games.FirstOrDefault(x =>
            x.GameRoot.Equals(_game.GameRoot, StringComparison.OrdinalIgnoreCase));
        if (g != null)
            _game = g;
        RefreshSummaryFields();
    }

    public void ApplyUiStrings()
    {
        BackButton.Content = Ui.T("Btn.Back");
        InstallButton.Content = Ui.T("Btn.Install");
        UninstallButton.Content = Ui.T("Btn.Uninstall");
        LaunchGameButton.Content = Ui.T("Btn.LaunchGame");
        CopyHooksCheck.Content = Ui.T("Chk.CopyHooks");
        RemoveHooksCheck.Content = Ui.T("Chk.RemoveHooks");
        SummaryPathLabel.Text = Ui.T("Details.Folder");
        SummaryExeLabel.Text = Ui.T("Details.Exe");
        SummaryCompatLabel.Text = Ui.T("Details.Compat");
        InfoTab.Header = Ui.T("Tab.Info");
        ConfigTab.Header = Ui.T("Tab.Config");
        LogsTab.Header = Ui.T("Tab.Logs");
        RefreshLogsButton.Content = Ui.T("Btn.RefreshLogs");
        OpenLogFolderButton.Content = Ui.T("Btn.OpenGameFolder");
        SaveConfigButton.Content = Ui.T("Btn.SaveConfig");
        ReloadConfigButton.Content = Ui.T("Btn.ReloadConfig");
        FillExampleButton.Content = Ui.T("Btn.FillFromExample");
        if (_game != null)
        {
            LogPathText.Text = SessionPathFor(_game);
            ConfigPathText.Text = HooksPathFor(_game);
        }
    }

    private void RefreshSummaryFields()
    {
        if (_game is not { } g)
            return;

        GameTitleText.Text = g.Title;
        SummaryPathBox.Text = g.GameRoot;
        SummaryExeBox.Text = g.ExePath;
        SummaryCompatBox.Text =
            $"{g.CompatibilitySummary}\n{Ui.Format("Details.ProcessArch", g.Architecture)}\n{Ui.T("Details.Il2Cpp")}";
        InstallButton.IsEnabled = g.IsIl2Cpp;
        LaunchGameButton.IsEnabled =
            !string.IsNullOrWhiteSpace(g.ExePath) && File.Exists(g.ExePath);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Shell?.BackToList();

    private void LaunchGame_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } game)
            return;

        if (string.IsNullOrWhiteSpace(game.ExePath) || !File.Exists(game.ExePath))
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Msg.ExeMissing"), Ui.T("Msg.Error"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var workDir = Path.GetDirectoryName(game.ExePath);
            Process.Start(new ProcessStartInfo
            {
                FileName = game.ExePath,
                WorkingDirectory = string.IsNullOrEmpty(workDir) ? game.GameRoot : workDir,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.Format("Msg.LaunchError", ex.Message),
                Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null || _game is not { } game)
            return;

        if (!Shell.InstallService.CanInstall(game, out var err))
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), err, Ui.T("Msg.CannotInstall"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var hooksExample = Path.Combine(AppContext.BaseDirectory, "LizardHooks.txt.example");
        try
        {
            Shell.InstallService.Install(game, hooksExample, CopyHooksCheck.IsChecked == true);
            System.Windows.MessageBox.Show(Window.GetWindow(this),
                Ui.T("Msg.InstallDone"),
                Ui.T("Msg.InstallTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            var updated = CloneWithInstalled(game, true);
            Shell.ReplaceGame(updated);
            _game = updated;
            RefreshSummaryFields();
            ReloadConfigFromDisk(silent: true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.InstallError"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (Shell == null || _game is not { } game)
            return;

        var r = System.Windows.MessageBox.Show(Window.GetWindow(this),
            Ui.T("Msg.UninstallConfirm"),
            Ui.T("Msg.UninstallTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (r != MessageBoxResult.Yes)
            return;

        try
        {
            Shell.InstallService.Uninstall(game, RemoveHooksCheck.IsChecked == true);
            System.Windows.MessageBox.Show(Window.GetWindow(this),
                Ui.T("Msg.UninstallDone"),
                Ui.T("Msg.UninstallDoneTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            var updated = CloneWithInstalled(game, false);
            Shell.ReplaceGame(updated);
            _game = updated;
            RefreshSummaryFields();
            ReloadConfigFromDisk(silent: true);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static GameCandidate CloneWithInstalled(GameCandidate g, bool installed) =>
        new()
        {
            SourceKind = g.SourceKind,
            Title = g.Title,
            GameRoot = g.GameRoot,
            ExePath = g.ExePath,
            Architecture = g.Architecture,
            Is64Bit = g.Is64Bit,
            MetadataVersion = g.MetadataVersion,
            CompatibilitySummary = Il2CppMetadataReader.SummarizeCompatibility(g.MetadataVersion),
            IsIl2Cpp = g.IsIl2Cpp,
            MetadataPath = g.MetadataPath,
            LizardFilesPresent = installed
        };

    private void RefreshLogs_Click(object sender, RoutedEventArgs e) => RefreshLogs();

    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } game)
            return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = GameDir(game),
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshLogs()
    {
        LogPathText.Text = SessionLogPath;
        try
        {
            if (!File.Exists(SessionLogPath))
            {
                LogContentBox.Text = Ui.T("Log.Missing");
                return;
            }

            var fi = new FileInfo(SessionLogPath);
            if (fi.Length <= LogTailMaxBytes)
            {
                LogContentBox.Text = File.ReadAllText(SessionLogPath, Encoding.UTF8);
                return;
            }

            using var fs = fi.OpenRead();
            var len = (int)Math.Min(LogTailMaxBytes, fi.Length);
            fs.Seek(-len, SeekOrigin.End);
            var buf = new byte[len];
            var n = fs.Read(buf, 0, len);
            var text = Encoding.UTF8.GetString(buf, 0, n);
            LogContentBox.Text = Ui.T("Log.TruncatedHead") + "\n\n" + text;
        }
        catch (Exception ex)
        {
            LogContentBox.Text = Ui.Format("Log.ReadError", ex.Message);
        }
    }

    private void SaveConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            File.WriteAllText(HooksPath, ConfigEditorBox.Text, new UTF8Encoding(false));
            System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Msg.ConfigSaved"), Ui.T("Msg.ConfigSavedTitle"), MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ConfigSaveError"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ReloadConfig_Click(object sender, RoutedEventArgs e) => ReloadConfigFromDisk(silent: false);

    private void ReloadConfigFromDisk(bool silent)
    {
        try
        {
            if (!File.Exists(HooksPath))
            {
                ConfigEditorBox.Text = "";
                if (!silent)
                    System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Config.MissingFile"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                        MessageBoxImage.Information);
                return;
            }

            ConfigEditorBox.Text = File.ReadAllText(HooksPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            if (!silent)
                System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ConfigLoadError"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
        }
    }

    private void FillExample_Click(object sender, RoutedEventArgs e)
    {
        var example = Path.Combine(AppContext.BaseDirectory, "LizardHooks.txt.example");
        try
        {
            if (!File.Exists(example))
            {
                System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Msg.ExampleMissing"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            ConfigEditorBox.Text = File.ReadAllText(example, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
