namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class StripBCommand : BooleanBaseCommand
    {
        public StripBCommand() : base(true) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
                "B",
                VoiceMeeterHelper.GetStripBCount(),
                0
            ).ConfigureAwait(false);
    }
}