namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class StripSoloCommand : BooleanBaseCommand
    {
        public StripSoloCommand() : base(true) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
                "Solo",
                0
            ).ConfigureAwait(false);
    }
}