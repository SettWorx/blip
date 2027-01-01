using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace FleetLink.Forwarder;

internal static class StartWithWindows
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SettWorx.Blip";
    public const string BackgroundArgument = "--background";

    public static Forms.ToolStripMenuItem CreateMenuItem()
    {
        var item = new Forms.ToolStripMenuItem("Start with Windows");
        var command = $"\"{Environment.ProcessPath}\" {BackgroundArgument}";
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            item.Checked = key?.GetValue(ValueName) is string;
        }
        catch (Exception error) when (IsRegistryError(error))
        {
            item.Enabled = false;
        }

        item.Click += (_, _) =>
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
                if (item.Checked)
                    key.DeleteValue(ValueName, throwOnMissingValue: false);
                else
                    key.SetValue(ValueName, command);

                item.Checked = !item.Checked;
            }
            catch (Exception error) when (IsRegistryError(error))
            {
                System.Windows.MessageBox.Show(error.Message, "Could not change Blip startup");
            }
        };
        return item;
    }

    private static bool IsRegistryError(Exception error) =>
        error is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException;
}
