using Microsoft.Win32;

namespace S40;

public static class Startup
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "HaylouS40";

    static string Command => $"\"{Environment.ProcessPath}\" {Program.TrayArgument}";

    public static bool IsOn
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue(Name) is string s && s == Command;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            if (value) key.SetValue(Name, Command);
            else key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
