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
    [InlineData("SeriesOnSeekSlider")]
    [InlineData("SeriesOnVolumeSlider")]
    public void Slider_tracks_have_no_visible_handle_or_endpoint_gap(string styleKey)
    {
        var document = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/App.xaml"));
        var style = Assert.Single(document.Descendants(Wpf + "Style"),
            candidate => (string?)candidate.Attribute(Xaml + "Key") == styleKey);
        var template = Assert.Single(style.Descendants(Wpf + "ControlTemplate"),
            candidate => (string?)candidate.Attribute("TargetType") == "Slider");
        var thumb = Assert.Single(template.Descendants(Wpf + "Thumb"));
        Assert.Equal("0", (string?)thumb.Attribute("Width"));
        Assert.Equal("False", (string?)thumb.Attribute("IsHitTestVisible"));

        var thumbTemplate = Assert.Single(thumb.Descendants(Wpf + "ControlTemplate"));
        var emptyVisual = Assert.Single(thumbTemplate.Elements());
        Assert.Equal(Wpf + "Grid", emptyVisual.Name);
        Assert.Empty(emptyVisual.Elements());
        Assert.Empty(emptyVisual.Attributes());

        var track = Assert.Single(template.Descendants(Wpf + "Track"));
        Assert.Equal("PART_Track", (string?)track.Attribute(Xaml + "Name"));
        Assert.Empty(track.Descendants().Attributes("Margin"));
        var hitSurface = Assert.Single(template.Elements(), element => element.Name.LocalName != "ControlTemplate.Triggers");
        Assert.Equal("Transparent", (string?)hitSurface.Attribute("Background"));

        // The keyboard shows on the track itself, never as a border; at 0 there is no filled part, so the empty part gets lighter and a start mark shows.
        var focus = Assert.Single(template.Descendants(Wpf + "Trigger"), trigger => (string?)trigger.Attribute("Property") == "IsKeyboardFocused");
        Assert.Equal(["rest.Background", "start.Visibility"],
            focus.Elements(Wpf + "Setter").Select(setter => $"{(string?)setter.Attribute("TargetName")}.{(string?)setter.Attribute("Property")}").Order(StringComparer.Ordinal));
        Assert.DoesNotContain(focus.Elements(Wpf + "Setter"), setter => ((string?)setter.Attribute("Property"))!.StartsWith("Border", StringComparison.Ordinal));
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

        var references = IconXamlFiles()
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), @"\{StaticResource (Material\.[^}]+)\}")
                .Select(match => match.Groups[1].Value))
            .ToArray();
        Assert.NotEmpty(references);
        Assert.All(references, reference => Assert.Contains(reference, keys));

        foreach (var path in IconXamlFiles())
        {
            var document = XDocument.Load(path);
            Assert.All(document.Descendants(Wpf + "Path"), icon =>
                Assert.StartsWith("{", (string?)icon.Attribute("Data") ?? string.Empty));
        }
    }

    [Fact]
    public void Sheets_draw_their_icons_from_the_bundled_set_not_hand_drawn_lines()
    {
        var sheets = Directory.GetFiles(Path.Combine(RepoSources.AppDirectory(), "Sheets"), "*.xaml");
        Assert.NotEmpty(sheets);
        foreach (var path in sheets)
        {
            var text = File.ReadAllText(path);
            Assert.DoesNotContain("YtLine", text);
            Assert.DoesNotContain("<Path ", text);
        }
    }

    [Fact]
    public void Bundled_icons_are_the_rounded_variant_and_each_has_a_notice_entry()
    {
        var dictionary = XDocument.Parse(RepoSources.Read("src/VideoPlayer.App/Assets/MaterialIcons.xaml"));
        var names = dictionary.Descendants(Wpf + "Geometry")
            .Select(geometry => ((string)geometry.Attribute(Xaml + "Key")!)["Material.".Length..])
            .ToArray();
        Assert.NotEmpty(names);

        var notice = RepoSources.Read("src/VideoPlayer.App/Assets/MaterialIcons.NOTICE.txt")
            .Replace("\r\n", "\n").Split('\n');
        Assert.DoesNotContain(notice, line => line.Contains("/materialicons/24px.svg", StringComparison.Ordinal));
        Assert.DoesNotContain(notice, line => line.Contains("/materialiconssharp/", StringComparison.Ordinal));

        foreach (var name in names)
        {
            var at = Array.IndexOf(notice, name);
            Assert.True(at >= 0, $"{name} has no NOTICE entry");
            Assert.Contains("/materialiconsround/24px.svg", notice[at + 1]);
            Assert.Matches("^SHA-256: [0-9a-f]{64}$", notice[at + 2]);
        }
    }

    private static string[] IconXamlFiles()
    {
        var app = RepoSources.AppDirectory();
        return Directory.GetFiles(app, "*.xaml")
            .Concat(Directory.GetFiles(Path.Combine(app, "Sheets"), "*.xaml"))
            .ToArray();
    }
}
