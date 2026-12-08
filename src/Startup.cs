using Microsoft.Win32;

namespace AuroraDock
{
    /// <summary>Gerencia somente a entrada AuroraDock de início automático do usuário atual.</summary>
    public static class Startup
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static string CommandFor(string executable) { return "\"" + executable + "\""; }
        /// <summary>Atualiza HKCU, sem alterar configurações de outros usuários ou exigir elevação.</summary>
        public static void Set(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Key))
            {
                if (enabled) key.SetValue("AuroraDock", CommandFor(System.Reflection.Assembly.GetExecutingAssembly().Location), RegistryValueKind.String);
                else key.DeleteValue("AuroraDock", false);
            }
        }
        public static bool Enabled()
        {
            return CurrentCommand() != null;
        }
        public static string CurrentCommand()
        { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Key)) return key == null ? null : key.GetValue("AuroraDock") as string; }
    }
}
