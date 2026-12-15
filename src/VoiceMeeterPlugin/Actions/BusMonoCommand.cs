namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class BusMonoCommand : BooleanBaseCommand
    {
        public BusMonoCommand() : base(true, false) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetBusCount(),
                "Mono",
                0
            ).ConfigureAwait(false);
    }
}