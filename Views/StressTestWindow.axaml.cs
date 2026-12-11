using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using GPU_T.Services.StressTest;
using GPU_T.ViewModels;

namespace GPU_T.Views;

public partial class StressTestWindow : Window
{
    private readonly MainWindowViewModel? _vm;
    private readonly List<RuntimeOption> _allRuntimes;

    public StressTestWindow()
    {
        InitializeComponent();
        _allRuntimes = StressTestLauncherService.ScanRuntimes();
    }

    public StressTestWindow(MainWindowViewModel vm) : this()
    {
        _vm = vm;
        GpuCombo.ItemsSource = vm.AvailableGpus;
        GpuCombo.SelectedItem = vm.SelectedGpu ?? vm.AvailableGpus.FirstOrDefault();
        RefreshApis();
    }

    private void RefreshApis()
    {
        bool extended = ExtendedCheck.IsChecked == true;
        var prev = (ApiCombo.SelectedItem as ApiOption)?.DisplayName;
        var apis = StressTestLauncherService.GetApis(extended);
        ApiCombo.ItemsSource = apis;
        ApiCombo.SelectedItem = apis.FirstOrDefault(a => a.DisplayName == prev) ?? apis.FirstOrDefault();
        UpdateDirectXPanels();
        ValidateState();
    }

    private void OnExtendedChanged(object? sender, RoutedEventArgs e) => RefreshApis();

    private void OnApiChanged(object? sender, SelectionChangedEventArgs e)
    {
        UpdateDirectXPanels();
        ValidateState();
    }

    private void OnTranslationChanged(object? sender, SelectionChangedEventArgs e)
    {
        RefreshRuntimesForTranslation();
        ValidateState();
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e) => ValidateState();

    private void UpdateDirectXPanels()
    {
        var api = ApiCombo.SelectedItem as ApiOption;
        bool isDx = api?.IsDirectX == true;
        TranslationPanel.IsVisible = isDx;
        RuntimePanel.IsVisible = isDx;

        if (isDx && api != null)
        {
            var translations = StressTestLauncherService.GetTranslationsForApi(api.DisplayName);
            TranslationCombo.ItemsSource = translations;
            TranslationCombo.SelectedIndex = 0;
            RefreshRuntimesForTranslation();
        }
    }

    private void RefreshRuntimesForTranslation()
    {
        var trans = TranslationCombo.SelectedItem as TranslationOption;
        var filtered = trans?.BackendId switch
        {
            "vkd3d_p" => _allRuntimes.Where(r => r.IsProton).ToList(),
            "vkd3d" => _allRuntimes.Where(r => !r.IsProton).ToList(),
            "dx7" => _allRuntimes.Where(r => r.IsD7vkCapable).ToList(),
            _ => _allRuntimes
        };

        RuntimeCombo.ItemsSource = filtered;
        RuntimeCombo.SelectedIndex = filtered.Count > 0 ? 0 : -1;
    }

    private void ValidateState()
    {
        var api = ApiCombo.SelectedItem as ApiOption;
        if (api == null)
        {
            SetStatus(false, "Select an API.");
            return;
        }

        string backendId = api.BackendId;
        if (api.IsDirectX && TranslationCombo.SelectedItem is TranslationOption trans)
        {
            backendId = trans.BackendId;
            if (RuntimeCombo.SelectedItem is not RuntimeOption)
            {
                string msg = trans.RequiresD7vkProton
                    ? "DX7 (d7vk) requires GE-Proton or Proton-CachyOS."
                    : "No Proton or Wine runtime found.";
                SetStatus(false, msg);
                return;
            }
        }

        var gpu = GpuCombo.SelectedItem as GpuListItem;
        string gpuName = gpu?.DisplayName ?? "";
        bool isIntel = gpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase);
        bool isAmd = gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase) || gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase);

        bool hasVulkan = _vm?.IsVulkanEnabled ?? true;
        bool hasOpenCl = _vm?.IsOpenClEnabled ?? true;
        bool hasCuda = _vm?.IsCudaEnabled ?? false;
        bool hasRocm = _vm?.IsRocmEnabled ?? false;

        var (ok, message) = StressTestLauncherService.CheckCapability(
            backendId, hasVulkan, hasOpenCl, hasCuda, hasRocm, isIntel, isAmd);

        if (ok && StressTestLauncherService.FindStressTestExecutable() == null)
        {
            SetStatus(false, "GPU-T.StressTest executable not found.");
            return;
        }

        SetStatus(ok, message);
    }

    private void SetStatus(bool ok, string message)
    {
        StatusText.Text = message;
        StatusText.Foreground = ok ? Brushes.ForestGreen : Brushes.IndianRed;
        StartButton.IsEnabled = ok;
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close();

    private void OnStartClick(object? sender, RoutedEventArgs e)
    {
        var exe = StressTestLauncherService.FindStressTestExecutable();
        var api = ApiCombo.SelectedItem as ApiOption;
        if (exe == null || api == null) return;

        string backendId = api.IsDirectX && TranslationCombo.SelectedItem is TranslationOption trans
            ? trans.BackendId
            : api.BackendId;

        string? runtimePath = api.IsDirectX && RuntimeCombo.SelectedItem is RuntimeOption rt
            ? rt.Path
            : null;

        var gpu = GpuCombo.SelectedItem as GpuListItem;
        string gpuSelector = !string.IsNullOrWhiteSpace(gpu?.DisplayName)
            ? gpu.DisplayName
            : Math.Max(0, GpuCombo.SelectedIndex).ToString();
        bool extended = ExtendedCheck.IsChecked == true;

        StressTestLauncherService.Launch(exe, backendId, gpuSelector, runtimePath, extended);
        Close();
    }
}
