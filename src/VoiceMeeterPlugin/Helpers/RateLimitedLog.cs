namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Logs a repeating warning at most once per interval. Warnings in between are counted and the count is added
    /// to the next one that is logged.
    /// </summary>
    internal sealed class RateLimitedLog
    {
        private readonly TimeSpan _interval;
        private readonly Object _lock = new();
        private DateTime _lastLogUtc = DateTime.MinValue;
        private Int32 _suppressed;

        public RateLimitedLog(TimeSpan interval) => this._interval = interval;

        public void Warning(Exception ex, String message)
        {
            if (this.TryEnter(message, out var text))
            {
                PluginLog.Warning(ex, text);
            }
        }

        public void Warning(String message)
        {
            if (this.TryEnter(message, out var text))
            {
                PluginLog.Warning(text);
            }
        }

        private Boolean TryEnter(String message, out String text)
        {
            Int32 suppressed;
            lock (this._lock)
            {
                var now = DateTime.UtcNow;
                if (now - this._lastLogUtc < this._interval)
                {
                    this._suppressed++;
                    text = null;
                    return false;
                }

                this._lastLogUtc = now;
                suppressed = this._suppressed;
                this._suppressed = 0;
            }

            text = suppressed > 0 ? $"{message} ({suppressed} similar failures suppressed)" : message;
            return true;
        }
    }
}
