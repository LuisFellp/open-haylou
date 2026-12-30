using System.Numerics;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;

namespace S40;

// A linha do gráfico e o preenchimento dela. Vai direto para a composição do Windows: um Path do XAML seria recriado e repintado a cada quadro, e era metade do gasto do app.
public sealed class Outline
{
    const float Thickness = 2;
    readonly UIElement _host;
    readonly ShapeVisual _visual;
    readonly CompositionPathGeometry _path;
    readonly CompositionColorBrush _line;
    readonly CompositionColorGradientStop _top, _bottom;

    public Outline(UIElement host)
    {
        _host = host;
        var c = ElementCompositionPreview.GetElementVisual(host).Compositor;
        (_visual, _path) = (c.CreateShapeVisual(), c.CreatePathGeometry());
        (_line, _top, _bottom) = (c.CreateColorBrush(), c.CreateColorGradientStop(), c.CreateColorGradientStop());
        (_top.Offset, _bottom.Offset) = (0, 1);
        var fill = c.CreateLinearGradientBrush();
        (fill.StartPoint, fill.EndPoint) = (new(0, 0), new(0, 1));
        fill.ColorStops.Add(_top);
        fill.ColorStops.Add(_bottom);
        var shape = c.CreateSpriteShape(_path);
        (shape.FillBrush, shape.StrokeBrush) = (fill, _line);
        shape.StrokeThickness = Thickness;
        shape.StrokeLineJoin = CompositionStrokeLineJoin.Round;
        _visual.Shapes.Add(shape);
        ElementCompositionPreview.SetElementChildVisual(host, _visual);
    }

    public void Paint(Color color)
    {
        _line.Color = color;
        _top.Color = Color.FromArgb(0x8C, color.R, color.G, color.B);
        _bottom.Color = Color.FromArgb(0, color.R, color.G, color.B);
    }

    public void Show(Vector2[] points, double width, double height)
    {
        var size = new Vector2((float)width, (float)height);
        if (_visual.Size != size) _visual.Size = size;
        using var polygon = CanvasGeometry.CreatePolygon(null, points);
        _path.Path = new CompositionPath(polygon);
    }
}
