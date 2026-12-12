using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Shortcut.Setup.Services;

namespace Shortcut.Setup.Views;

public partial class SetupWindow : Window
{
    private readonly InstallerEngine _engine = new();
    private readonly bool _isUninstallMode;
    private readonly bool _isDark;
    private string _lang = "en";
    private int _step; // 0=Welcome, 1=License, 2=Options, 3=Installing, 4=Complete
    private string? _installedExePath;
    private bool _installSucceeded;
    private bool _uninstallDone;

    public SetupWindow(bool isUninstallMode, bool isDark)
    {
        InitializeComponent();
        _isUninstallMode = isUninstallMode;
        _isDark = isDark;

        SourceInitialized += (_, _) => SetupDwmHelper.ApplyFluentChrome(this, _isDark);

        TxtLicenseBody.Text = InstallerEngine.MitLicenseText;
        TxtInstallDir.Text = SetupOptions.GetDefaultInstallDirectory();

        LanguageCombo.ItemsSource = SetupLocalization.Languages;
        LanguageCombo.SelectedIndex = 0;

        ApplyLocalizedText();

        if (_isUninstallMode)
        {
            StepsRail.Visibility = Visibility.Collapsed;
            ShowUninstallView();
        }
        else
        {
            GoToStep(0);
        }
    }

    private void ApplyLocalizedText()
    {
        string L(string key) => SetupLocalization.Get(_lang, key);

        Title = L("WindowTitle");
        SidebarSubtitle.Text = L("Subtitle");

        StepText0.Text = L("Step_Welcome");
        StepText1.Text = L("Step_License");
        StepText2.Text = L("Step_Options");
        StepText3.Text = L("Step_Install");
        StepText4.Text = L("Step_Complete");

        TxtWelcomeTitle.Text = L("Welcome_Title");
        TxtWelcomeDesc.Text = L("Welcome_Desc");
        TxtFeature1.Text = L("Welcome_Feature1");
        TxtFeature2.Text = L("Welcome_Feature2");
        TxtFeature3.Text = L("Welcome_Feature3");
        TxtWelcomeLangLabel.Text = L("Welcome_LanguageLabel");

        TxtLicenseTitle.Text = L("License_Title");
        TxtLicenseDesc.Text = L("License_Desc");
        ChkAcceptLicense.Content = L("License_Accept");

        TxtOptionsTitle.Text = L("Options_Title");
        TxtOptionsDesc.Text = L("Options_Desc");
        TxtFolderLabel.Text = L("Options_FolderLabel");
        BtnBrowse.Content = L("Options_Browse");
        TxtOptStartupTitle.Text = L("Options_Startup_Title");
        TxtOptStartupDesc.Text = L("Options_Startup_Desc");
        TxtOptDesktopTitle.Text = L("Options_Desktop_Title");
        TxtOptDesktopDesc.Text = L("Options_Desktop_Desc");
        TxtOptStartMenuTitle.Text = L("Options_StartMenu_Title");
        TxtOptStartMenuDesc.Text = L("Options_StartMenu_Desc");
        TxtOptAppsTitle.Text = L("Options_InstalledApps_Title");
        TxtOptAppsDesc.Text = L("Options_InstalledApps_Desc");

        TxtInstallingTitle.Text = L("Installing_Title");
        TxtInstallingDesc.Text = L("Installing_Desc");

        TxtLaunchNow.Text = L("Complete_LaunchNow");

        TxtUninstallTitle.Text = L("Uninstall_Title");
        TxtUninstallDesc.Text = L("Uninstall_Desc");
        TxtUninstallRemoveData.Text = L("Uninstall_RemoveData");

        UpdateButtonsForCurrentState();
    }

    private void GoToStep(int step)
    {
        _step = step;
        PageWelcome.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageLicense.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageOptions.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageInstalling.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;
        PageComplete.Visibility = step == 4 ? Visibility.Visible : Visibility.Collapsed;
        PageUninstall.Visibility = Visibility.Collapsed;

        UpdateStepperVisuals();
        UpdateButtonsForCurrentState();
    }

    private void ShowUninstallView()
    {
        PageWelcome.Visibility = Visibility.Collapsed;
        PageLicense.Visibility = Visibility.Collapsed;
        PageOptions.Visibility = Visibility.Collapsed;
        PageInstalling.Visibility = Visibility.Collapsed;
        PageComplete.Visibility = Visibility.Collapsed;
        PageUninstall.Visibility = Visibility.Visible;

        BtnPrimary.Style = (Style)FindResource("SetupDangerButtonStyle");
        UpdateButtonsForCurrentState();
    }

    private void UpdateStepperVisuals()
    {
        var rows = new[] { StepRow0, StepRow1, StepRow2, StepRow3, StepRow4 };
        var badges = new[] { StepBadge0, StepBadge1, StepBadge2, StepBadge3, StepBadge4 };
        var nums = new[] { StepNum0, StepNum1, StepNum2, StepNum3, StepNum4 };
        var labels = new[] { StepText0, StepText1, StepText2, StepText3, StepText4 };

        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var accentSubtle = (System.Windows.Media.Brush)FindResource("AccentSubtleBrush");
        var textPrimary = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var textSecondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        var textOnAccent = (System.Windows.Media.Brush)FindResource("TextOnAccentBrush");
        var controlFill = (System.Windows.Media.Brush)FindResource("ControlFillBrush");

        for (int i = 0; i < 5; i++)
        {
            if (i < _step)
            {
                rows[i].Background = System.Windows.Media.Brushes.Transparent;
                badges[i].Background = accentSubtle;
                nums[i].Text = "✓";
                nums[i].Foreground = accent;
                labels[i].Foreground = textSecondary;
                labels[i].FontWeight = FontWeights.Normal;
            }
            else if (i == _step)
            {
                rows[i].Background = accentSubtle;
                badges[i].Background = accent;
                nums[i].Text = (i + 1).ToString();
                nums[i].Foreground = textOnAccent;
                labels[i].Foreground = textPrimary;
                labels[i].FontWeight = FontWeights.SemiBold;
            }
            else
            {
                rows[i].Background = System.Windows.Media.Brushes.Transparent;
                badges[i].Background = controlFill;
                nums[i].Text = (i + 1).ToString();
                nums[i].Foreground = textSecondary;
                labels[i].Foreground = textSecondary;
                labels[i].FontWeight = FontWeights.Normal;
            }
        }
    }

    private void UpdateButtonsForCurrentState()
    {
        string L(string key) => SetupLocalization.Get(_lang, key);

        if (_isUninstallMode)
        {
            BtnSecondary.Visibility = _uninstallDone ? Visibility.Collapsed : Visibility.Visible;
            BtnSecondary.Content = L("Btn_Cancel");
            BtnPrimary.Content = _uninstallDone ? L("Btn_Close") : L("Uninstall_Button");
            BtnPrimary.IsEnabled = true;
            return;
        }

        switch (_step)
        {
            case 0:
                BtnSecondary.Visibility = Visibility.Visible;
                BtnSecondary.Content = L("Btn_Cancel");
                BtnPrimary.Content = L("Btn_Next");
                BtnPrimary.IsEnabled = true;
                break;

            case 1:
                BtnSecondary.Visibility = Visibility.Visible;
                BtnSecondary.Content = L("Btn_Back");
                BtnPrimary.Content = L("Btn_Next");
                BtnPrimary.IsEnabled = ChkAcceptLicense.IsChecked == true;
                break;

            case 2:
                BtnSecondary.Visibility = Visibility.Visible;
                BtnSecondary.Content = L("Btn_Back");
                BtnPrimary.Content = L("Btn_Install");
                var check = InstallerEngine.ValidateInstallDirectory(TxtInstallDir.Text);
                BtnPrimary.IsEnabled = check.IsValid;
                break;

            case 3:
                BtnSecondary.Visibility = Visibility.Collapsed;
                BtnPrimary.Content = L("Btn_Install");
                BtnPrimary.IsEnabled = false;
                break;

            case 4:
                BtnSecondary.Visibility = Visibility.Collapsed;
                BtnPrimary.Content = _installSucceeded ? L("Btn_Finish") : L("Btn_Close");
                BtnPrimary.IsEnabled = true;
                break;
        }
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LanguageCombo.SelectedItem is SetupLanguageOption opt)
        {
            _lang = opt.Code;
            ApplyLocalizedText();
        }
    }

    private void OnLicenseCheckChanged(object sender, RoutedEventArgs e)
    {
        UpdateButtonsForCurrentState();
    }

    private void OnInstallDirTextChanged(object sender, TextChangedEventArgs e)
    {
        var check = InstallerEngine.ValidateInstallDirectory(TxtInstallDir.Text);
        if (!check.IsValid)
        {
            TxtPathError.Text = check.ErrorMessage;
            TxtPathError.Visibility = Visibility.Visible;
        }
        else
        {
            TxtPathError.Visibility = Visibility.Collapsed;
        }

        if (_step == 2)
        {
            BtnPrimary.IsEnabled = check.IsValid;
        }
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        using var dlg = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = SetupLocalization.Get(_lang, "Options_FolderLabel"),
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(TxtInstallDir.Text) ? TxtInstallDir.Text : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };

        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
        {
            string selected = dlg.SelectedPath;
            if (!selected.EndsWith("Shortcut", StringComparison.OrdinalIgnoreCase))
            {
                selected = Path.Combine(selected, "Shortcut");
            }
            TxtInstallDir.Text = selected;
        }
    }

    private void OnSecondaryClick(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode || _step == 0)
        {
            Close();
            return;
        }

        if (_step is 1 or 2)
        {
            GoToStep(_step - 1);
        }
    }

    private async void OnPrimaryClick(object sender, RoutedEventArgs e)
    {
        if (_isUninstallMode)
        {
            if (_uninstallDone)
            {
                Close();
                return;
            }
            await RunUninstallAsync();
            return;
        }

        switch (_step)
        {
            case 0:
                GoToStep(1);
                break;

            case 1:
                if (ChkAcceptLicense.IsChecked == true) GoToStep(2);
                break;

            case 2:
                await RunInstallAsync();
                break;

            case 4:
                if (_installSucceeded && ChkLaunchNow.IsChecked == true && !string.IsNullOrWhiteSpace(_installedExePath) && File.Exists(_installedExePath))
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(_installedExePath) { UseShellExecute = true });
                    }
                    catch { }
                }
                Close();
                break;
        }
    }

    private async Task RunInstallAsync()
    {
        GoToStep(3);
        var options = new SetupOptions
        {
            InstallDirectory = TxtInstallDir.Text.Trim(),
            StartWithWindows = ChkStartup.IsChecked == true,
            CreateDesktopShortcut = ChkDesktop.IsChecked == true,
            CreateStartMenuShortcut = ChkStartMenu.IsChecked == true,
            RegisterInInstalledApps = ChkInstalledApps.IsChecked == true,
            Language = _lang
        };

        var progress = new Progress<(int Percent, string StatusKey)>(p =>
        {
            TxtProgressStatus.Text = SetupLocalization.Get(_lang, p.StatusKey);
            TxtProgressPercent.Text = $"{p.Percent}%";
            if (ProgressFill.Parent is FrameworkElement track && track.ActualWidth > 0)
            {
                ProgressFill.Width = track.ActualWidth * (Math.Clamp(p.Percent, 0, 100) / 100.0);
            }
        });

        var result = await _engine.InstallAsync(options, progress);
        _installSucceeded = result.Success;
        _installedExePath = result.InstalledExePath;

        if (result.Success)
        {
            CompleteIconGlyph.Text = "\uE73E";
            CompleteIconGlyph.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
            TxtCompleteTitle.Text = SetupLocalization.Get(_lang, "Complete_Title");
            TxtCompleteDesc.Text = SetupLocalization.Get(_lang, "Complete_Desc");
            LaunchNowCard.Visibility = Visibility.Visible;
        }
        else
        {
            CompleteIconGlyph.Text = "\uE783";
            CompleteIconGlyph.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
            TxtCompleteTitle.Text = SetupLocalization.Get(_lang, "Complete_ErrorTitle");
            TxtCompleteDesc.Text = result.ErrorMessage ?? "Unknown installation error.";
            LaunchNowCard.Visibility = Visibility.Collapsed;
        }

        GoToStep(4);
    }

    private async Task RunUninstallAsync()
    {
        BtnPrimary.IsEnabled = false;
        BtnSecondary.IsEnabled = false;
        UninstallOptionCard.IsEnabled = false;
        UninstallProgressCard.Visibility = Visibility.Visible;

        bool removeData = ChkRemoveUserData.IsChecked == true;
        var progress = new Progress<(int Percent, string StatusKey)>(p =>
        {
            TxtUninstallStatus.Text = SetupLocalization.Get(_lang, p.StatusKey);
        });

        var res = await _engine.UninstallAsync(null, removeData, progress);
        _uninstallDone = true;
        TxtUninstallStatus.Text = res.Success
            ? SetupLocalization.Get(_lang, "Uninstall_Done")
            : (res.ErrorMessage ?? "Uninstall failed.");

        BtnPrimary.Style = (Style)FindResource("SetupAccentButtonStyle");
        UpdateButtonsForCurrentState();
    }

    public async Task CapturePreviewScreenshotsAsync(string outDir)
    {
        Directory.CreateDirectory(outDir);
        _lang = "en";
        ApplyLocalizedText();

        // Capture Options step in Dark Mode (clean privacy-safe generic display path)
        TxtInstallDir.Text = @"C:\Users\User\AppData\Local\Programs\Shortcut";
        GoToStep(2);
        await Task.Delay(250);
        SaveVisual(Path.Combine(outDir, "setup-options.png"));

        // Capture License step in Dark Mode
        GoToStep(1);
        ChkAcceptLicense.IsChecked = true;
        await Task.Delay(200);
        SaveVisual(Path.Combine(outDir, "setup-license.png"));
    }

    private void SaveVisual(string path)
    {
        UpdateLayout();
        int w = Math.Max(1, (int)Math.Ceiling(ActualWidth));
        int h = Math.Max(1, (int)Math.Ceiling(ActualHeight));
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(this);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Open(path, FileMode.Create);
        enc.Save(fs);
    }
}
