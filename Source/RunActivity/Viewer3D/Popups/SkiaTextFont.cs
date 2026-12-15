// COPYRIGHT 2026 by the Open Rails project.
//
// This file is part of Open Rails.
//
// Open Rails is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// Open Rails is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with Open Rails.  If not, see <http://www.gnu.org/licenses/>.

#if !WINDOWS
using System;
using SkiaSharp;

namespace Orts.Viewer3D.Popups
{
    /// <summary>
    /// Drop in replacement for <see cref="System.Drawing.Font"/> on platforms without GDI+.
    /// It exposes the same constructor shape and the members the text renderer needs, but
    /// measures and draws through SkiaSharp, which works on Android.
    /// </summary>
    public sealed class SkiaTextFont
    {
        readonly SKTypeface typeface;
        readonly int pixelSize;

        public SkiaTextFont(string fontFamily, int pixelSize, System.Drawing.FontStyle style, System.Drawing.GraphicsUnit unit)
        {
            this.pixelSize = pixelSize;

            var skiaStyle = new SKFontStyle(
                style.HasFlag(System.Drawing.FontStyle.Bold) ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
                SKFontStyleWidth.Normal,
                style.HasFlag(System.Drawing.FontStyle.Italic) ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);

            typeface = SKTypeface.FromFamilyName(fontFamily, skiaStyle) ?? SKTypeface.Default;

            using (var paint = CreatePaint())
            {
                var metrics = paint.FontMetrics;
                Height = (int)Math.Ceiling(metrics.Descent - metrics.Ascent);
            }
        }

        /// <summary>Line height of the font in pixels.</summary>
        public int Height { get; }

        /// <summary>Horizontal advance of a single character in pixels.</summary>
        public float MeasureAdvance(char character)
        {
            using (var paint = CreatePaint())
                return paint.MeasureText(character.ToString());
        }

        /// <summary>A paint configured for drawing this font in white.</summary>
        public SKPaint CreatePaint()
        {
            return new SKPaint
            {
                Typeface = typeface,
                TextSize = pixelSize,
                IsAntialias = true,
                SubpixelText = true,
                Color = SKColors.White,
            };
        }
    }
}
#endif
