namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using System.Text.RegularExpressions;

    /// <summary>
    /// Maps strips and buses to VoiceMeeter level channel numbers, and the Level Display presets to channels.
    /// Input levels: two channels per hardware strip, then eight per virtual strip. Output levels: eight per bus.
    /// Presets meter the left and right channels of a strip or bus together.
    /// </summary>
    public static partial class LevelChannels
    {
        private const Int32 HardwareStripChannels = 2;
        private const Int32 VirtualStripChannels = 8;
        private const Int32 BusChannels = 8;

        public const String CustomPreset = "preset_custom";

        public sealed record Preset(String Id, String DisplayName, String Description);

        /// <summary>A preset resolved to its left and right level channels.</summary>
        public sealed record Target(Int32[] ChannelNumbers, Boolean IsOutput);

        /// <summary>First (left) level channel of a strip, by absolute strip index.</summary>
        public static Int32 GetInputChannel(VoiceMeeterConfiguration config, Int32 stripIndex) =>
            stripIndex < config.HardwareInputCount
                ? stripIndex * HardwareStripChannels
                : config.HardwareInputCount * HardwareStripChannels + (stripIndex - config.HardwareInputCount) * VirtualStripChannels;

        /// <summary>First (left) level channel of a bus, by absolute bus index.</summary>
        public static Int32 GetOutputChannel(Int32 busIndex) => busIndex * BusChannels;

        /// <summary>One stereo preset for every strip and bus of the given edition, named like the action groups.</summary>
        public static IEnumerable<Preset> GetPresets(VoiceMeeterConfiguration config)
        {
            for (var strip = 0; strip < config.TotalStripCount; strip++)
            {
                var name = ChannelName.Create(true, strip, null);
                yield return new Preset(GetStripPresetId(config, strip), name.GroupName, $"{name.Kind} {name.Id}, left and right");
            }

            for (var bus = 0; bus < config.StripACount + config.StripBCount; bus++)
            {
                var name = ChannelName.Create(false, bus, null);
                yield return new Preset($"preset_{name.Id.ToLowerInvariant()}", name.GroupName, $"{name.Kind} {name.Id}, left and right");
            }
        }

        /// <summary>
        /// Resolves a preset id to its channels, or <c>null</c> for the custom preset and for channels the edition doesn't have.
        /// Ids saved by the earlier single-channel presets (e.g. <c>preset_strip1_left</c>, <c>preset_a1_right</c>) resolve to the
        /// same stereo meter as <c>preset_strip1</c> and <c>preset_a1</c>.
        /// </summary>
        public static Target Resolve(VoiceMeeterConfiguration config, String presetId)
        {
            var match = PresetRegex().Match(presetId ?? String.Empty);
            if (!match.Success)
            {
                return null;
            }

            var channel = match.Groups["channel"].Value;

            if (channel.StartsWith("strip", StringComparison.Ordinal))
            {
                var strip = Int32.Parse(channel["strip".Length..]) - 1;
                return strip < config.HardwareInputCount ? Stereo(GetInputChannel(config, strip), false) : null;
            }

            var virtualIndex = Array.IndexOf(VirtualPresetIds, channel);
            if (virtualIndex >= 0)
            {
                return virtualIndex < config.VirtualInputCount
                    ? Stereo(GetInputChannel(config, config.HardwareInputCount + virtualIndex), false)
                    : null;
            }

            var number = Int32.Parse(channel[1..]) - 1;
            var isA = channel[0] == 'a';
            if (number >= (isA ? config.StripACount : config.StripBCount))
            {
                return null;
            }

            return Stereo(GetOutputChannel(isA ? number : config.StripACount + number), true);
        }

        // Virtual input preset ids, in strip order; they match ChannelName's ids (VAIO, AUX, VAIO3).
        private static readonly String[] VirtualPresetIds = ["vaio", "aux", "vaio3"];

        private static Target Stereo(Int32 leftChannel, Boolean isOutput) => new([leftChannel, leftChannel + 1], isOutput);

        private static String GetStripPresetId(VoiceMeeterConfiguration config, Int32 strip) =>
            strip < config.HardwareInputCount
                ? $"preset_strip{strip + 1}"
                : $"preset_{VirtualPresetIds[strip - config.HardwareInputCount]}";

        [GeneratedRegex("^preset_(?<channel>strip[1-9]|vaio3|vaio|aux|[ab][1-9])(_left|_right)?$")]
        private static partial Regex PresetRegex();
    }
}
