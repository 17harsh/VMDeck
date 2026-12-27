using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using VMDeck.Services;

namespace VMDeck.Views
{
    internal sealed class MetricChart : FrameworkElement
    {
        public static readonly DependencyProperty SamplesProperty = DependencyProperty.Register(
            "Samples", typeof(IReadOnlyList<MetricPoint>), typeof(MetricChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public IReadOnlyList<MetricPoint> Samples
        {
            get => (IReadOnlyList<MetricPoint>)GetValue(SamplesProperty);
            set => SetValue(SamplesProperty, value);
        }

        protected override void OnRender(DrawingContext drawing)
        {
            if (!IsVisible || Samples == null || Samples.Count == 0)
                return;

            var grid = new Pen((Brush)FindResource("Edge"), 0.5);
            for (int i = 1; i < 4; i++)
            {
                double y = ActualHeight * i / 4;
                drawing.DrawLine(grid, new Point(0, y), new Point(ActualWidth, y));
            }

            var pen = new Pen((Brush)FindResource("Accent"), 1.19);
            var fill = new SolidColorBrush(Color.FromArgb(55, 74, 222, 128));
            var segment = new List<Point>();
            for (int i = 0; i < Samples.Count; i++)
            {
                var cpu = Samples[i].Cpu;
                if (!cpu.HasValue)
                {
                    DrawSegment(drawing, segment, pen, fill);
                    segment.Clear();
                    continue;
                }

                segment.Add(new Point((ActualWidth - 2) * (60 - Samples.Count + i) / 59 + 1,
                    ActualHeight - 1 - (ActualHeight - 6) * cpu.Value / 100));
            }
            DrawSegment(drawing, segment, pen, fill);
        }

        private void DrawSegment(DrawingContext drawing, List<Point> points, Pen pen, Brush fill)
        {
            if (points.Count == 0)
                return;

            if (points.Count == 1)
            {
                if (points[0].Y < ActualHeight - 1)
                    drawing.DrawEllipse(pen.Brush, null, points[0], 1, 1);
                return;
            }

            var area = new StreamGeometry();
            using (var path = area.Open())
            {
                path.BeginFigure(new Point(points[0].X, ActualHeight), true, false);
                path.LineTo(points[0], false, false);
                for (int i = 1; i < points.Count; i++)
                {
                    bool aboveZero = points[i - 1].Y < ActualHeight - 1 || points[i].Y < ActualHeight - 1;
                    path.LineTo(points[i], aboveZero, false);
                }
                path.LineTo(new Point(points[points.Count - 1].X, ActualHeight), false, false);
                path.LineTo(new Point(points[0].X, ActualHeight), false, false);
            }
            drawing.DrawGeometry(fill, pen, area);
        }
    }
}
