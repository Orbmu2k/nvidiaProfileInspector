using System;
using System.Collections.Generic;
using System.Linq;

namespace nvidiaProfileInspector.Cli
{
    internal enum CliCommand
    {
        None,
        Help,
        ListProfiles,
        ListSettings,
        GetSetting,
        SetSetting,
        ResetSetting,
        DeleteSetting,
    }

    /// <summary>
    /// Parses the command line switches that select a headless CLI operation. The switches
    /// use the app's existing single-dash style; the long "--name" forms are accepted too.
    /// </summary>
    internal sealed class CliCommandLine
    {
        private static readonly Dictionary<string, CliCommand> CommandSwitches =
            new Dictionary<string, CliCommand>(StringComparer.OrdinalIgnoreCase)
            {
                { "listProfiles", CliCommand.ListProfiles },
                { "profiles", CliCommand.ListProfiles },
                { "listSettings", CliCommand.ListSettings },
                { "ls", CliCommand.ListSettings },
                { "getSetting", CliCommand.GetSetting },
                { "get", CliCommand.GetSetting },
                { "setSetting", CliCommand.SetSetting },
                { "set", CliCommand.SetSetting },
                { "resetSetting", CliCommand.ResetSetting },
                { "reset", CliCommand.ResetSetting },
                { "deleteSetting", CliCommand.DeleteSetting },
                { "delete", CliCommand.DeleteSetting },
                { "help", CliCommand.Help },
                { "h", CliCommand.Help },
                { "?", CliCommand.Help },
            };

        // Existing startup switches that must not be mistaken for CLI positionals.
        private static readonly HashSet<string> IgnoredSwitches =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "mock",
                "silent",
                "silentImport",
                "mergeImport",
                "replaceImport",
                "useSoftwareRendering",
                "disableTransparency",
                "disableScan",
                "showOnlyCSN",
                "createCSN",
                "exportCustomized",
            };

        public CliCommand Command { get; private set; }

        public List<string> Positionals { get; } = new List<string>();

        public List<string> Errors { get; } = new List<string>();

        public bool All { get; private set; }

        public bool Json { get; private set; }

        public bool HasErrors => Errors.Count > 0;

        public static bool IsCliInvocation(IEnumerable<string> args)
        {
            if (args == null)
                return false;

            return args.Any(arg => TryGetCommandSwitch(arg, out _));
        }

        public static CliCommandLine Parse(IEnumerable<string> args)
        {
            var result = new CliCommandLine();

            foreach (var rawToken in args ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(rawToken))
                    continue;

                var token = rawToken.Trim();

                if (TryGetCommandSwitch(token, out var command))
                {
                    if (result.Command != CliCommand.None && result.Command != command)
                        result.Errors.Add($"Only one command may be specified ('{result.Command}' and '{command}' were both given).");

                    result.Command = command;
                    continue;
                }

                if (IsSwitch(token, "all"))
                {
                    result.All = true;
                    continue;
                }

                if (IsSwitch(token, "json"))
                {
                    result.Json = true;
                    continue;
                }

                if (IgnoredSwitches.Contains(NormalizeSwitch(token)))
                    continue;

                // A value that happens to start with '-' (e.g. a string setting) stays a positional.
                result.Positionals.Add(token);
            }

            if (result.Command == CliCommand.None && result.Positionals.Count == 0)
                result.Command = CliCommand.Help;

            return result;
        }

        private static bool TryGetCommandSwitch(string token, out CliCommand command)
        {
            command = CliCommand.None;
            if (!IsOptionToken(token))
                return false;

            return CommandSwitches.TryGetValue(NormalizeSwitch(token), out command);
        }

        private static bool IsSwitch(string token, string name)
        {
            return IsOptionToken(token) &&
                   string.Equals(NormalizeSwitch(token), name, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOptionToken(string token)
        {
            return !string.IsNullOrEmpty(token) && (token[0] == '-' || token[0] == '/');
        }

        private static string NormalizeSwitch(string token)
        {
            return token.TrimStart('-', '/').Trim();
        }
    }
}
