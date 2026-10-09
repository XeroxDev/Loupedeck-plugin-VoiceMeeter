namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    public enum RunVoicemeeterParam
    {
        None = 0,
        Voicemeeter = 1,
        VoicemeeterBanana = 2,
        VoicemeeterPotato = 3,
    };

    public enum LevelType
    {
        PreFaderInput = 0,
        PostFaderInput = 1,
        PostMuteInput = 2,
        Output = 3
    };

    public enum LoginResponse
    {
        AlreadyLoggedIn = -2,
        NoClient = -1,
        Ok = 0,
        VoicemeeterNotRunning = 1,
    }

    public static class VoicemeeterCommand
    {
        public static String Shutdown = "Command.Shutdown";
        public static String Show = "Command.Show";
        public static String Restart = "Command.Restart";
        public static String Eject = "Command.Eject";
        public static String Reset = "Command.Reset";
        public static String Save = "Command.Save";
        public static String Load = "Command.Load";
    }
}