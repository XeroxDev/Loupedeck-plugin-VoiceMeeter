namespace Loupedeck.VoiceMeeterPlugin.Helpers
{
    using System.Globalization;

    using SkiaSharp;

    public static class DrawingHelper
    {
        private static readonly String RESOURCE_PATH = "Loupedeck.VoiceMeeterPlugin.Resources";

        public static BitmapImage ReadImage(String imageName, String ext = "png", String addPath = "Images")
            => EmbeddedResources.ReadImage($"{RESOURCE_PATH}.{addPath}.{imageName}.{ext}");

        public static BitmapBuilder LoadBitmapBuilder(String imageName = "clear", String text = null, BitmapColor? textColor = null, String ext = "png", String addPath = "Images")
            => LoadBitmapBuilder(ReadImage(imageName, ext, addPath), text, textColor);

        public static BitmapBuilder LoadBitmapBuilder(BitmapImage image, String text = null, BitmapColor? textColor = null)
        {
            var builder = new BitmapBuilder(80, 80);
            builder.Clear(BitmapColor.Black);
            builder.DrawImage(image);

            return text is null ? builder : builder.AddTextOutlined(text, textColor: textColor);
        }

        public static BitmapImage LoadBitmapImage(String imageName = "clear", String text = null, BitmapColor? textColor = null, String ext = "png", String addPath = "Images")
            => LoadBitmapBuilder(imageName, text, textColor, ext, addPath).ToImage();

        public static BitmapImage LoadBitmapImage(BitmapImage image, String text = null, BitmapColor? textColor = null)
            => LoadBitmapBuilder(image, text, textColor).ToImage();

        public static BitmapBuilder AddTextOutlined(this BitmapBuilder builder, String text, BitmapColor? outlineColor = null, BitmapColor? textColor = null, Int32 fontSize = 12)
        {
            builder.DrawText(text, 0, -30, 80, 80, textColor, fontSize, 0, 0);
            return builder;
        }

        public static BitmapImage DrawDefaultImage(String innerText, String outerText, SKColor brushColor, Int32 width = 80, Int32 height = 80)
        {
            SKTypeface font = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
            var info = new SKImageInfo(width, height);
            using var surface = SKSurface.Create(info);
            var canvas = surface.Canvas;
            using var paint = new SKPaint();
            paint.Color = brushColor;
            paint.IsAntialias = true;
            paint.Typeface = font;

            var rect = new SKRect(5, 20, width - 5, height - 20);

            paint.TextSize = GetOptimalFontSize(innerText, paint, rect);

            var cornerRadius = Math.Min(width, height) / 2;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 2;
            canvas.DrawRoundRect(rect, cornerRadius, cornerRadius, paint);
            paint.Style = SKPaintStyle.Fill;

            paint.TextAlign = SKTextAlign.Center;
            canvas.DrawText(innerText, rect.MidX, rect.MidY - (paint.FontMetrics.Descent + paint.FontMetrics.Ascent) / 2, paint);

            var image = surface.Snapshot();
            var data = image.Encode(SKEncodedImageFormat.Png, 100);

            return LoadBitmapImage(BitmapImage.FromArray(data.ToArray()), outerText);
        }

        private static readonly Dictionary<Int32, Byte[]> OfflineImages = [];

        /// <summary>
        /// Placeholder for any button while Voicemeeter is offline (see <see cref="OfflineIndicator"/>). Ported from
        /// upstream (XeroxDev 5.0.0). The PNG is cached per size; every call returns a new image, because the SDK
        /// shows black when one BitmapImage instance is handed out for several buttons.
        /// </summary>
        public static BitmapImage DrawOfflineImage(Int32 dim = 80)
        {
            lock (OfflineImages)
            {
                if (OfflineImages.TryGetValue(dim, out var cached))
                {
                    return BitmapImage.FromArray(cached);
                }

                var info = new SKImageInfo(dim, dim);
                using var surface = SKSurface.Create(info);
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.Black);

                var typeface = SKTypeface.FromFamilyName("Arial", SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
                using var paint = new SKPaint();
                paint.IsAntialias = true;
                paint.Color = new SKColor(120, 120, 120);
                paint.Typeface = typeface;

                // The same rounded pill as the regular buttons, dashed to read as "not live".
                var inset = dim / 16f;
                var rect = new SKRect(inset, dim * 0.25f, dim - inset, dim * 0.75f);
                paint.Style = SKPaintStyle.Stroke;
                paint.StrokeWidth = Math.Max(1.5f, dim / 40f);
                using (var dash = SKPathEffect.CreateDash([dim / 16f, dim / 24f], 0))
                {
                    paint.PathEffect = dash;
                    canvas.DrawRoundRect(rect, rect.Height / 2, rect.Height / 2, paint);
                    paint.PathEffect = null;
                }

                paint.Style = SKPaintStyle.Fill;
                paint.TextAlign = SKTextAlign.Center;
                paint.TextSize = dim * 0.22f;
                canvas.DrawText("VM", rect.MidX, rect.MidY - (paint.FontMetrics.Ascent + paint.FontMetrics.Descent) / 2, paint);

                paint.TextSize = dim * 0.13f;
                canvas.DrawText("offline", dim / 2f, dim - dim * 0.08f, paint);

                using var snapshot = surface.Snapshot();
                using var data = snapshot.Encode(SKEncodedImageFormat.Png, 100);
                var bytes = data.ToArray();

                OfflineImages[dim] = bytes;
                return BitmapImage.FromArray(bytes);
            }
        }

        public static BitmapImage DrawVolumeBar(PluginImageSize imageSize, BitmapColor backgroundColor, BitmapColor foregroundColor, Single currentValue, Int32 minValue, Int32 maxValue, Int32 scaleFactor, String cmd, String name = "", Boolean drawValue = true)
            => DrawVolumeBar(imageSize.GetDimension(), backgroundColor, foregroundColor, currentValue, minValue, maxValue, scaleFactor, cmd, name, drawValue);

        /// <summary>Draws the volume bar on a <paramref name="dim"/> x <paramref name="dim"/> pixel image.</summary>
        public static BitmapImage DrawVolumeBar(Int32 dim, BitmapColor backgroundColor, BitmapColor foregroundColor, Single currentValue, Int32 minValue, Int32 maxValue, Int32 scaleFactor, String cmd, String name = "", Boolean drawValue = true)
        {
            var percentage = (currentValue - minValue) / (maxValue - minValue);
            var height = (Int32)(dim * 0.9);
            var width = (Int32)(dim * 0.6);
            var calculatedHeight = (Int32)(height * percentage);
            var xCenter = dim / 2 - width / 2;
            var yCenter = dim / 2 + height / 2;
            using var builder = new BitmapBuilder(dim, dim);

            builder.Clear(BitmapColor.Black);
            builder.DrawRectangle(xCenter, yCenter, width, -height, backgroundColor);
            builder.FillRectangle(xCenter, yCenter, width, -calculatedHeight, backgroundColor);

            if (drawValue)
            {
                var displayValue = Math.Round(currentValue / scaleFactor, 2).ToString(CultureInfo.CurrentCulture);
                builder.DrawText(displayValue, foregroundColor);
            }

            var cmdSize = GetOptimalFontSize(cmd, dim: dim);
            builder.DrawText(cmd, 0, dim / 2 - cmdSize / 2, dim, dim, foregroundColor, cmdSize, 0, 0);

            if (String.IsNullOrWhiteSpace(name))
            {
                return builder.ToImage();
            }

            var nameSize = GetOptimalFontSize(name, dim: dim);
            builder.DrawText(name, 0, dim / 2 * -1 + nameSize / 2, dim, dim, foregroundColor, nameSize, 0, 0);

            return builder.ToImage();
        }

        private static Int32 GetOptimalFontSize(String text, SKPaint paint = null, SKRect? rect = null, Int32? dim = null)
        {
            var minFontSize = 1;
            var maxFontSize = 16;
            SKRect textBounds = new SKRect();

            if (paint is null)
            {
                paint = new SKPaint { IsAntialias = true };
            }

            while (minFontSize <= maxFontSize)
            {
                var midFontSize = (minFontSize + maxFontSize) / 2;
                paint.TextSize = midFontSize;
                paint.MeasureText(text, ref textBounds);

                var fits = false;

                if (rect.HasValue)
                {
                    fits = textBounds.Width <= rect.Value.Width && textBounds.Height <= rect.Value.Height;
                }
                else if (dim.HasValue)
                {
                    fits = textBounds.Width <= dim.Value && textBounds.Height <= dim.Value;
                }

                if (fits)
                {
                    minFontSize = midFontSize + 1;
                }
                else
                {
                    maxFontSize = midFontSize - 1;
                }
            }

            return maxFontSize;
        }



        internal static Int32 GetDimension(this PluginImageSize size) =>
            size switch
            {
                PluginImageSize.Width60 => 50,
                PluginImageSize.Width90 => 80,
                PluginImageSize.Width116 => 116,
                _ => 80,
            };
    }
}
