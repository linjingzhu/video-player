using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VideoPlayer.Tests;

public class IconAndGaugeContractTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void Every_gauge_template_has_square_tracks()
    {
        var document = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/App.xaml"));
        var gauges = document.Descendants(Wpf + "ControlTemplate")
            .Where(template => ((string?)template.Attribute("TargetType")) is "Slider" or "ProgressBar")
            .ToArray();

        Assert.NotEmpty(gauges);
        foreach (var gauge in gauges)
        {
            Assert.Empty(gauge.Descendants(Wpf + "Ellipse"));
            var rounding = gauge.Descendants().Attributes()
                .Where(attribute => attribute.Name.LocalName is "CornerRadius" or "RadiusX" or "RadiusY");
            Assert.All(rounding, attribute => Assert.All(attribute.Value.Split(','), part => Assert.Equal("0", part.Trim())));
        }
    }

    [Theory]
    [InlineData("SeriesOnSeekSlider", false)]
    [InlineData("SeriesOnVolumeSlider", false)]
    [InlineData("ChromeSlider", false)]
    [InlineData("VerticalChromeSlider", true)]
    public void Slider_tracks_have_no_visible_handle_or_endpoint_gap(string styleKey, bool vertical)
    {
        var document = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/App.xaml"));
        var style = Assert.Single(document.Descendants(Wpf + "Style"),
            candidate => (string?)candidate.Attribute(Xaml + "Key") == styleKey);
        var template = Assert.Single(style.Descendants(Wpf + "ControlTemplate"),
            candidate => (string?)candidate.Attribute("TargetType") == "Slider");
        var thumb = Assert.Single(template.Descendants(Wpf + "Thumb"));
        Assert.Equal("0", (string?)thumb.Attribute(vertical ? "Height" : "Width"));
        Assert.Equal("False", (string?)thumb.Attribute("IsHitTestVisible"));

        var thumbTemplate = Assert.Single(thumb.Descendants(Wpf + "ControlTemplate"));
        var emptyVisual = Assert.Single(thumbTemplate.Elements());
        Assert.Equal(Wpf + "Grid", emptyVisual.Name);
        Assert.Empty(emptyVisual.Elements());
        Assert.Empty(emptyVisual.Attributes());

        var track = Assert.Single(template.Descendants(Wpf + "Track"));
        Assert.Equal("PART_Track", (string?)track.Attribute(Xaml + "Name"));
        Assert.Empty(track.Descendants().Attributes("Margin"));
        var hitSurface = Assert.Single(template.Elements());
        Assert.Equal("Transparent", (string?)hitSurface.Attribute("Background"));
    }

    [Fact]
    public void Transport_uses_handleless_gauges_and_keeps_clip_marks()
    {
        var document = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/MainWindow.xaml"));
        XNamespace local = "clr-namespace:VideoPlayer.App";
        foreach (var name in new[] { "SeekSlider", "VolumeSlider" })
        {
            var gauge = Assert.Single(document.Descendants(),
                element => (string?)element.Attribute(Xaml + "Name") == name);
            Assert.Equal(local + "GaugeSlider", gauge.Name);
            if (name == "SeekSlider")
            {
                Assert.Equal("SeekSlider_Committed", (string?)gauge.Attribute("ValueCommitted"));
            }
        }

        Assert.Empty(document.Descendants(Wpf + "Thumb"));
        foreach (var name in new[] { "InTick", "OutTick", "LoopBand" })
        {
            Assert.Single(document.Descendants(Wpf + "Rectangle"),
                element => (string?)element.Attribute(Xaml + "Name") == name);
        }
    }

    [Fact]
    public void Material_icon_references_resolve_to_bundled_geometry()
    {
        var dictionary = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/Assets/MaterialIcons.xaml"));
        var keys = dictionary.Descendants(Wpf + "Geometry")
            .Select(geometry => (string)geometry.Attribute(Xaml + "Key")!)
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(keys);

        var references = Directory.GetFiles(RepoSources.AppDirectory(), "*.xaml")
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\{StaticResource (Material\.[^}]+)\}")
                .Select(match => match.Groups[1].Value))
            .ToArray();
        Assert.NotEmpty(references);
        Assert.All(references, reference => Assert.Contains(reference, keys));

        foreach (var path in Directory.GetFiles(RepoSources.AppDirectory(), "*.xaml"))
        {
            var document = XDocument.Load(path);
            Assert.All(document.Descendants(Wpf + "Path"), icon =>
                Assert.StartsWith("{", (string?)icon.Attribute("Data") ?? string.Empty));
        }
    }
}
