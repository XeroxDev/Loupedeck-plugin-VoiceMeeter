namespace Loupedeck.VoiceMeeterPlugin.Actions
{
    using Bases;

    using Helpers;

    public class StripPanXAdjustment : SingleBaseAdjustment
    {
        public StripPanXAdjustment() : base(true, true, AdjustmentLimits.PanMin, AdjustmentLimits.PanMax, AdjustmentLimits.PanScale) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount() + VoiceMeeterHelper.GetVirtualInputCount(),
                "Pan_x",
                0
            ).ConfigureAwait(false);
    }

    public class HardwareInputPanYAdjustment : SingleBaseAdjustment
    {
        public HardwareInputPanYAdjustment() : base(true, true, AdjustmentLimits.HardwarePanYMin, AdjustmentLimits.HardwarePanYMax, AdjustmentLimits.PanScale) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetHardwareInputCount(),
                "Pan_y",
                0
            ).ConfigureAwait(false);
    }

    public class VirtualInputPanYAdjustment : SingleBaseAdjustment
    {
        public VirtualInputPanYAdjustment() : base(true, true, AdjustmentLimits.PanMin, AdjustmentLimits.PanMax, AdjustmentLimits.PanScale) =>
            this.CreateCommands(
                VoiceMeeterHelper.GetVirtualInputCount(),
                "Pan_y",
                VoiceMeeterHelper.GetHardwareInputCount()
            ).ConfigureAwait(false);
    }
}