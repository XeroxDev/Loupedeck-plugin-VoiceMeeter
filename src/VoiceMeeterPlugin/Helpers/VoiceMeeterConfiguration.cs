namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using Library.Voicemeeter;

    public class VoiceMeeterConfiguration
    {
        public RunVoicemeeterParam Version { get; init; }
        public Int32 HardwareInputCount { get; init; }
        public Int32 VirtualInputCount { get; init; }
        // Number of A (physical) and B (virtual) buses, i.e. the A1..An / B1..Bn routing buttons on each strip.
        public Int32 StripACount { get; init; }
        public Int32 StripBCount { get; init; }
        public Int32 TotalStripCount => this.HardwareInputCount + this.VirtualInputCount;
        public Int32 TotalBusCount => this.StripACount + this.StripBCount;

        public static VoiceMeeterConfiguration FromVersion(RunVoicemeeterParam version) =>
            version switch
            {
                RunVoicemeeterParam.Voicemeeter => new() { Version = version, HardwareInputCount = 2, VirtualInputCount = 1, StripACount = 1, StripBCount = 1 },
                RunVoicemeeterParam.VoicemeeterBanana => new() { Version = version, HardwareInputCount = 3, VirtualInputCount = 2, StripACount = 3, StripBCount = 2 },
                RunVoicemeeterParam.VoicemeeterPotato => new() { Version = version, HardwareInputCount = 5, VirtualInputCount = 3, StripACount = 5, StripBCount = 3 },
                _ => throw new InvalidOperationException($"Unknown VoiceMeeter version: {version}")
            };
    }
}
