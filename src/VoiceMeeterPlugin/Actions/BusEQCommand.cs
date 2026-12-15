namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class BusEqCommand : BooleanBaseCommand
    {
        public BusEqCommand() : base(true, false) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetBusCount(),
                "EQ.on",
                0,
                "EQ"
            ).ConfigureAwait(false);
    }
}