using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace GPU_T.Services.StressTest;

public sealed class RuntimeOption
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public bool IsProton { get; init; }
    public bool IsD7vkCapable { get; init; }
    public override string ToString() => Name;
}

public sealed class ApiOption
{
    public string DisplayName { get; init; } = "";
    public string BackendId { get; init; } = "";
    public bool IsExtended { get; init; }
    public bool IsDirectX { get; init; }
    public override string ToString() => DisplayName;
}

public sealed class TranslationOption
{
    public string DisplayName { get; init; } = "";
    public string BackendId { get; init; } = "";
    public bool RequiresD7vkProton { get; init; }
    public override string ToString() => DisplayName;
}

public static class StressTestLauncherService
{
    public static IReadOnlyList<ApiOption> GetApis(bool includeExtended)
    {
        var list = new List<ApiOption>
        {
            new() { DisplayName = "OpenGL", BackendId = "gl", IsExtended = false },
            new() { DisplayName = "Vulkan", BackendId = "vk", IsExtended = false },
            new() { DisplayName = "DX12", BackendId = "vkd3d_p", IsExtended = false, IsDirectX = true },
            new() { DisplayName = "DX11", BackendId = "dxvk_11", IsExtended = false, IsDirectX = true },
            new() { DisplayName = "DX9", BackendId = "dxvk_9", IsExtended = false, IsDirectX = true },
        };

        if (includeExtended)
        {
            list.AddRange(new[]
            {
                new ApiOption { DisplayName = "OpenGL ES", BackendId = "gles", IsExtended = true },
                new ApiOption { DisplayName = "Zink", BackendId = "zink", IsExtended = true },
                new ApiOption { DisplayName = "Zink ES", BackendId = "zink_es", IsExtended = true },
                new ApiOption { DisplayName = "OpenCL", BackendId = "cl", IsExtended = true },
                new ApiOption { DisplayName = "Mesa OpenCL", BackendId = "mesa_cl", IsExtended = true },
                new ApiOption { DisplayName = "CUDA", BackendId = "cuda", IsExtended = true },
                new ApiOption { DisplayName = "ROCm", BackendId = "rocm", IsExtended = true },
                new ApiOption { DisplayName = "oneAPI", BackendId = "oapi", IsExtended = true },
                new ApiOption { DisplayName = "DX7", BackendId = "dx7", IsExtended = true, IsDirectX = true },
            });
        }

        return list;
    }

    public static IReadOnlyList<TranslationOption> GetTranslationsForApi(string apiName) => apiName switch
    {
        "DX12" => new[]
        {
            new TranslationOption { DisplayName = "vkd3d-proton", BackendId = "vkd3d_p" },
            new TranslationOption { DisplayName = "vkd3d", BackendId = "vkd3d" }
        },
        "DX11" => new[]
        {
            new TranslationOption { DisplayName = "dxvk", BackendId = "dxvk_11" },
            new TranslationOption { DisplayName = "wd3d", BackendId = "wd3d_11" }
        },
        "DX9" => new[]
        {
            new TranslationOption { DisplayName = "dxvk", BackendId = "dxvk_9" },
            new TranslationOption { DisplayName = "wd3d", BackendId = "wd3d_9" }
        },
        "DX7" => new[]
        {
            new TranslationOption { DisplayName = "d7vk", BackendId = "dx7", RequiresD7vkProton = true },
            new TranslationOption { DisplayName = "wd3d", BackendId = "wd3d_7", RequiresD7vkProton = false }
        },
        _ => Array.Empty<TranslationOption>()
    };

    public static List<RuntimeOption> ScanRuntimes()
    {
        var results = new List<RuntimeOption>();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var protonRoots = new[]
        {
            Path.Combine(home, ".config", "heroic", "tools", "proton"),
            Path.Combine(home, ".steam", "root", "compatibilitytools.d"),
            Path.Combine(home, ".local", "share", "Steam", "compatibilitytools.d"),
            "/usr/share/steam/compatibilitytools.d"
        };

        foreach (var root in protonRoots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var dir in Directory.GetDirectories(root))
            {
                var protonScript = Path.Combine(dir, "proton");
                if (!File.Exists(protonScript)) continue;

                var name = Path.GetFileName(dir);
                var lower = name.ToLowerInvariant();
                bool isD7vk = lower.Contains("ge-proton") || lower.Contains("cachyos");
                results.Add(new RuntimeOption
                {
                    Name = isD7vk ? $"{name} (Proton / D7VK)" : $"{name} (Proton)",
                    Path = protonScript,
                    IsProton = true,
                    IsD7vkCapable = isD7vk
                });
            }
        }

        if (File.Exists("/usr/bin/wine"))
        {
            results.Add(new RuntimeOption
            {
                Name = "System Wine (/usr/bin/wine)",
                Path = "/usr/bin/wine",
                IsProton = false,
                IsD7vkCapable = false
            });
        }

        return results;
    }

    public static (bool IsSupported, string Message) CheckCapability(
        string backendId,
        bool hasVulkan,
        bool hasOpenCl,
        bool hasCuda,
        bool hasRocm,
        bool isIntel,
        bool isAmd)
    {
        switch (backendId)
        {
            case "vk":
            case "zink":
            case "zink_es":
            case "vkd3d_p":
            case "vkd3d":
            case "dxvk_11":
            case "dxvk_9":
            case "dx7":
                if (!hasVulkan)
                    return (false, "Selected GPU does not report Vulkan support.");
                return (true, "Ready.");

            case "cl":
            case "mesa_cl":
                if (!hasOpenCl)
                    return (false, "OpenCL is not available on the selected GPU.");
                return (true, "Ready.");

            case "cuda":
                if (!hasCuda && !File.Exists("/usr/lib/libcuda.so.1") && !File.Exists("/usr/lib64/libcuda.so.1"))
                    return (false, "CUDA runtime (libcuda.so.1) not detected.");
                return (true, "Ready.");

            case "rocm":
                if (!isAmd)
                    return (false, "ROCm requires an AMD GPU.");
                if (!hasRocm && !File.Exists("/opt/rocm/lib/libamdhip64.so"))
                    return (false, "ROCm HIP runtime (/opt/rocm/lib/libamdhip64.so) is not installed.");
                return (true, "Ready.");

            case "oapi":
                if (!isIntel)
                    return (false, "oneAPI Level Zero requires an Intel GPU.");
                if (!File.Exists("/usr/lib/libze_loader.so.1") && !File.Exists("/usr/lib/x86_64-linux-gnu/libze_loader.so.1"))
                    return (false, "oneAPI Level Zero loader (libze_loader.so.1) not found.");
                return (true, "Ready.");

            default:
                return (true, "Ready.");
        }
    }

    public static string? FindStressTestExecutable()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "GPU-T.StressTest"),
            Path.Combine(baseDir, "Stresstest", "GPU-T.StressTest"),
            "/home/try/GPU-T.Stresstest/bin/Release/net10.0/linux-x64/publish/GPU-T.StressTest",
            Path.Combine(Directory.GetCurrentDirectory(), "Stresstest", "GPU-T.Stresstest", "bin", "Release", "net10.0", "linux-x64", "publish", "GPU-T.StressTest")
        };

        return candidates.FirstOrDefault(File.Exists);
    }

    public static void Launch(string executablePath, string backendId, int deviceIndex, string? runtimePath, bool extended)
    {
        var psi = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false
        };

        psi.ArgumentList.Add("-b");
        psi.ArgumentList.Add(backendId);
        psi.ArgumentList.Add("--gpu");
        psi.ArgumentList.Add(deviceIndex.ToString());

        if (extended)
            psi.ArgumentList.Add("--extended");

        if (!string.IsNullOrWhiteSpace(runtimePath))
        {
            psi.ArgumentList.Add("--runtime");
            psi.ArgumentList.Add(Path.GetFileName(Path.GetDirectoryName(runtimePath) ?? runtimePath));
        }

        Process.Start(psi);
    }
}
