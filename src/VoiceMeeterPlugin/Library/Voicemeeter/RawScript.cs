namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Globalization;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Parsing and state rules for the Raw Command "API" field: either a single parameter to toggle
    /// (<c>Strip[0].Mute</c>) or a small Voicemeeter script (<c>Strip[0].A1 = 1; Strip[0].A2 = %toggle%</c>).
    /// <para>
    /// A script button is "on" while Voicemeeter matches the script: every assignment whose parameter can be read
    /// back must currently hold the assigned value (a <c>%toggle%</c> assignment counts as "is 1"). Assignments that
    /// can't be read back (<c>Command.Preset[0].Recall</c>) or assign text are ignored; if none are left, the script
    /// has no state and the button is a plain trigger.
    /// </para>
    /// </summary>
    public static class RawScript
    {
        public const String ToggleToken = "%toggle%";

        // Voicemeeter values are floats; anything closer than this counts as equal.
        private const Single Tolerance = 0.01f;

        public delegate Boolean TryRead(String parameter, out Single value);

        public static Boolean IsScript(String api) =>
            api?.Contains('=') == true || api?.Contains(';') == true;

        /// <summary>
        /// Splits a script into its commands at <c>;</c>, <c>,</c> and line breaks, like Voicemeeter does, but
        /// not inside quoted text: <c>Strip[0].Label = "Mic, Desk"</c> stays one command.
        /// </summary>
        public static String[] SplitCommands(String api)
        {
            var commands = new List<String>();
            if (String.IsNullOrEmpty(api))
            {
                return [];
            }

            var start = 0;
            var quoted = false;
            for (var i = 0; i < api.Length; i++)
            {
                switch (api[i])
                {
                    case '"':
                        quoted = !quoted;
                        break;

                    case ';' or ',' or '\r' or '\n' when !quoted:
                        commands.Add(api[start..i]);
                        start = i + 1;
                        break;
                }
            }

            commands.Add(api[start..]);
            return commands.Select(c => c.Trim()).Where(c => c.Length > 0).ToArray();
        }

        public static String GetTarget(String command)
        {
            if (String.IsNullOrWhiteSpace(command))
            {
                return null;
            }

            var assignmentIndex = command.IndexOf('=');
            return assignmentIndex >= 0 ? command[..assignmentIndex].Trim() : command.Trim();
        }

        private static Boolean TryParseAssignment(String command, out String target, out String value)
        {
            target = null;
            value = null;
            var assignmentIndex = command.IndexOf('=');
            if (assignmentIndex <= 0)
            {
                return false;
            }

            target = command[..assignmentIndex].Trim();
            value = command[(assignmentIndex + 1)..].Trim();
            return target.Length > 0;
        }

        private static Boolean TryParseNumber(String text, out Single value) =>
            Single.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        /// <summary>Expands every <c>%toggle%</c> to the opposite of the parameter's current value (1 is on).</summary>
        public static String Build(String api, TryRead read)
        {
            var commands = SplitCommands(api);
            for (var i = 0; i < commands.Length; i++)
            {
                var command = commands[i];
                if (!command.Contains(ToggleToken, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var target = GetTarget(command);
                if (!read(target, out var current))
                {
                    throw new InvalidOperationException($"The command '{command}' cannot be toggled.");
                }

                var next = (Int32)current == 1 ? "0" : "1";
                commands[i] = Regex.Replace(command, Regex.Escape(ToggleToken), next, RegexOptions.IgnoreCase);
            }

            return String.Join(";", commands);
        }

        /// <summary>
        /// Whether Voicemeeter currently matches the script; null if the script has nothing that can be read back.
        /// </summary>
        public static Boolean? Evaluate(String api, TryRead read)
        {
            var hasCondition = false;
            foreach (var command in SplitCommands(api))
            {
                if (!TryParseAssignment(command, out var target, out var valueText))
                {
                    continue;
                }

                Single expected;
                if (String.Equals(valueText, ToggleToken, StringComparison.OrdinalIgnoreCase))
                {
                    expected = 1;
                }
                else if (!TryParseNumber(valueText, out expected))
                {
                    continue;
                }

                if (!read(target, out var current))
                {
                    continue;
                }

                hasCondition = true;
                if (Math.Abs(current - expected) > Tolerance)
                {
                    return false;
                }
            }

            return hasCondition ? true : null;
        }

        /// <summary>
        /// The state the button will have once Voicemeeter applied <paramref name="builtScript"/> (the result of
        /// <see cref="Build"/>). Voicemeeter applies scripts asynchronously, so this must not read the values back;
        /// it only uses <paramref name="read"/> to find out which parameters are readable at all.
        /// </summary>
        public static Boolean? ExpectedAfterRun(String api, String builtScript, TryRead read)
        {
            var assigned = new Dictionary<String, Single>(StringComparer.OrdinalIgnoreCase);
            foreach (var command in SplitCommands(builtScript))
            {
                if (TryParseAssignment(command, out var target, out var valueText) && TryParseNumber(valueText, out var value))
                {
                    assigned[target] = value;
                }
            }

            return Evaluate(api, (String parameter, out Single value) =>
            {
                value = 0;
                if (!read(parameter, out _) || !assigned.TryGetValue(parameter, out var assignedValue))
                {
                    return false;
                }

                value = assignedValue;
                return true;
            });
        }
    }
}
