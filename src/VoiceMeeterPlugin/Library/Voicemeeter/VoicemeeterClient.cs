namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    /// <summary>
    /// Remote session returned by <see cref="Remote.Initialize"/>; disposing it logs out.
    /// </summary>
    public sealed class VoicemeeterClient : IDisposable
    {
        public void Dispose()
        {
            try
            {
                Remote.Logout();
            }
            catch (Exception)
            {
                // ignored
            }
        }
    }
}
