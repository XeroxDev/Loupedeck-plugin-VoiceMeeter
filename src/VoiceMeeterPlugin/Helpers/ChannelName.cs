namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Name of a strip or bus: the fixed Voicemeeter identity (e.g. "Physical Out", "A1") plus the optional user label.
    /// </summary>
    public sealed record ChannelName(String Id, String Kind, String Label)
    {
        private const String Separator = " · ";

        /// <summary>Full name for the action list, e.g. "Physical Out · A1" or "Physical In · In 1 · Mic".</summary>
        public String GroupName => this.HasLabel ? $"{this.Kind}{Separator}{this.Id}{Separator}{this.Label}" : $"{this.Kind}{Separator}{this.Id}";

        /// <summary>Short name for the button image, e.g. "A1" or "In 1 · Mic".</summary>
        public String ShortName => this.HasLabel ? $"{this.Id}{Separator}{this.Label}" : this.Id;

        private Boolean HasLabel => !String.IsNullOrWhiteSpace(this.Label);

        public static ChannelName Create(Boolean isStrip, Int32 channelIndex, String label)
        {
            var config = VoiceMeeterHelper.Config;
            var (id, kind) = isStrip ? GetStripIdentity(config, channelIndex) : GetBusIdentity(config, channelIndex);

            // Voicemeeter can report a label that only repeats the identity, which adds nothing.
            label = label?.Trim();
            if (String.Equals(label, id, StringComparison.OrdinalIgnoreCase))
            {
                label = null;
            }

            return new ChannelName(id, kind, label);
        }

        private static (String Id, String Kind) GetStripIdentity(VoiceMeeterConfiguration config, Int32 index)
        {
            if (index < config.HardwareInputCount)
            {
                return ($"In {index + 1}", "Physical In");
            }

            // Voicemeeter's own names for the virtual inputs, in order.
            String[] virtualNames = ["VAIO", "AUX", "VAIO3"];
            var virtualIndex = index - config.HardwareInputCount;
            var id = virtualIndex < virtualNames.Length ? virtualNames[virtualIndex] : $"Virtual {virtualIndex + 1}";
            return (id, "Virtual In");
        }

        // StripACount is the number of A (physical) outputs a strip can route to, i.e. the physical bus count.
        private static (String Id, String Kind) GetBusIdentity(VoiceMeeterConfiguration config, Int32 index) =>
            index < config.StripACount
                ? ($"A{index + 1}", "Physical Out")
                : ($"B{index + 1 - config.StripACount}", "Virtual Out");
    }
}
