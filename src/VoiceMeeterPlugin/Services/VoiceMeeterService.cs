namespace Loupedeck.VoiceMeeterPlugin.Services
{
    using Helpers;

    using Library.Voicemeeter;

    public sealed class VoiceMeeterService
    {
        public static VoiceMeeterService Instance => Lazy.Value;

        private static readonly Lazy<VoiceMeeterService> Lazy = new(() => new VoiceMeeterService());

        public Parameters Parameters { get; set; }
        public Levels Levels { get; set; }
        public Boolean Connected { get; set; }

        public async Task<Boolean> StartService(ClientApplication application)
        {
            try
            {
                var result = await Remote.Initialize(RunVoicemeeterParam.None, application);
                if (result == null)
                {
                    PluginLog.Error("Failed to initialize VoiceMeeter Remote");
                    this.Connected = false;
                    return false;
                }

                this.Parameters = new Parameters();
                this.Levels = new Levels();
                this.Connected = true;
                return true;
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, "Error starting VoiceMeeter service");
                this.Connected = false;
                return false;
            }
        }
    }
}