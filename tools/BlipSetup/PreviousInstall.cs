using System.Diagnostics;
using Microsoft.Win32;

internal sealed record PreviousInstall(string RegistryPath, string Location, string? ProductCode)
{
    private const string UninstallRoot = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string MsiPrefix = "msiexec.exe /x ";

    internal static bool OfferReplacement(string appName, string package, string executable, bool quiet)
    {
        foreach (var (hive, key) in new[]
        {
            (Registry.CurrentUser, package),
            (Registry.CurrentUser, "MSI:" + package),
            (Registry.LocalMachine, "MSI:" + package)
        })
        {
            using var entry = hive.OpenSubKey(UninstallRoot + "\\" + key);
            if (entry?.GetValue("InstallLocation") is not string path || !Path.IsPathFullyQualified(path)) continue;
            path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            if (!File.Exists(Path.Combine(path, "current", executable))) continue;
            var command = (entry.GetValue("UninstallString") as string)?.Trim();
            string? productCode = null;
            if (key.StartsWith("MSI:", StringComparison.Ordinal))
            {
                if (command is null || !command.StartsWith(MsiPrefix, StringComparison.OrdinalIgnoreCase) ||
                    !Guid.TryParseExact(command[MsiPrefix.Length..], "B", out var id)) continue;
                productCode = id.ToString("B");
            }
            else if (!File.Exists(Path.Combine(path, "Update.exe"))) continue;
            if (quiet) throw new IOException("Run Setup interactively to confirm removal of the previous version.");

            var previous = new PreviousInstall(entry.Name, path, productCode);
            var confirm = MessageBox.Show(
                $"Replace the previous {appName} installation?\n\n{previous.Location}\n\nQuit the old app first. Setup has prepared any settings it can carry over.",
                $"{appName} Setup", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.OK) return false;
            previous.Uninstall();
        }
        return true;
    }

    private void Uninstall()
    {
        var start = ProductCode is null
            ? new ProcessStartInfo(Path.Combine(Location, "Update.exe")) { Arguments = "--uninstall" }
            : new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"))
            {
                Arguments = $"/x {ProductCode} /qb /norestart"
            };
        using var process = Process.Start(start) ?? throw new IOException("The previous version's uninstaller could not start.");
        process.WaitForExit();
        if (process.ExitCode == 3010) throw new IOException("Restart Windows to finish removing the previous version, then rerun Setup.");
        if (process.ExitCode != 0) throw new IOException($"Removing the previous version ended with code {process.ExitCode}. Setup stopped.");
        var separator = RegistryPath.IndexOf('\\');
        var root = RegistryPath[..separator] == Registry.CurrentUser.Name ? Registry.CurrentUser : Registry.LocalMachine;
        using var remaining = root.OpenSubKey(RegistryPath[(separator + 1)..]);
        if (remaining is not null) throw new IOException("The previous version is still registered. Setup stopped.");
    }
}
