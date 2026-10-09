namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using System.Text.RegularExpressions;

    using Library.Voicemeeter;

    /// <summary>
    /// Maps strips and buses to VoiceMeeter level channel numbers, and the Level Display presets to channels.
    /// Input levels: two channels per hardware strip, then eight per virtual strip. Output levels: eight per bus.
    /// </summary>
    public static partial class LevelChannels
    {
        private const Int32 HardwareStripChannels = 2;
        private const Int32 VirtualStripChannels = 8;
        private const Int32 BusChannels = 8;

        public const String CustomPreset = "preset_custom";

        public sealed record Preset(String Id, String DisplayName, String Description);

        /// <summary>A preset resolved to a level channel.</summary>
        public sealed record Target(Int32 ChannelNumber, Boolean IsOutput);

        /// <summary>Level channel of a strip (absolute strip index) on the given side.</summary>
        public static Int32 GetInputChannel(VoiceMeeterConfiguration config, Int32 stripIndex, Boolean right)
        {
            var side = right ? 1 : 0;
            return stripIndex < config.HardwareInputCount
                ? stripIndex * HardwareStripChannels + side
                : config.HardwareInputCount * HardwareStripChannels + (stripIndex - config.HardwareInputCount) * VirtualStripChannels + side;
        }

        /// <summary>Level channel of a bus (absolute bus index) on the given side.</summary>
        public static Int32 GetOutputChannel(Int32 busIndex, Boolean right) => busIndex * BusChannels + (right ? 1 : 0);

        /// <summary>Presets for every strip and bus of the given edition, named like the action groups.</summary>
        public static IEnumerable<Preset> GetPresets(VoiceMeeterConfiguration config)
        {
            for (var strip = 0; strip < config.TotalStripCount; strip++)
            {
                var name = ChannelName.Create(true, strip, null);
                foreach (var preset in CreateSidePresets(GetStripPresetId(config, strip), name))
                {
                    yield return preset;
                }
            }

            for (var bus = 0; bus < config.StripACount + config.StripBCount; bus++)
            {
                var name = ChannelName.Create(false, bus, null);
                foreach (var preset in CreateSidePresets($"preset_{name.Id.ToLowerInvariant()}", name))
                {
                    yield return preset;
                }
            }
        }

        /// <summary>
        /// Resolves a preset id to a channel, or <c>null</c> for the custom preset and for channels the edition doesn't have.
        /// Ids are kept compatible with saved actions (e.g. <c>preset_strip1_left</c>, <c>preset_vaio_left</c>, <c>preset_a1_left</c>).
        /// </summary>
        public static Target Resolve(VoiceMeeterConfiguration config, String presetId)
        {
            var match = PresetRegex().Match(presetId ?? String.Empty);
            if (!match.Success)
            {
                return null;
            }

            var right = match.Groups["side"].Value == "right";
            var channel = match.Groups["channel"].Value;

            if (channel.StartsWith("strip", StringComparison.Ordinal))
            {
                var strip = Int32.Parse(channel["strip".Length..]) - 1;
                return strip < config.HardwareInputCount ? new Target(GetInputChannel(config, strip, right), false) : null;
            }

            var virtualIndex = Array.IndexOf(VirtualPresetIds, channel);
            if (virtualIndex >= 0)
            {
                return virtualIndex < config.VirtualInputCount
                    ? new Target(GetInputChannel(config, config.HardwareInputCount + virtualIndex, right), false)
                    : null;
            }

            var number = Int32.Parse(channel[1..]) - 1;
            var isA = channel[0] == 'a';
            if (number >= (isA ? config.StripACount : config.StripBCount))
            {
                return null;
            }

            return new Target(GetOutputChannel(isA ? number : config.StripACount + number, right), true);
        }

        // Virtual input preset ids, in strip order; they match ChannelName's ids (VAIO, AUX, VAIO3).
        private static readonly String[] VirtualPresetIds = ["vaio", "aux", "vaio3"];

        private static String GetStripPresetId(VoiceMeeterConfiguration config, Int32 strip) =>
            strip < config.HardwareInputCount
                ? $"preset_strip{strip + 1}"
                : $"preset_{VirtualPresetIds[strip - config.HardwareInputCount]}";

        private static IEnumerable<Preset> CreateSidePresets(String idPrefix, ChannelName name)
        {
            yield return new Preset($"{idPrefix}_left", $"{name.GroupName} - Left", $"{name.Kind} {name.Id}, left channel");
            yield return new Preset($"{idPrefix}_right", $"{name.GroupName} - Right", $"{name.Kind} {name.Id}, right channel");
        }

        [GeneratedRegex("^preset_(?<channel>strip[1-9]|vaio3|vaio|aux|[ab][1-9])_(?<side>left|right)$")]
        private static partial Regex PresetRegex();
    }
}
