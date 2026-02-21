namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using Library.Voicemeeter;

    public static class VoiceMeeterHelper
    {
        private static VoiceMeeterConfiguration _config;
        public static VoiceMeeterConfiguration Config => _config ??= VoiceMeeterConfiguration.FromVersion(Remote.Version);

        public static Int32 GetHardwareInputCount() => Config.HardwareInputCount;
        public static Int32 GetVirtualInputCount() => Config.VirtualInputCount;
        public static Int32 GetMasterSectionCount() => Config.MasterSectionCount;
        public static Int32 GetStripACount() => Config.StripACount;
        public static Int32 GetStripBCount() => Config.StripBCount;
    }
}