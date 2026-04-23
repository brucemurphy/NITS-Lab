using System.Management;
using Windows.Devices.Display;
using Windows.Devices.Enumeration;

Console.OutputEncoding = System.Text.Encoding.UTF8;

PrintHeader("🖥️ NITS Lab");

await PrintWinRTMonitorInfoAsync();
PrintWmiVideoControllerInfo();
PrintWmiBrightnessInfo();

Console.WriteLine();
Console.ForegroundColor = ConsoleColor.DarkGray;
Console.WriteLine("  Press any key to exit...");
Console.ResetColor();
Console.ReadKey(intercept: true);

static void PrintHeader(string title)
{
    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine();
    Console.WriteLine(new string('═', 60));
    Console.WriteLine($"  {title}");
    Console.WriteLine(new string('═', 60));
    Console.ResetColor();
}

static void PrintSection(string title)
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine();
    Console.WriteLine($"  ── {title} ──");
    Console.ResetColor();
}

static void PrintRow(string label, string value)
{
    Console.ForegroundColor = ConsoleColor.Gray;
    Console.Write($"    {label,-36}");
    Console.ForegroundColor = ConsoleColor.White;
    Console.WriteLine(value);
    Console.ResetColor();
}

static async Task PrintWinRTMonitorInfoAsync()
{
    PrintSection("Display Monitors (Windows Runtime)");

    try
    {
        string selector = DisplayMonitor.GetDeviceSelector();
        DeviceInformationCollection devices = await DeviceInformation.FindAllAsync(selector);

        if (devices.Count == 0)
        {
            Console.WriteLine("    No monitors found via WinRT.");
            return;
        }

        int index = 1;
        foreach (DeviceInformation device in devices)
        {
            DisplayMonitor? monitor = await DisplayMonitor.FromInterfaceIdAsync(device.Id);
            if (monitor is null) continue;

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n    Monitor {index++}: {monitor.DisplayName ?? "Unknown"}");
            Console.ResetColor();

            // ── Luminance / Nits ───────────────────────────────────
            PrintRow("Max Luminance (nits):", $"{monitor.MaxLuminanceInNits:F2} nits");
            PrintRow("Min Luminance (nits):", $"{monitor.MinLuminanceInNits:F4} nits");

            // ── Resolution ─────────────────────────────────────────
            var nativeRes = monitor.NativeResolutionInRawPixels;
            PrintRow("Native Resolution:", $"{nativeRes.Width} × {nativeRes.Height} px");

            // ── DPI ────────────────────────────────────────────────
            PrintRow("Raw DPI (X):", $"{monitor.RawDpiX:F1} dpi");
            PrintRow("Raw DPI (Y):", $"{monitor.RawDpiY:F1} dpi");

            // ── Physical Size ──────────────────────────────────────
            var size = monitor.PhysicalSizeInInches;
            if (size.HasValue)
            {
                double diag = Math.Sqrt(size.Value.Width * size.Value.Width + size.Value.Height * size.Value.Height);
                PrintRow("Physical Size:", $"{size.Value.Width:F1}″ × {size.Value.Height:F1}″  ({diag:F1}″ diagonal)");
            }
            else
            {
                PrintRow("Physical Size:", "N/A");
            }

            // ── Panel / Connection Info ────────────────────────────
            PrintRow("Connection Kind:", monitor.ConnectionKind.ToString());
            PrintRow("Sub-kind:", monitor.PhysicalConnector.ToString());

            // ── HDR ───────────────────────────────────────────────
            bool hdr = monitor.MaxLuminanceInNits >= 400f;
            PrintRow("HDR Capable (≥400 nits):", hdr ? "✔ Yes" : "✘ No");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"    WinRT query failed: {ex.Message}");
    }
}

static void PrintWmiVideoControllerInfo()
{
    PrintSection("Video Controller (WMI – Win32_VideoController)");

    try
    {
        using var searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");
        foreach (ManagementObject obj in searcher.Get())
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n    Adapter: {obj["Name"]}");
            Console.ResetColor();

            PrintRow("Driver Version:", obj["DriverVersion"]?.ToString() ?? "N/A");
            PrintRow("Driver Date:", FormatCimDate(obj["DriverDate"]?.ToString()));
            PrintRow("Video Processor:", obj["VideoProcessor"]?.ToString() ?? "N/A");
            PrintRow("Video Mode Description:", obj["VideoModeDescription"]?.ToString() ?? "N/A");
            PrintRow("Current H-Resolution:", $"{obj["CurrentHorizontalResolution"]} px");
            PrintRow("Current V-Resolution:", $"{obj["CurrentVerticalResolution"]} px");
            PrintRow("Current Refresh Rate:", $"{obj["CurrentRefreshRate"]} Hz");
            PrintRow("Max Refresh Rate:", $"{obj["MaxRefreshRate"]} Hz");
            PrintRow("Bits Per Pixel:", $"{obj["CurrentBitsPerPixel"]} bpp");
            PrintRow("Adapter RAM:", FormatBytes(obj["AdapterRAM"]));
            PrintRow("Video Architecture:", DecodeVideoArchitecture(obj["VideoArchitecture"]));
            PrintRow("Video Memory Type:", DecodeVideoMemoryType(obj["VideoMemoryType"]));
            PrintRow("Availability:", obj["Availability"]?.ToString() ?? "N/A");
            PrintRow("Status:", obj["Status"]?.ToString() ?? "N/A");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"    WMI query failed: {ex.Message}");
    }
}

static void PrintWmiBrightnessInfo()
{
    PrintSection("Brightness (WMI – WmiMonitorBrightness)");

    try
    {
        using var searcher = new ManagementObjectSearcher(
            @"root\wmi", "SELECT * FROM WmiMonitorBrightness");

        bool found = false;
        foreach (ManagementObject obj in searcher.Get())
        {
            found = true;
            PrintRow("Current Brightness:", $"{obj["CurrentBrightness"]}%");

            if (obj["Level"] is byte[] levels && levels.Length > 0)
            {
                PrintRow("Supported Levels:", $"{levels.Length} steps  (min {levels.Min()}% – max {levels.Max()}%)");
            }

            PrintRow("Active:", obj["Active"]?.ToString() ?? "N/A");
            PrintRow("Instance Name:", obj["InstanceName"]?.ToString() ?? "N/A");
        }

        if (!found)
            Console.WriteLine("    No internal display brightness control found (external monitor?).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"    WMI brightness query failed: {ex.Message}");
    }
}

// ── Helpers ───────────────────────────────────────────────────────────────────

static string FormatNullable(float? value, string unit) =>
    value.HasValue ? $"{value.Value:F2} {unit}" : "N/A";

static string FormatBytes(object? raw)
{
    if (raw is null) return "N/A";
    ulong bytes = Convert.ToUInt64(raw);
    return bytes >= 1_073_741_824
        ? $"{bytes / 1_073_741_824.0:F1} GB"
        : $"{bytes / 1_048_576.0:F0} MB";
}

static string FormatCimDate(string? cim)
{
    if (string.IsNullOrEmpty(cim) || cim.Length < 8) return "N/A";
    return $"{cim[0..4]}-{cim[4..6]}-{cim[6..8]}";
}

static string DecodeVideoArchitecture(object? code) => Convert.ToInt32(code ?? 0) switch
{
    1  => "Other",
    2  => "Unknown",
    3  => "CGA",
    4  => "EGA",
    5  => "VGA",
    6  => "SVGA",
    7  => "MDA",
    8  => "HGC",
    9  => "MCGA",
    10 => "8514A",
    11 => "XGA",
    12 => "Linear Frame Buffer",
    160 => "PC-98",
    _  => $"Code {code}"
};

static string DecodeVideoMemoryType(object? code) => Convert.ToInt32(code ?? 0) switch
{
    1  => "Other",
    2  => "Unknown",
    3  => "VRAM",
    4  => "DRAM",
    5  => "SRAM",
    6  => "WRAM",
    7  => "EDO RAM",
    8  => "Burst Synchronous DRAM",
    9  => "Pipelined Burst SRAM",
    10 => "CDRAM",
    11 => "3DRAM",
    12 => "SDRAM",
    13 => "SGRAM",
    _  => $"Code {code}"
};
