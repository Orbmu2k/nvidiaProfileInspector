using nvidiaProfileInspector.Common;
using nvidiaProfileInspector.Common.Helper;
using nvidiaProfileInspector.Native.WINAPI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace nvidiaProfileInspector.Cli
{
    /// <summary>
    /// Headless command line operations for listing profiles/settings and reading or writing
    /// individual profile settings. Invoked from App.OnStartup before any WPF window is shown.
    /// </summary>
    internal static class CliRunner
    {
        private const int ExitSuccess = 0;
        private const int ExitUsage = 1;
        private const int ExitRuntime = 2;

        public static int Run(IEnumerable<string> args, AppBootstrapper bootstrapper)
        {
            using (var console = new ConsoleScope())
            {
                CliCommandLine cli;
                try
                {
                    cli = CliCommandLine.Parse(args);
                }
                catch (Exception ex)
                {
                    WriteError("Error: " + ex.Message);
                    return ExitRuntime;
                }

                if (cli.HasErrors)
                {
                    foreach (var error in cli.Errors)
                        WriteError("Error: " + error);

                    PrintUsage();
                    return ExitUsage;
                }

                if (cli.Command == CliCommand.Help || cli.Command == CliCommand.None)
                {
                    PrintHelp();
                    return cli.Command == CliCommand.Help ? ExitSuccess : ExitUsage;
                }

                if (bootstrapper == null)
                {
                    WriteError("Error: application services could not be initialized.");
                    return ExitRuntime;
                }

                var settingsService = bootstrapper.Resolve<DrsSettingsService>();

                try
                {
                    switch (cli.Command)
                    {
                        case CliCommand.ListProfiles:
                            return ListProfiles(settingsService, cli);

                        case CliCommand.ListSettings:
                            return ListSettings(settingsService, cli);

                        case CliCommand.GetSetting:
                            return GetSetting(settingsService, cli);

                        case CliCommand.SetSetting:
                            return SetSetting(settingsService, cli);

                        case CliCommand.ResetSetting:
                            return ResetSetting(settingsService, cli);

                        case CliCommand.DeleteSetting:
                            return DeleteSetting(settingsService, cli);

                        default:
                            PrintUsage();
                            return ExitUsage;
                    }
                }
                catch (NvapiException ex)
                {
                    WriteError("NVAPI error: " + ex.Message);
                    return ExitRuntime;
                }
                catch (Exception ex)
                {
                    WriteError("Error: " + ex.Message);
                    return ExitRuntime;
                }
            }
        }

        public static void WriteError(string message)
        {
            try
            {
                Console.Error.WriteLine(message);
                Console.Error.Flush();
            }
            catch
            {
                // No console available; nothing else we can do.
            }
        }

        private static int ListProfiles(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count > 0)
                return UsageError("The -listProfiles command does not take arguments.");

            string baseProfileName = null;
            var names = settingsService.GetProfileNames(ref baseProfileName);

            if (cli.Json)
            {
                var json = new StringBuilder();
                json.Append("{\"profiles\":[");
                AppendJsonArray(json, names);
                json.Append("]}");
                Console.WriteLine(json.ToString());
                return ExitSuccess;
            }

            foreach (var name in names)
                Console.WriteLine(name);

            return ExitSuccess;
        }

        private static int ListSettings(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count < 1)
                return UsageError("The -listSettings command requires a profile name.");

            if (!TryResolveProfile(settingsService, cli.Positionals[0], out var profileName))
                return ExitRuntime;

            var items = cli.All
                ? settingsService.GetAllSettings(profileName)
                : settingsService.GetAssignedSettings(profileName);

            if (cli.Json)
            {
                Console.WriteLine(BuildSettingsJson(DisplayName(profileName), items));
                return ExitSuccess;
            }

            Console.WriteLine("PROFILE: " + DisplayName(profileName));
            Console.WriteLine("{0,-12}  {1,-18}  {2,-26}  {3}", "SETTING ID", "STATE", "VALUE", "NAME");
            foreach (var item in items)
            {
                Console.WriteLine("{0,-12}  {1,-18}  {2,-26}  {3}",
                    FormatSettingId(item.SettingId),
                    item.State,
                    FormatValue(item),
                    item.SettingText);
            }

            Console.WriteLine();
            Console.WriteLine(items.Count + " setting(s).");
            return ExitSuccess;
        }

        private static int GetSetting(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count < 2)
                return UsageError("The -getSetting command requires a profile name and a setting name or id.");

            if (!TryResolveProfile(settingsService, cli.Positionals[0], out var profileName))
                return ExitRuntime;

            var settingText = string.Join(" ", cli.Positionals.Skip(1));
            if (!TryResolveSetting(settingsService, settingText, out var settingId))
                return ExitRuntime;

            var item = settingsService.GetSettingItem(profileName, settingId);

            if (cli.Json)
            {
                var json = new StringBuilder();
                json.Append("{\"profile\":");
                AppendJsonString(json, DisplayName(profileName));
                json.Append(",\"setting\":");
                AppendSettingJson(json, item);
                json.Append("}");
                Console.WriteLine(json.ToString());
                return ExitSuccess;
            }

            Console.WriteLine("{0}  {1} = {2}  [{3}]",
                FormatSettingId(item.SettingId),
                item.SettingText,
                FormatValue(item),
                item.State);
            return ExitSuccess;
        }

        private static int SetSetting(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count < 3)
                return UsageError("The -setSetting command requires a profile name, a setting name or id, and a value. The value is the last argument; quote values that contain spaces.");

            if (!TryResolveProfile(settingsService, cli.Positionals[0], out var profileName))
                return ExitRuntime;

            // The value is the final argument so multi-word setting names do not need quoting;
            // a value that itself contains spaces must be quoted.
            var value = cli.Positionals[cli.Positionals.Count - 1];
            var settingText = string.Join(" ", cli.Positionals.Skip(1).Take(cli.Positionals.Count - 2));

            if (!TryResolveSetting(settingsService, settingText, out var settingId))
                return ExitRuntime;

            if (string.IsNullOrWhiteSpace(value))
                return UsageError("The value to set must not be empty.");

            if (!AdminHelper.IsAdmin)
                WriteError("Warning: not running elevated. Writing to the NVIDIA driver profile database usually requires administrator rights.");

            settingsService.SetSettingValue(profileName, settingId, value);

            var item = settingsService.GetSettingItem(profileName, settingId);
            if (!cli.Json)
            {
                Console.WriteLine("Set {0}  {1} = {2}", FormatSettingId(settingId), item.SettingText, FormatValue(item));
            }
            else
            {
                var json = new StringBuilder();
                json.Append("{\"profile\":");
                AppendJsonString(json, DisplayName(profileName));
                json.Append(",\"setting\":");
                AppendSettingJson(json, item);
                json.Append("}");
                Console.WriteLine(json.ToString());
            }

            return ExitSuccess;
        }

        private static int ResetSetting(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count < 2)
                return UsageError("The -resetSetting command requires a profile name and a setting name or id.");

            if (!TryResolveProfile(settingsService, cli.Positionals[0], out var profileName))
                return ExitRuntime;

            var settingText = string.Join(" ", cli.Positionals.Skip(1));
            if (!TryResolveSetting(settingsService, settingText, out var settingId))
                return ExitRuntime;

            if (!AdminHelper.IsAdmin)
                WriteError("Warning: not running elevated. Writing to the NVIDIA driver profile database usually requires administrator rights.");

            var item = settingsService.GetSettingItem(profileName, settingId);
            settingsService.ResetValue(profileName, settingId, out _);
            Console.WriteLine("Reset {0}  {1} to its NVIDIA/default value in profile '{2}'.",
                FormatSettingId(settingId), item.SettingText, DisplayName(profileName));
            return ExitSuccess;
        }

        private static int DeleteSetting(DrsSettingsService settingsService, CliCommandLine cli)
        {
            if (cli.Positionals.Count < 2)
                return UsageError("The -deleteSetting command requires a profile name and a setting name or id.");

            if (!TryResolveProfile(settingsService, cli.Positionals[0], out var profileName))
                return ExitRuntime;

            var settingText = string.Join(" ", cli.Positionals.Skip(1));
            if (!TryResolveSetting(settingsService, settingText, out var settingId))
                return ExitRuntime;

            if (!AdminHelper.IsAdmin)
                WriteError("Warning: not running elevated. Writing to the NVIDIA driver profile database usually requires administrator rights.");

            var item = settingsService.GetSettingItem(profileName, settingId);
            settingsService.DeleteValue(profileName, settingId, out _);
            Console.WriteLine("Removed {0}  {1} from profile '{2}'.",
                FormatSettingId(settingId), item.SettingText, DisplayName(profileName));
            return ExitSuccess;
        }

        private static bool TryResolveProfile(DrsSettingsService settingsService, string input, out string profileName)
        {
            profileName = null;

            if (string.IsNullOrWhiteSpace(input) ||
                input.Equals("global", StringComparison.OrdinalIgnoreCase) ||
                input.Equals(DrsSettingsService.GlobalProfileName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string baseProfileName = null;
            try
            {
                settingsService.GetProfileNames(ref baseProfileName);
            }
            catch
            {
                // Enumerating names is only used to detect the base/global profile alias.
            }

            if (!string.IsNullOrEmpty(baseProfileName) &&
                input.Equals(baseProfileName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!settingsService.ProfileExists(input))
            {
                WriteError($"Error: profile '{input}' was not found. Use -listProfiles to see available profiles.");
                return false;
            }

            profileName = input;
            return true;
        }

        private static bool TryResolveSetting(DrsSettingsService settingsService, string settingText, out uint settingId)
        {
            if (settingsService.TryResolveSettingId(settingText, out settingId))
                return true;

            WriteError($"Error: setting '{settingText}' was not found. Pass a raw setting id (0x10F9DC81) or a known setting name.");
            return false;
        }

        private static string DisplayName(string profileName)
        {
            return string.IsNullOrEmpty(profileName) ? DrsSettingsService.GlobalProfileName : profileName;
        }

        private static string FormatSettingId(uint settingId)
        {
            return "0x" + settingId.ToString("X8", CultureInfo.InvariantCulture);
        }

        private static string FormatValue(SettingItem item)
        {
            if (string.IsNullOrEmpty(item.ValueText) || item.ValueText == item.ValueRaw)
                return item.ValueRaw;

            return item.ValueRaw + " (" + item.ValueText + ")";
        }

        private static string BuildSettingsJson(string profileDisplayName, List<SettingItem> items)
        {
            var json = new StringBuilder();
            json.Append("{\"profile\":");
            AppendJsonString(json, profileDisplayName);
            json.Append(",\"settings\":[");
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0)
                    json.Append(',');
                AppendSettingJson(json, items[i]);
            }
            json.Append("]}");
            return json.ToString();
        }

        private static void AppendSettingJson(StringBuilder json, SettingItem item)
        {
            json.Append('{');
            json.Append("\"id\":");
            AppendJsonString(json, FormatSettingId(item.SettingId));
            json.Append(",\"idValue\":");
            json.Append(item.SettingId.ToString(CultureInfo.InvariantCulture));
            json.Append(",\"name\":");
            AppendJsonString(json, item.SettingText);
            json.Append(",\"group\":");
            AppendJsonString(json, item.GroupName);
            json.Append(",\"state\":");
            AppendJsonString(json, item.State.ToString());
            json.Append(",\"type\":");
            AppendJsonString(json, item.SettingType.ToString());
            json.Append(",\"valueRaw\":");
            AppendJsonString(json, item.ValueRaw);
            json.Append(",\"valueText\":");
            AppendJsonString(json, item.ValueText);
            json.Append('}');
        }

        private static void AppendJsonArray(StringBuilder json, IEnumerable<string> values)
        {
            var first = true;
            foreach (var value in values)
            {
                if (!first)
                    json.Append(',');
                first = false;
                AppendJsonString(json, value);
            }
        }

        private static void AppendJsonString(StringBuilder json, string value)
        {
            if (value == null)
            {
                json.Append("null");
                return;
            }

            json.Append('"');
            foreach (var c in value)
            {
                switch (c)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\b': json.Append("\\b"); break;
                    case '\f': json.Append("\\f"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            json.Append(c);
                        break;
                }
            }
            json.Append('"');
        }

        private static int UsageError(string message)
        {
            WriteError("Error: " + message);
            PrintUsage();
            return ExitUsage;
        }

        private static void PrintUsage()
        {
            Console.Error.WriteLine();
            PrintHelp(Console.Error);
        }

        private static void PrintHelp()
        {
            PrintHelp(Console.Out);
        }

        private static void PrintHelp(TextWriter writer)
        {
            writer.WriteLine("NVIDIA PROFILE INSPECTOR - command line");
            writer.WriteLine();
            writer.WriteLine("Usage:");
            writer.WriteLine("  nvidiaProfileInspector.exe -listProfiles");
            writer.WriteLine("  nvidiaProfileInspector.exe -listSettings <profile> [--all]");
            writer.WriteLine("  nvidiaProfileInspector.exe -getSetting   <profile> <setting>");
            writer.WriteLine("  nvidiaProfileInspector.exe -setSetting   <profile> <setting> <value>");
            writer.WriteLine("  nvidiaProfileInspector.exe -resetSetting <profile> <setting>");
            writer.WriteLine("  nvidiaProfileInspector.exe -deleteSetting <profile> <setting>");
            writer.WriteLine();
            writer.WriteLine("Profiles:");
            writer.WriteLine("  <profile>    Profile name from -listProfiles. Use \"GLOBAL\" for the global driver profile.");
            writer.WriteLine();
            writer.WriteLine("Settings:");
            writer.WriteLine("  <setting>    A setting id (0x10F9DC81 or 286713793) or a setting name such as");
            writer.WriteLine("               \"Frame Rate Limiter\". The setting may span multiple words.");
            writer.WriteLine();
            writer.WriteLine("Values:");
            writer.WriteLine("  <value>      A raw value (0x3C or 60) or a known value name (On, Off, ...).");
            writer.WriteLine("               The value is the last argument; quote values that contain spaces.");
            writer.WriteLine("               String and binary settings accept their usual text/hex forms.");
            writer.WriteLine();
            writer.WriteLine("Options:");
            writer.WriteLine("  --all        With -listSettings, include every known setting, not just active ones.");
            writer.WriteLine("  --json       Machine readable output for the list and get commands.");
            writer.WriteLine("  -h, --help   Show this help.");
            writer.WriteLine();
            writer.WriteLine("Note: writing settings requires an elevated (administrator) process.");
            writer.WriteLine("Example:");
            writer.WriteLine("  nvidiaProfileInspector.exe -setSetting GLOBAL \"Frame Rate Limiter\" 0x0000003C");
        }

        /// <summary>
        /// Attaches to the parent console when this WinExe is started from a terminal so that
        /// Console output is visible. When output is redirected the inherited handles are used
        /// as-is. A new console is only allocated when there is neither a parent console nor a
        /// redirection (e.g. launched from Explorer).
        /// </summary>
        private sealed class ConsoleScope : IDisposable
        {
            public ConsoleScope()
            {
                try
                {
                    if (Console.IsOutputRedirected)
                        return;

                    if (!SafeNativeMethods.AttachConsole(-1))
                        SafeNativeMethods.AllocConsole();

                    var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
                    Console.SetOut(stdout);

                    var stderr = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true };
                    Console.SetError(stderr);

                    try { Console.OutputEncoding = Encoding.UTF8; } catch { }
                }
                catch
                {
                    // Best effort: if the console cannot be prepared, Console writes are lost.
                }
            }

            public void Dispose()
            {
                try { Console.Out.Flush(); } catch { }
                try { Console.Error.Flush(); } catch { }
            }
        }
    }
}
