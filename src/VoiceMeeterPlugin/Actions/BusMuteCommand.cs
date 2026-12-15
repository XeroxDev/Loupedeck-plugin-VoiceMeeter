namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class BusMuteCommand : BooleanBaseCommand
    {
        public BusMuteCommand() : base(true, false, ColorHelper.Danger) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetBusCount(),
                "Mute",
                0
            ).ConfigureAwait(false);
    }
}