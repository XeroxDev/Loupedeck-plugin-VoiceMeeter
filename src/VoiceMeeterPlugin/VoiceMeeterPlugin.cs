namespace Loupedeck.VoiceMeeterPlugin
{
    using Helpers;

    using Library.Voicemeeter;
    using Services;

    // This class contains the plugin-level logic of the Loupedeck plugin.

    public class VoiceMeeterPlugin : Plugin
    {
        // Gets a value indicating whether this is an API-only plugin.
        public override Boolean UsesApplicationApiOnly => true;

        // Gets a value indicating whether this is a Universal plugin or an Application plugin.
        public override Boolean HasNoApplication => false;

        // Initializes a new instance of the plugin class.
        public VoiceMeeterPlugin()
        {
            // Initialize the plugin log.
            PluginLog.Init(this.Log);

            // Initialize the plugin resources.
            PluginResources.Init(this.Assembly);

            // The Logi service doesn't always call Unload when it exits (updates, shutdown). Voicemeeter only
            // has 8 Remote API slots and never reclaims one from a client that didn't log out.
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
        }

        private static void OnProcessExit(Object sender, EventArgs e)
        {
            try
            {
                RemoteWrapper.Logout();
            }
            catch
            {
                // ignored: the process is going away anyway
            }
        }

        // This method is called when the plugin is loaded.
        public override void Load()
        {
        }

        // This method is called when the plugin is unloaded.
        public override void Unload()
        {
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            try
            {
                VoiceMeeterService.Instance.StopService();
                RemoteWrapper.Logout();
            }
            catch
            {
                // ignored
            }
        }
    }
}
