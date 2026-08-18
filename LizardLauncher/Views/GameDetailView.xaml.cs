using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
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

    private ObservableCollection<LizardHookConfigEntry>? _hookModels;
    private LizardHookConfigEntry? _hookBeingEdited;

    private bool _suppressHookRawUi;

    private bool _suppressSignatureCombo;

    private bool _suppressQuietLaunchPersist;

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
        SyncQuietLaunchCheckFromSettings();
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
        LaunchGameButton.Content = Ui.T("Btn.LaunchGame");
        CopyHooksCheck.Content = Ui.T("Chk.CopyHooks");
        RemoveHooksCheck.Content = Ui.T("Chk.RemoveHooks");
        QuietLaunchCheck.Content = Ui.T("Chk.QuietLaunch");
        CopyPathButton.Content = Ui.T("Btn.CopyPath");
        CopyPathButton.ToolTip = Ui.T("Btn.CopyPath.Tooltip");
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
        ConfigRawModeCheck.Content = Ui.T("Config.EditAsPlainText");
        HooksSelectHint.Text = Ui.T("Config.Hint.SelectHook");
        HookNativeCaptionLabel.Text = Ui.T("Config.Field.NativeSymbol");
        HookDisplayNameCaptionLabel.Text = Ui.T("Config.Field.DisplayName");
        HookSignatureCaptionLabel.Text = Ui.T("Config.Field.SignatureKind");
        HookParamCountCaptionLabel.Text = Ui.T("Config.Field.ParamCount");
        HookLogLineCaptionLabel.Text = Ui.T("Config.Field.LogLine");
        HookEnabledCheck.Content = Ui.T("Config.EnabledOnStartLabel");
        HookReturnCaptionLabel.Text = Ui.T("Config.Field.ReturnLiteral");
        HookReturnHintText.Text = Ui.T("Config.Field.ReturnHint");

        PopulateSignatureComboItems();

        if (_game != null)
        {
            LogPathText.Text = SessionPathFor(_game);
            ConfigPathText.Text = HooksPathFor(_game);
        }

        SyncHeroModButton();
    }

    private void PopulateSignatureComboItems()
    {
        _suppressSignatureCombo = true;
        try
        {
            HookSignatureCombo.Items.Clear();
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolMethod"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThisMethod"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThisScenes"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThis4"));
            HookSignatureCombo.Items.Add(Ui.T("Config.Sig.BoolThis5"));
        }
        finally
        {
            _suppressSignatureCombo = false;
        }

        if (_hookBeingEdited != null)
            PushModelIntoEditors(_hookBeingEdited);
        else if (HooksListBox.SelectedItem is LizardHookConfigEntry sel)
            PushModelIntoEditors(sel);
    }

    private void RefreshSummaryFields()
    {
        if (_game is not { } g)
            return;

        GameTitleText.Text = g.Title;
        ChipSource.Text = g.SourceDisplay;
        ChipArch.Text = g.Architecture;
        ChipMeta.Text = g.IsIl2Cpp
            ? $"{Ui.T("Col.Meta")} {g.MetadataVersionDisplay}"
            : $"{Ui.T("Col.Runtime")}: {g.RuntimeDisplay}";
        ChipMod.Text = $"{Ui.T("Col.Mod")}: {g.LizardInstalledDisplay}";
        ChipModBorder.Style = (System.Windows.Style)FindResource(g.LizardFilesPresent ? "Ui.BadgeAccent" : "Ui.Badge");
        SummaryPathBox.Text = g.GameRoot;
        SummaryExeBox.Text = g.ExePath;
        SummaryCompatBox.Text =
            $"{g.CompatibilitySummary}\n{Ui.Format("Details.ProcessArch", g.Architecture)}\n" +
            (g.IsIl2Cpp ? Ui.T("Details.Il2Cpp") : Ui.T("Details.RuntimeMono"));
        LaunchGameButton.IsEnabled =
            !string.IsNullOrWhiteSpace(g.ExePath) && File.Exists(g.ExePath);
        SyncHeroModButton();
    }

    private void SyncHeroModButton()
    {
        if (_game is not { } g)
            return;

        bool installed = g.LizardFilesPresent;
        HeroModButton.Content = installed ? Ui.T("Btn.Uninstall") : Ui.T("Btn.Install");
        HeroModButton.Style = (Style)FindResource(installed ? "Ui.Button.Danger" : "Ui.Button.Primary");
        HeroModButton.IsEnabled = installed
            ? true
            : Shell != null && Shell.InstallService.CanInstall(g, out _);
    }

    private void HeroModButton_Click(object sender, RoutedEventArgs e)
    {
        if (_game is not { } g)
            return;
        if (g.LizardFilesPresent)
            Uninstall_Click(sender, e);
        else
            Install_Click(sender, e);
    }

    private void SyncQuietLaunchCheckFromSettings()
    {
        _suppressQuietLaunchPersist = true;
        try
        {
            QuietLaunchCheck.IsChecked = LauncherSettingsStorage.LoadQuietLaunch();
        }
        finally
        {
            _suppressQuietLaunchPersist = false;
        }
    }

    private void QuietLaunchCheck_OnChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressQuietLaunchPersist)
            return;
        LauncherSettingsStorage.SaveQuietLaunch(QuietLaunchCheck.IsChecked == true);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => Shell?.BackToList();

    private void CopyPath_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SummaryPathBox.Text))
            return;
        try
        {
            System.Windows.Clipboard.SetText(SummaryPathBox.Text);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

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
            var quiet = QuietLaunchCheck.IsChecked == true;
            var psi = new ProcessStartInfo
            {
                FileName = game.ExePath,
                WorkingDirectory = string.IsNullOrEmpty(workDir) ? game.GameRoot : workDir,
            };
            if (quiet)
            {
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
                {
                    if (entry.Key is not string sk)
                        continue;
                    psi.Environment[sk] = entry.Value?.ToString() ?? "";
                }

                psi.Environment["LIZARD_QUIET_LAUNCH"] = "1";
            }
            else
            {
                psi.UseShellExecute = true;
            }

            Process.Start(psi);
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
            CompatibilitySummary = g.CompatibilitySummary,
            ScriptingKind = g.ScriptingKind,
            MetadataPath = g.MetadataPath,
            LizardFilesPresent = installed,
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
            string toWrite;
            if (ConfigRawModeCheck.IsChecked == true || _hookModels == null || _hookModels.Count == 0)
                toWrite = ConfigEditorBox.Text;
            else
            {
                ApplyEditorToModel(_hookBeingEdited);
                toWrite = LizardHooksConfigParser.Serialize(_hookModels);
            }

            File.WriteAllText(HooksPath, toWrite, new UTF8Encoding(false));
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
                _hookModels = null;
                HooksListBox.ItemsSource = null;
                _hookBeingEdited = null;
                ConfigEditorBox.Text = "";
                SetRawModeCheckOnly(true);
                ReflectHookEditorLayoutFromCheck();
                HookEditorPresence();

                if (!silent)
                    System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Config.MissingFile"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                        MessageBoxImage.Information);
                return;
            }

            ApplyHooksConfigFromDiskText(File.ReadAllText(HooksPath, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            if (!silent)
                System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.ConfigLoadError"), MessageBoxButton.OK,
                    MessageBoxImage.Warning);
        }
    }

    private void ApplyHooksConfigFromDiskText(string utf8Content)
    {
        var stripped = LizardHooksConfigParser.StripLeadingUtf8Bom(utf8Content);
        var hooks = LizardHooksConfigParser.Parse(stripped);
        if (hooks.Count > 0)
        {
            _hookModels = new ObservableCollection<LizardHookConfigEntry>(hooks);
            HooksListBox.ItemsSource = _hookModels;
            SetRawModeCheckOnly(false);
            ReflectHookEditorLayoutFromCheck();
            HooksListBox.SelectedIndex = 0;
            return;
        }

        _hookModels = null;
        HooksListBox.ItemsSource = null;
        ConfigEditorBox.Text = stripped;
        SetRawModeCheckOnly(true);
        ReflectHookEditorLayoutFromCheck();
        _hookBeingEdited = null;
        HookEditorPresence();
    }

    private void SetRawModeCheckOnly(bool plainTextEditing)
    {
        _suppressHookRawUi = true;
        try
        {
            ConfigRawModeCheck.IsChecked = plainTextEditing;
        }
        finally
        {
            _suppressHookRawUi = false;
        }
    }

    private void ReflectHookEditorLayoutFromCheck()
    {
        var raw = ConfigRawModeCheck.IsChecked == true;
        HooksVisualPanel.Visibility = raw ? Visibility.Collapsed : Visibility.Visible;
        ConfigEditorBox.Visibility = raw ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HooksListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyEditorToModel(_hookBeingEdited);
        _hookBeingEdited = HooksListBox.SelectedItem as LizardHookConfigEntry;
        HookEditorPresence();
    }

    private void HookSignatureCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSignatureCombo || _hookBeingEdited == null || HookSignatureCombo.SelectedIndex < 0)
            return;
        _hookBeingEdited.Signature = (LizardHookSignatureKind)HookSignatureCombo.SelectedIndex;
    }

    private void HookEditorPresence()
    {
        if (_hookBeingEdited == null)
        {
            HookEditorScroller.Visibility = Visibility.Collapsed;
            HooksSelectHint.Visibility = Visibility.Visible;
            return;
        }

        HooksSelectHint.Visibility = Visibility.Collapsed;
        HookEditorScroller.Visibility = Visibility.Visible;
        PushModelIntoEditors(_hookBeingEdited);
    }

    private void PushModelIntoEditors(LizardHookConfigEntry h)
    {
        HookDisplayNameBox.Text = h.DisplayName;
        HookEnabledCheck.IsChecked = h.EnabledOnStart;
        HookParamCountBox.Text = h.ParamCount.ToString(CultureInfo.InvariantCulture);
        HookReturnLiteralBox.Text = h.ReturnLiteral;
        HookLogLineBox.Text = h.LogLine;
        HookFullNameBox.Text = h.FullName;

        _suppressSignatureCombo = true;
        try
        {
            var idx = (int)h.Signature;
            var comboCount = HookSignatureCombo.Items.Count;
            HookSignatureCombo.SelectedIndex = idx >= 0 && idx < comboCount ? idx : -1;
        }
        finally
        {
            _suppressSignatureCombo = false;
        }
    }

    private void ApplyEditorToModel(LizardHookConfigEntry? h)
    {
        if (h == null)
            return;

        h.DisplayName = HookDisplayNameBox.Text ?? "";
        h.EnabledOnStart = HookEnabledCheck.IsChecked == true;
        if (int.TryParse(HookParamCountBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pc))
            h.ParamCount = Math.Clamp(pc, 0, 64);
        h.ReturnLiteral = string.IsNullOrWhiteSpace(HookReturnLiteralBox.Text)
            ? "false"
            : HookReturnLiteralBox.Text.Trim();
        h.LogLine = HookLogLineBox.Text ?? "";
        if (HookSignatureCombo.SelectedIndex >= 0)
            h.Signature = (LizardHookSignatureKind)HookSignatureCombo.SelectedIndex;
    }

    private void ConfigRawModeCheck_OnCheckedChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressHookRawUi)
            return;

        var raw = ConfigRawModeCheck.IsChecked == true;
        if (raw)
        {
            ApplyEditorToModel(_hookBeingEdited);
            if (_hookModels != null && _hookModels.Count > 0)
                ConfigEditorBox.Text = LizardHooksConfigParser.Serialize(_hookModels);
            ReflectHookEditorLayoutFromCheck();
            return;
        }

        var stripped = LizardHooksConfigParser.StripLeadingUtf8Bom(ConfigEditorBox.Text);
        var hooks = LizardHooksConfigParser.Parse(stripped);
        if (hooks.Count == 0)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), Ui.T("Config.ParsePlainFailed"), Ui.T("Msg.Error"), MessageBoxButton.OK,
                MessageBoxImage.Information);

            SetRawModeCheckOnly(true);
            ReflectHookEditorLayoutFromCheck();
            return;
        }

        _hookModels = new ObservableCollection<LizardHookConfigEntry>(hooks);
        HooksListBox.ItemsSource = _hookModels;
        _hookBeingEdited = null;
        ReflectHookEditorLayoutFromCheck();
        HooksListBox.SelectedIndex = 0;
        HookEditorPresence();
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

            ApplyHooksConfigFromDiskText(File.ReadAllText(example, Encoding.UTF8));
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(Window.GetWindow(this), ex.Message, Ui.T("Msg.Error"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
