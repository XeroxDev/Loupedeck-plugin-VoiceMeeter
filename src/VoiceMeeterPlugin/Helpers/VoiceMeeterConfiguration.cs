namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using Library.Voicemeeter;

    public class VoiceMeeterConfiguration
    {
        public Int32 HardwareInputCount { get; init; }
        public Int32 VirtualInputCount { get; init; }
        public Int32 MasterSectionCount { get; init; }
        public Int32 StripACount { get; init; }
        public Int32 StripBCount { get; init; }
        public Int32 TotalStripCount => this.HardwareInputCount + this.VirtualInputCount;

        public static VoiceMeeterConfiguration FromVersion(RunVoicemeeterParam version) =>
            version switch
            {
                RunVoicemeeterParam.Voicemeeter => new() { HardwareInputCount = 2, VirtualInputCount = 1, MasterSectionCount = 2, StripACount = 2, StripBCount = 1 },
                RunVoicemeeterParam.VoicemeeterBanana => new() { HardwareInputCount = 3, VirtualInputCount = 2, MasterSectionCount = 5, StripACount = 3, StripBCount = 2 },
                RunVoicemeeterParam.VoicemeeterPotato => new() { HardwareInputCount = 5, VirtualInputCount = 3, MasterSectionCount = 8, StripACount = 5, StripBCount = 3 },
                _ => throw new InvalidOperationException($"Unknown VoiceMeeter version: {version}")
            };
    }
}
