namespace Loupedeck.VoiceMeeterPlugin.Helpers;

/// <summary>
/// Spots a Voicemeeter session that was dropped without an error.
/// <para>
/// When another Remote API client logs out, Voicemeeter sometimes frees this plugin's client slot as well. The
/// plugin stays logged in as far as the DLL is concerned and every call still succeeds, but Voicemeeter stops
/// publishing data to it: levels keep their last values, the dirty flag never fires and changes from the plugin
/// are ignored. Only a new login brings the session back.
/// </para>
/// <para>
/// The tell is the levels. Live audio never holds a peak value bit for bit, and silence reads exactly 0. So
/// non-zero levels that stay identical over several samples mean nobody is updating them anymore. A session
/// dropped while everything is silent freezes at 0 and can't be told apart from silence: that case is left to
/// the inactivity watchdog in the state manager.
/// </para>
/// </summary>
internal sealed class FrozenLevelsDetector
{
    public enum Result
    {
        /// <summary>The levels moved since the last sample.</summary>
        Changed,

        /// <summary>The levels didn't move (silence, or not frozen for long enough yet).</summary>
        Unchanged,

        /// <summary>Non-zero levels haven't moved for too long: the session is dead.</summary>
        Frozen
    }

    private readonly Int32 _samplesToFreeze;
    private Single[] _previous;
    private Int32 _identicalSamples;

    /// <param name="samplesToFreeze">How many samples in a row must repeat the previous one.</param>
    public FrozenLevelsDetector(Int32 samplesToFreeze) => this._samplesToFreeze = samplesToFreeze;

    /// <summary>Adds a sample of all levels.</summary>
    public Result Sample(Single[] levels)
    {
        var unchanged = this._previous != null && levels.AsSpan().SequenceEqual(this._previous);
        this._previous = levels;

        if (!unchanged)
        {
            this._identicalSamples = 0;
            return Result.Changed;
        }

        this._identicalSamples = levels.Any(level => level != 0) ? this._identicalSamples + 1 : 0;
        return this._identicalSamples >= this._samplesToFreeze ? Result.Frozen : Result.Unchanged;
    }

    public void Reset()
    {
        this._previous = null;
        this._identicalSamples = 0;
    }
}
