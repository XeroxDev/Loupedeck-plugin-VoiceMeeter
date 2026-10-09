namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using Library.Voicemeeter;

    public static class VoiceMeeterHelper
    {
        private static VoiceMeeterConfiguration _config;

        /// <summary>
        /// Channel counts for <see cref="Remote.Version"/>. Rebuilt when the version changes, e.g. when the running
        /// edition turns out to differ from the installed one.
        /// </summary>
        public static VoiceMeeterConfiguration Config
        {
            get
            {
                // One reference read and write, so other threads see either the old or the new configuration.
                var config = _config;
                var version = Remote.Version;
                if (config == null || config.Version != version)
                {
                    config = VoiceMeeterConfiguration.FromVersion(version);
                    _config = config;
                }

                return config;
            }
        }

        public static Int32 GetHardwareInputCount() => Config.HardwareInputCount;
        public static Int32 GetVirtualInputCount() => Config.VirtualInputCount;
        public static Int32 GetStripACount() => Config.StripACount;
        public static Int32 GetStripBCount() => Config.StripBCount;
        public static Int32 GetBusCount() => Config.TotalBusCount;
    }
}
