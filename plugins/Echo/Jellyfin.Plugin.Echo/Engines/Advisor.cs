using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Echo.Engines;

/// <summary>What Echo knows about the machine Jellyfin runs on.</summary>
/// <param name="Platform">The ready-made engine for it (linux-x64, linux-arm64, windows-x64), or null.</param>
/// <param name="Cores">Logical processors.</param>
/// <param name="RamGb">Memory Jellyfin can use, in GB.</param>
/// <param name="Avx2">Whether the processor has AVX2 (x64 only; the ready-made x64 engine needs it).</param>
/// <param name="Arm">Whether it is an ARM processor.</param>
/// <param name="Gpu">The graphics card the engine uses: its name, empty if none is usable, null if not checked.</param>
/// <param name="GpuHints">Graphics cards the system shows (vendor names), even if the engine can't use them.</param>
/// <param name="Os">linux, windows, macos or other.</param>
public sealed record Hardware(string? Platform, int Cores, double RamGb, bool Avx2, bool Arm, string? Gpu, IReadOnlyList<string> GpuHints, string Os = "linux");

/// <summary>A suggested set of settings, with the reasons and the time a 2-hour film should take.</summary>
public sealed class Advice
{
    /// <summary>Gets or sets how well this machine fits: great, good, slow or server (better use another machine).</summary>
    public string Level { get; set; } = "good";

    /// <summary>Gets or sets the engine.</summary>
    public string Engine { get; set; } = "bundled";

    /// <summary>Gets or sets the model.</summary>
    public string Model { get; set; } = "large-v3-turbo-q5_0";

    /// <summary>Gets or sets the speed.</summary>
    public string Speed { get; set; } = "balanced";

    /// <summary>Gets or sets the graphics card use.</summary>
    public string Gpu { get; set; } = "auto";

    /// <summary>Gets or sets the path of whisper-cli, when the advice is to use one installed on the system.</summary>
    public string WhisperPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the processor threads (0: half).</summary>
    public int Threads { get; set; }

    /// <summary>Gets or sets how many titles a night.</summary>
    public int MaxPerNight { get; set; } = 4;

    /// <summary>Gets or sets which titles the night work covers: recent or all.</summary>
    public string Scope { get; set; } = "recent";

    /// <summary>Gets or sets the shortest expected time for a 2-hour film, in minutes.</summary>
    public int MinutesLow { get; set; }

    /// <summary>Gets or sets the longest expected time for a 2-hour film, in minutes.</summary>
    public int MinutesHigh { get; set; }

    /// <summary>Gets the reasons, as keys the page translates (with "|" and a value when they carry one).</summary>
    public List<string> Reasons { get; } = new();
}

/// <summary>Suggests Echo's settings from the hardware: works for anyone, from a Raspberry Pi to a gaming PC.</summary>
public static class Advisor
{
    /// <summary>Reads the hardware (all but the graphics card the engine uses, which needs a test run).</summary>
    /// <param name="platform">The ready-made engine for this system, if any.</param>
    /// <param name="gpu">The card found by the engine check, if any.</param>
    /// <returns>The hardware.</returns>
    public static Hardware Detect(string? platform, string? gpu)
    {
        var ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024 / 1024;
        var arm = RuntimeInformation.OSArchitecture is Architecture.Arm64 or Architecture.Arm;
        var avx2 = !arm && System.Runtime.Intrinsics.X86.Avx2.IsSupported && System.Runtime.Intrinsics.X86.Fma.IsSupported;
        var os = OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "other";
        return new Hardware(platform, Environment.ProcessorCount, Math.Round(ram, 1), avx2, arm, gpu, GpuHints(), os);
    }

    /// <summary>Graphics cards the system shows. On Linux from /sys/class/drm (in Docker only when the card is passed in).</summary>
    /// <returns>Vendor names, e.g. NVIDIA, AMD, Intel.</returns>
    public static List<string> GpuHints()
    {
        var found = new List<string>();
        try
        {
            if (!OperatingSystem.IsLinux() || !Directory.Exists("/sys/class/drm"))
            {
                return found;
            }

            foreach (var vendorFile in Directory.GetDirectories("/sys/class/drm", "card*").Select(d => Path.Combine(d, "device", "vendor")).Where(File.Exists))
            {
                var name = File.ReadAllText(vendorFile).Trim().ToLowerInvariant() switch
                {
                    "0x10de" => "NVIDIA",
                    "0x1002" => "AMD",
                    "0x8086" => "Intel",
                    _ => null,
                };
                if (name is not null && !found.Contains(name))
                {
                    found.Add(name);
                }
            }

            if (File.Exists("/proc/driver/nvidia/version") && !found.Contains("NVIDIA"))
            {
                found.Add("NVIDIA");
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return found;
    }

    /// <summary>Whether a graphics card is built into the processor (slower than a separate card).</summary>
    /// <param name="name">The card's name, as Vulkan gives it.</param>
    /// <returns>True for integrated graphics.</returns>
    public static bool Integrated(string name)
    {
        var n = name.ToLowerInvariant();
        if (Regex.IsMatch(n, "nvidia|geforce|quadro|tesla|rtx"))
        {
            return false;
        }

        if (n.Contains("intel", StringComparison.Ordinal))
        {
            // Arc A380/A770/B580 are cards of their own; "Arc Graphics", UHD and Iris are inside the processor.
            return !Regex.IsMatch(n, @"arc\S*\s+[ab]\d{3}");
        }

        if (Regex.IsMatch(n, "amd|radeon"))
        {
            return !Regex.IsMatch(n, @"\brx\s*\d|radeon pro|vega (56|64)|\br9\s|\br7\s");
        }

        return false;
    }

    /// <summary>Suggests the settings.</summary>
    /// <param name="hw">The hardware.</param>
    /// <param name="nightHours">Hours of night work (0: all day).</param>
    /// <returns>The advice.</returns>
    public static Advice Suggest(Hardware hw, int nightHours)
    {
        var a = new Advice();
        var hours = nightHours <= 0 ? 24 : nightHours;

        // macOS: whisper.cpp from Homebrew uses the Apple graphics (Metal) and is very fast on Apple silicon.
        if (hw.Os == "macos")
        {
            a.Level = hw.Arm ? "great" : "good";
            a.Engine = "local";
            a.WhisperPath = hw.Arm ? "/opt/homebrew/bin/whisper-cli" : "/usr/local/bin/whisper-cli";
            a.Speed = hw.Arm ? "accurate" : "balanced";
            (a.MinutesLow, a.MinutesHigh) = hw.Arm ? (5, 15) : (60, 150);
            a.Reasons.Add("hw|" + hw.Cores + "|" + hw.RamGb.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
            a.Reasons.Add("mac");
            a.MaxPerNight = Math.Clamp((int)(hours * 60 / Math.Max(1, a.MinutesHigh)), 1, 30);
            a.Scope = a.MinutesHigh <= 30 ? "all" : "recent";
            a.Reasons.Add(a.Scope == "all" ? "scopeAll" : "scopeRecent");
            a.Reasons.Add("reuse");
            return a;
        }

        // No ready-made engine, or an x64 processor too old for it: listening here would be very slow or impossible.
        if (hw.Platform is null || (!hw.Arm && !hw.Avx2))
        {
            a.Level = "server";
            a.Engine = "asr";
            a.Reasons.Add(hw.Platform is null ? "noPlatform" : "noAvx2");
            a.Reasons.Add("useServer");
            a.MinutesLow = 5;
            a.MinutesHigh = 120;
            a.MaxPerNight = 6;
            a.Reasons.Add("reuse");
            return a;
        }

        a.Reasons.Add("hw|" + hw.Cores + "|" + hw.RamGb.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(hw.Gpu))
        {
            var integrated = Integrated(hw.Gpu);
            a.Gpu = "auto";
            a.Model = "large-v3-turbo-q5_0";
            a.Threads = 0;
            if (integrated)
            {
                a.Level = "good";
                a.Speed = "balanced";
                (a.MinutesLow, a.MinutesHigh) = (20, 60);
                a.Reasons.Add("igpu|" + hw.Gpu);
            }
            else
            {
                a.Level = "great";
                a.Speed = "accurate";
                (a.MinutesLow, a.MinutesHigh) = (3, 12);
                a.Reasons.Add("gpu|" + hw.Gpu);
            }
        }
        else
        {
            a.Gpu = "auto";
            if (hw.Gpu is null)
            {
                a.Reasons.Add(hw.GpuHints.Count > 0 ? "gpuUnchecked|" + string.Join(", ", hw.GpuHints) : "gpuUncheckedNone");
            }
            else if (hw.GpuHints.Count > 0)
            {
                a.Reasons.Add("gpuNotUsable|" + string.Join(", ", hw.GpuHints));
            }

            if (hw.Arm)
            {
                // Raspberry Pi 4/5, ARM NAS, Apple-silicon Linux VMs.
                a.Level = "slow";
                a.Model = hw.RamGb >= 3.5 && hw.Cores >= 6 ? "large-v3-turbo-q5_0" : "small";
                a.Speed = "fast";
                a.Threads = Math.Max(1, hw.Cores);
                (a.MinutesLow, a.MinutesHigh) = a.Model == "small" ? (120, 240) : (180, 360);
                a.Reasons.Add("arm");
            }
            else if (hw.Cores >= 8)
            {
                a.Level = "good";
                a.Model = "large-v3-turbo-q5_0";
                a.Speed = "balanced";
                a.Threads = Math.Clamp(hw.Cores - 2, 4, 8);
                (a.MinutesLow, a.MinutesHigh) = hw.Cores >= 12 ? (45, 90) : (60, 120);
                a.Reasons.Add("cpuGood");
            }
            else if (hw.Cores >= 4)
            {
                a.Level = "slow";
                a.Model = "large-v3-turbo-q5_0";
                a.Speed = "fast";
                a.Threads = hw.Cores;
                (a.MinutesLow, a.MinutesHigh) = (90, 180);
                a.Reasons.Add("cpuSmall");
            }
            else
            {
                a.Level = "slow";
                a.Model = "small";
                a.Speed = "fast";
                a.Threads = Math.Max(1, hw.Cores);
                (a.MinutesLow, a.MinutesHigh) = (120, 240);
                a.Reasons.Add("cpuTiny");
            }

            if (a.Level == "slow")
            {
                a.Reasons.Add("tryServer");
            }
        }

        // Memory: the large model needs about 1.5 GB while it works, small about 0.6 GB.
        if (hw.RamGb > 0 && hw.RamGb < 3 && a.Model != "small")
        {
            a.Model = "small";
            a.Reasons.Add("lowRam");
        }

        // As many titles as fit in the night, counting the slow end of the estimate.
        a.MaxPerNight = Math.Clamp((int)(hours * 60 / Math.Max(1, a.MinutesHigh)), 1, 30);
        a.Scope = a.MinutesHigh <= 30 ? "all" : "recent";
        a.Reasons.Add(a.Scope == "all" ? "scopeAll" : "scopeRecent");
        a.Reasons.Add("reuse");
        return a;
    }
}
