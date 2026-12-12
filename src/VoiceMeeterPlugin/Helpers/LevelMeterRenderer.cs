namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    /// <summary>
    /// Draws a level meter with one vertical bar per channel (two for a stereo strip or bus).
    /// VoiceMeeter reports levels as a linear amplitude (1.0 = 0 dB); bars use a -60 dB..0 dB scale like
    /// VoiceMeeter's own meters, because a linear bar squeezes normal speech (around -20 dB) into the bottom tenth.
    /// </summary>
    public static class LevelMeterRenderer
    {
        public const Single MinDb = -60f;
        private const Single YellowThresholdDb = -20f;
        private const Single RedThresholdDb = -10f;
        private const Int32 BarMargin = 4;
        private const Int32 BaselineHeight = 2;
        private const Int32 NameFontSize = 12;
        private const Int32 NameAreaHeight = 16;
        private static readonly BitmapColor BaselineColor = new(80, 80, 80);
        private static readonly BitmapColor YellowColor = new(255, 200, 0);

        public enum ColorZone
        {
            Green,
            Yellow,
            Red,
        }

        /// <summary>Converts a linear level to dB; silence (0 or less) maps to <see cref="MinDb"/>.</summary>
        public static Single LinearToDb(Single level) =>
            level <= 0 ? MinDb : Math.Max(20f * MathF.Log10(level), MinDb);

        public static ColorZone GetColorZone(Single db) =>
            db >= RedThresholdDb ? ColorZone.Red
            : db >= YellowThresholdDb ? ColorZone.Yellow
            : ColorZone.Green;

        /// <summary>Maps a dB value onto the visible 0..1 range of the meter.</summary>
        public static Single CalculateMeterFraction(Single db) => (Math.Clamp(db, MinDb, 0f) - MinDb) / -MinDb;

        public static Int32 CalculateBarHeight(Single fraction, Int32 maxHeight) => (Int32)(Math.Clamp(fraction, 0f, 1f) * maxHeight);

        public static Int32 CalculateBarWidth(Int32 totalWidth, Int32 channelCount) =>
            channelCount <= 0 ? 0 : Math.Max((totalWidth - BarMargin * (channelCount + 1)) / channelCount, 0);

        /// <summary>
        /// Renders the meter. <paramref name="barColor"/> overrides the green/yellow/red zones with one colour.
        /// The name is drawn above the bars in <paramref name="nameColor"/> when given.
        /// </summary>
        public static BitmapImage Render(Single[] levels, String name, Int32 width, Int32 height, BitmapColor backgroundColor, BitmapColor? barColor, BitmapColor nameColor)
        {
            using var builder = new BitmapBuilder(width, height);
            builder.Clear(backgroundColor);

            var top = 0;
            if (!String.IsNullOrWhiteSpace(name))
            {
                builder.DrawText(name, 0, 0, width, NameAreaHeight, nameColor, NameFontSize, 0, 0);
                top = NameAreaHeight;
            }

            var channelCount = levels?.Length ?? 0;
            var meterHeight = height - top - BarMargin;
            var barWidth = CalculateBarWidth(width, channelCount);

            for (var i = 0; i < channelCount; i++)
            {
                var db = LinearToDb(levels[i]);
                var barHeight = CalculateBarHeight(CalculateMeterFraction(db), meterHeight);
                var x = BarMargin + i * (barWidth + BarMargin);
                var bottom = height - BarMargin;

                // The baseline shows the channel is metered even when silent; a zero-height bar is invisible.
                builder.FillRectangle(x, bottom - BaselineHeight, barWidth, BaselineHeight, BaselineColor);
                builder.FillRectangle(x, bottom - barHeight, barWidth, barHeight, barColor ?? GetZoneColor(GetColorZone(db)));
            }

            return builder.ToImage();
        }

        private static BitmapColor GetZoneColor(ColorZone zone) => zone switch
        {
            ColorZone.Red => BitmapColor.Red,
            ColorZone.Yellow => YellowColor,
            _ => BitmapColor.Green,
        };
    }
}
