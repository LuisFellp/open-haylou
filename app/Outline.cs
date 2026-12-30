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
    readonly CompositionSpriteShape _shape;

    public Outline(UIElement host)
    {
        _host = host;
        var c = ElementCompositionPreview.GetElementVisual(host).Compositor;
        (_visual, _path) = (c.CreateShapeVisual(), c.CreatePathGeometry());
        _shape = c.CreateSpriteShape(_path);
        _shape.StrokeThickness = Thickness;
        _shape.StrokeLineJoin = CompositionStrokeLineJoin.Round;
        _visual.Shapes.Add(_shape);
        ElementCompositionPreview.SetElementChildVisual(host, _visual);
    }

    public void Paint(Color color)
    {
        var c = _visual.Compositor;
        var fill = c.CreateLinearGradientBrush();
        (fill.StartPoint, fill.EndPoint) = (new(0, 0), new(0, 1));
        fill.ColorStops.Add(c.CreateColorGradientStop(0, Color.FromArgb(0x8C, color.R, color.G, color.B)));
        fill.ColorStops.Add(c.CreateColorGradientStop(1, Color.FromArgb(0, color.R, color.G, color.B)));
        _shape.FillBrush = fill;
        _shape.StrokeBrush = c.CreateColorBrush(color);
    }

    public void Show(Vector2[] points, double width, double height)
    {
        var size = new Vector2((float)width, (float)height);
        if (_visual.Size != size) _visual.Size = size;
        using var shape = CanvasGeometry.CreatePolygon(null, points);
        _path.Path = new CompositionPath(shape);
    }
}
